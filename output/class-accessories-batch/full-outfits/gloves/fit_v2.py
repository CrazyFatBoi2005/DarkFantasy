import bpy, json, math, shutil, bmesh
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
out=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/class-accessories-batch/full-outfits/gloves/v2')
base=out.parents[2]/'meshy';body=json.load(open(out.parents[1]/'body.json'))
B=np.array(body['vertices']);bones=body['bones'];bn={b['name']:np.array(b['position']) for b in bones}
# Anatomical landmark map, source X/Z frontal projection, ordered thumb/index/middle/ring/pinky.
landmarks={
'S06':{'tips':[(.40,-.12),(.29,.33),(.07,.45),(-.14,.40),(-.35,.24)],'bases':[(.12,-.18),(.21,.08),(.06,.11),(-.10,.10),(-.25,.04)],'wrist':(-.07,-.43)},
'M06':{'tips':[(.40,.065),(.06,.45),(-.15,.42),(-.29,.28),(-.39,.065)],'bases':[(.23,-.16),(.16,.12),(-.01,.13),(-.13,.09),(-.23,-.02)],'wrist':(.07,-.43)},
'K06':{'tips':[(-.37,-.07),(-.24,.35),(-.045,.45),(.19,.37),(.33,.20)],'bases':[(-.17,-.2),(-.17,.10),(-.03,.13),(.15,.11),(.26,0)],'wrist':(.045,-.43)},
'R07':{'tips':[(-.40,-.12),(-.18,.25),(.05,.37),(.26,.25),(.41,.10)],'bases':[(-.17,-.2),(-.15,.045),(.035,.09),(.20,.05),(.32,-.07)],'wrist':(.04,-.40)}}
paths={'S06':('S06/textured/S06-{side}.fbx','S06/textured/S06-{side}_Albedo_256.png'), 'M06':('M06/textured/M06_{Side}.fbx','M06/textured/M06_{Side}_Albedo_256.png'),'K06':('K06/textured/K06_{letter}_Textured.fbx','K06/textured/K06_{letter}_Albedo_256.png'),'R07':('R07/regenerated-v2/textured/R07_{letter}_Textured.fbx','R07/regenerated-v2/textured/R07_{letter}_Diffuse256.png')}
# Unity XYZ -> Blender XYZ is a proper rotation, X,-Z,Y. JSON remains Unity world.
def blender(p):return (float(p[0]),float(-p[2]),float(p[1]))
def rbf_fit(src,dst,query):
 src=np.array(src);dst=np.array(dst);query=np.array(query)
 def phi(r):return r*r*np.log(np.maximum(r,1e-8))
 D=np.linalg.norm(src[:,None,:]-src[None,:,:],axis=2);K=phi(D)+np.eye(len(src))*.0002;P=np.c_[np.ones(len(src)),src]
 M=np.block([[K,P],[P.T,np.zeros((3,3))]]);coef=np.linalg.solve(M,np.vstack([dst,np.zeros((3,3))]))
 return phi(np.linalg.norm(query[:,None,:]-src[None,:,:],axis=2))@coef[:len(src)]+np.c_[np.ones(len(query)),query]@coef[len(src):]
manifest=[]
for id in ['S06','M06','K06','R07']:
 for side in ['Left','Right']:
  name=id+'_'+side[0];ctx={'side':side.lower(),'Side':side,'letter':side[0]};source=base/paths[id][0].format(**ctx);texture=base/paths[id][1].format(**ctx)
  bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(source));o=next(o for o in bpy.context.scene.objects if o.type=='MESH');
  if id!='R07':
   bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=1,use_grid_fill=True);bm.to_mesh(o.data);bm.free()
  v=np.array([tuple(o.matrix_world@p.co) for p in o.data.vertices]);source_tri=len(o.data.polygons)
  # Different textures are retained on each side. Mirror geometry only through target anatomical landmarks.
  hand=bn['mixamorig:'+side+'Hand'];fingers=['Thumb','Index','Middle','Ring','Pinky'];targettips=[];targetbases=[]
  handids={i for i,b in enumerate(bones) if side+'Hand' in b['name']}
  hmask=np.array([sum(w for bi,w in ws if bi in handids)>.2 for ws in body['weights']]);handpts=B[hmask]
  for f in fingers:
   prefix='mixamorig:'+side+'Hand'+f;p1=bn[prefix+'1'];p3=bn[prefix+'3'];axis=p3-p1;axis/=np.linalg.norm(axis)
   ids={i for i,b in enumerate(bones) if prefix in b['name']}
   pts=B[np.array([sum(w for bi,w in ws if bi in ids)>.15 for ws in body['weights']])]
   along=(pts-p1)@axis;tip=np.mean(pts[along>max(along)-.018],axis=0)+axis*.009
   if id=='R07':tip=p1+(tip-p1)*.62
   targetbases.append(p1);targettips.append(tip)
  wrist=hand+(hand-np.mean(targetbases,axis=0))*.18
  source_tips=[]
  for tipguess,baseguess in zip(landmarks[id]['tips'],landmarks[id]['bases']):
   tg=np.array(tipguess);bg=np.array(baseguess);ax=tg-bg;ax/=np.linalg.norm(ax);near=v[:,[0,2]][np.linalg.norm(v[:,[0,2]]-tg,axis=1)<.13];pr=(near-bg)@ax;source_tips.append(np.mean(near[pr>pr.max()-.05],axis=0).tolist())
  src=source_tips+landmarks[id]['bases']+[landmarks[id]['wrist']]
  dest=targettips+targetbases+[wrist]
  # Smooth anatomical cage: rings on each source digit map to rings around the actual target digit.
  # No nearest-vertex push: it caused discontinuities and jagged surfaces in the first attempt.
  q=v[:,[0,2]];sbases=np.array(landmarks[id]['bases']);stips=np.array(source_tips)
  axes=stips-sbases;lens=np.linalg.norm(axes,axis=1);axes/=lens[:,None]
  st=np.array([((q-sbases[j])@axes[j])/lens[j] for j in range(5)]).T
  sd=np.array([np.linalg.norm(q-sbases[j]-np.clip(st[:,j],0,1)[:,None]*lens[j]*axes[j],axis=1) for j in range(5)]).T
  digit=np.argmin(sd+np.where(st<.05,.20,0),axis=1)
  anchors=[];destinations=[]
  def put(s,d):anchors.append(np.array(s));destinations.append(np.array(d))
  for j,f in enumerate(fingers):
   sax=axes[j];sperp=np.array([-sax[1],sax[0]])
   prefix='mixamorig:'+side+'Hand'+f;p1=targetbases[j];tip=targettips[j];tax=tip-p1;tl=np.linalg.norm(tax);tax/=tl
   tperp=np.cross(np.array([0.,0.,1.]),tax);tperp/=np.linalg.norm(tperp)
   sourcewidth=sbases[1]-sbases[4];targetwidth=targetbases[1]-targetbases[4]
   if np.dot(sperp,sourcewidth)*np.dot(tperp,targetwidth)<0:tperp=-tperp
   tnormal=np.cross(tax,tperp);tnormal/=np.linalg.norm(tnormal)
   if tnormal[2]<0:tnormal=-tnormal
   ids={i for i,b in enumerate(bones) if prefix in b['name']};pts=B[np.array([sum(w for bi,w in ws if bi in ids)>.2 for ws in body['weights']])]
   radial=pts-p1-((pts-p1)@tax)[:,None]*tax
   # Conservative envelope follows the real square finger faces, not a round guessed finger.
   pu=radial@tperp;pv=radial@tnormal;tu=(pu.max()-pu.min())*.5+.006;tv=(pv.max()-pv.min())*.5+.006
   tc=tperp*(pu.max()+pu.min())*.5+tnormal*(pv.max()+pv.min())*.5
   for phase in [.12,.55,.88]:
    selected=(digit==j)&(abs(st[:,j]-phase)<.28)
    if selected.sum()<4:selected=(digit==j)&(st[:,j]>.05)
    samples=v[selected];center2=sbases[j]+sax*lens[j]*phase
    su=(samples[:,[0,2]]-center2)@sperp
    # Remove along-axis length from source ring; sample width and depth around each finger.
    sc2=center2+sperp*(su.max()+su.min())*.5;sy=(samples[:,1].max()+samples[:,1].min())*.5
    ru=max(.035,(su.max()-su.min())*.5);rv=max(.035,(samples[:,1].max()-samples[:,1].min())*.5)
    sc=np.array([sc2[0],sy,sc2[1]]);svu=np.array([sperp[0],0,sperp[1]])
    target=p1+(tip-p1)*phase+tc
    for a,b in [(1,0),(-1,0),(0,1),(0,-1)]:put(sc+svu*ru*a+np.array([0,rv*b,0]),target+tperp*tu*a+tnormal*tv*b)
   # End cap landmarks extend beyond the actual fingertip so closed gloves can contain it.
   sel=(digit==j)&(st[:,j]>.85);sample=v[sel];sc2=stips[j];sy=(sample[:,1].min()+sample[:,1].max())*.5
   put([sc2[0],sy,sc2[1]],tip+tax*.012+tc)
  # Wrist/palm cage anchors, sharing a single continuous mapping with all fingers.
  sx=np.array(landmarks[id]['wrist']);palm=np.mean(sbases,axis=0);sw=palm-sx;sw/=np.linalg.norm(sw);sp=np.array([-sw[1],sw[0]])
  targwidth=targetbases[1]-targetbases[4];targwidth/=np.linalg.norm(targwidth)
  if np.dot(sp,sbases[1]-sbases[4])<0:sp=-sp
  targetpalm=np.mean(targetbases[1:],axis=0)
  for phase in [0,.45,.85]:
   sc2=sx+(palm-sx)*phase;near=v[np.linalg.norm(q-sc2,axis=1)<.19]
   if len(near)<4:near=v
   ru=max(.1,np.ptp((near[:,[0,2]]-sc2)@sp)*.5);rv=max(.05,np.ptp(near[:,1])*.5);sy=(near[:,1].min()+near[:,1].max())*.5
   sc=np.array([sc2[0],sy,sc2[1]]);center=wrist+(targetpalm-wrist)*phase
   rad=.028+(phase*.035)
   for a,b in [(1,0),(-1,0),(0,1),(0,-1)]:put(sc+np.array([sp[0]*ru*a,rv*b,sp[1]*ru*a]),center+targwidth*rad*a+np.array([0,0,.035*b]))
  A=np.array(anchors);D=np.array(destinations)
  # 3D polyharmonic RBF is smooth throughout the volume and preserves source topology/UV.
  distances=np.linalg.norm(A[:,None,:]-A[None,:,:],axis=2);P=np.c_[np.ones(len(A)),A]
  matrix=np.block([[distances+np.eye(len(A))*.002,P],[P.T,np.zeros((4,4))]])
  coef=np.linalg.lstsq(matrix,np.vstack([D,np.zeros((4,3))]),rcond=1e-8)[0]
  fitted=np.linalg.norm(v[:,None,:]-A[None,:,:],axis=2)@coef[:len(A)]+np.c_[np.ones(len(v)),v]@coef[len(A):]
  tri=np.array(body['triangles']).reshape(-1,3);handfaces=[tuple(t) for t in tri if hmask[t].sum()>=2];pushed=0
  # Preserve frontal silhouettes while place front/back surfaces beyond the exact skin envelope.
  ht=np.array(handfaces);bp=B[ht];xy=bp[:,:,:2];aa=xy[:,0];bb=xy[:,1]-aa;cc=xy[:,2]-aa;den=bb[:,0]*cc[:,1]-bb[:,1]*cc[:,0];valid=abs(den)>1e-10
  for vi,p in enumerate(fitted):
   dd=p[:2]-aa;u=np.divide(dd[:,0]*cc[:,1]-dd[:,1]*cc[:,0],den,out=np.zeros_like(den),where=valid);w=np.divide(bb[:,0]*dd[:,1]-bb[:,1]*dd[:,0],den,out=np.zeros_like(den),where=valid)
   inside=valid&(u>=-.04)&(w>=-.04)&(u+w<=1.04)
   if not inside.any():continue
   zs=bp[:,0,2]+u*(bp[:,1,2]-bp[:,0,2])+w*(bp[:,2,2]-bp[:,0,2]);zs=zs[inside]
   near=np.linalg.norm(v[:,[0,2]]-v[vi,[0,2]],axis=1)<.10;localmid=(v[near,1].max()+v[near,1].min())*.5
   if v[vi,1]>=localmid:fitted[vi,2]=max(p[2],zs.max()+.009)
   else:fitted[vi,2]=min(p[2],zs.min()-.009)
  # Preserve triangle/UV identity by splitting UV seams in the JSON, no new faces.
  m=o.data;m.calc_loop_triangles();verts=[];uvs=[];tris=[];lut={};weights=[]
  for tr in m.loop_triangles:
   face=[]
   for vi,li in zip(tr.vertices,tr.loops):
    uv=tuple(m.uv_layers.active.data[li].uv);key=(vi,round(uv[0],7),round(uv[1],7))
    if key not in lut:
     lut[key]=len(verts);verts.append(fitted[vi].tolist());uvs.append(list(uv));nearest=int(np.argmin(np.sum((B-fitted[vi])**2,axis=1)));weights.append(body['weights'][nearest])
    face.append(lut[key])
   tris.extend(face)
  texout=out/(name+'_Albedo_256.png');shutil.copy2(texture,texout)
  data={'id':name,'slot':'left-hand' if side=='Left' else 'right-hand','texture':str(texout),'bone':'mixamorig:'+side+'Hand','vertices':verts,'triangles':tris,'uv':uvs,'weights':weights,'source':str(source),'notes':'Landmark warp to 5 native fingers plus 3mm hand surface clearance; static fitting only; not full motion-certified.'}
  (out/(name+'.json')).write_text(json.dumps(data))
  # View fit against actual body hand in Blender. Keep the user original mesh topology/UV.
  for vert,p in zip(m.vertices,fitted):vert.co=blender(p)
  o.matrix_world.identity();o.name=name
  for mat in m.materials:
   if mat and mat.use_nodes:
    for n in mat.node_tree.nodes:
     if n.type=='TEX_IMAGE':n.image=bpy.data.images.load(str(texout),check_existing=True);n.interpolation='Closest'
  # Neutral body context (the native mesh, no morphology edits).
  bm=bpy.data.meshes.new('Native hand context');bm.from_pydata([blender(p) for p in B],[],[list(reversed(t)) for t in handfaces]);bm.update();bo=bpy.data.objects.new('Native hand',bm);bpy.context.scene.collection.objects.link(bo)
  material=bpy.data.materials.new('Zombie skin reference');material.diffuse_color=(.36,.41,.16,1);material.use_nodes=True;next(n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=(.36,.41,.16,1);bo.data.materials.append(material)
  sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=16;sc.render.resolution_x=640;sc.render.resolution_y=640;sc.render.resolution_percentage=100
  sc.world=bpy.data.worlds.new('Studio');sc.world.use_nodes=True;bg=next(n for n in sc.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.18,.19,.22,1);bg.inputs[1].default_value=.7
  center=np.mean(handpts,axis=0);center=Vector(blender(center))
  for title,offset,power in [('Key',(-.3,-.5,.7),20),('Fill',(.3,.2,.4),12)]:
   ld=bpy.data.lights.new(title,'AREA');ld.energy=power;ld.size=.5;lo=bpy.data.objects.new(title,ld);sc.collection.objects.link(lo);lo.location=center+Vector(offset);lo.rotation_euler=(center-lo.location).to_track_quat('-Z','Y').to_euler()
  cd=bpy.data.cameras.new('Review');co=bpy.data.objects.new('Review',cd);sc.collection.objects.link(co);sc.camera=co;cd.type='ORTHO';cd.ortho_scale=.30;co.location=center+Vector((0,-1,.05));co.rotation_euler=(center-co.location).to_track_quat('-Z','Y').to_euler()
  sc.render.filepath=str(out/(name+'_fit.png'));bpy.ops.render.render(write_still=True)
  manifest.append({'id':name,'json':str(out/(name+'.json')),'texture':str(texout),'triangles':len(tris)//3,'original_vertices':len(v),'clearance_adjustments':pushed})
(out/'manifest.json').write_text(json.dumps(manifest,indent=2));print('GLOVE_FIT_DONE',manifest)
