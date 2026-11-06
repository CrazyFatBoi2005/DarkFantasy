import bpy, json, math, shutil, bmesh
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
out=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/class-accessories-batch/full-outfits/gloves')
base=out.parents[1]/'meshy';body=json.load(open(out.parent/'body.json'))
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
  fitted=rbf_fit(src,dest,v[:,[0,2]])
  # Source depth has very loose stylised proportions; target thickness follows actual palm thickness.
  thickness=max(.08,min(.11,np.ptp(handpts[:,2])*1.2))
  source_depth=np.ptp(v[:,1])
  for vi,sv in enumerate(v):
   nearby=v[np.linalg.norm(v[:,[0,2]]-sv[[0,2]],axis=1)<.09,1];lo,hi=nearby.min(),nearby.max();mid=(lo+hi)*.5;half=max(.018,(hi-lo)*.5);rho=np.clip((sv[1]-mid)/half,-1.2,1.2);fitted[vi,2]+=rho*.034
  # Cap centre landmarks require local breadth; retain a small allowance around target bones.
  # Correct penetration against the real base hand only, with outward normal inferred from bone centres.
  tri=np.array(body['triangles']).reshape(-1,3);handfaces=[tuple(t) for t in tri if hmask[t].sum()>=2]
  tree=BVHTree.FromPolygons([Vector(p) for p in B],handfaces,all_triangles=True)
  bonecenters=np.array([bn[bones[i]['name']] for i in handids]);pushed=0
  for i,p in enumerate(fitted):
   near,norm,fi,dist=tree.find_nearest(Vector(p))
   if near is None or dist>.06:continue
   q=np.array(near);normal=np.array(norm);center=bonecenters[np.argmin(np.linalg.norm(bonecenters-q,axis=1))]
   if np.dot(normal,q-center)<0:normal=-normal
   signed=np.dot(p-q,normal)
   if signed<.007:
    fitted[i]=q+normal*.008;pushed+=1
  # Close the cover over low-poly planar finger faces, which can otherwise pierce between fitted vertices.
  for vi,p in enumerate(fitted):
   sv=v[vi];nearby=v[np.linalg.norm(v[:,[0,2]]-sv[[0,2]],axis=1)<.09,1];mid=(nearby.min()+nearby.max())*.5;half=max(.018,(nearby.max()-nearby.min())*.5);rho=(sv[1]-mid)/half
   ds=np.linalg.norm(handpts[:,:2]-p[:2],axis=1);nearhand=handpts[ds<max(.022,ds.min()+.006)]
   if rho>.1:p[2]=max(p[2],nearhand[:,2].max()+.012)
   elif rho<-.1:p[2]=min(p[2],nearhand[:,2].min()-.012)
   fitted[vi]=p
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
