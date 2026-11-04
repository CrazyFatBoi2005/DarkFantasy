import bpy,json,numpy as np, math,shutil,ast
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
root=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/class-accessories-batch/full-outfits/gloves');out=root/'v3';out.mkdir(exist_ok=True)
body=json.load(open(root.parent/'body.json'));B=np.array(body['vertices']);T=np.array(body['triangles']).reshape(-1,3);bones=body['bones'];bn={b['name']:np.array(b['position']) for b in bones}
N=np.zeros_like(B)
for a,b,c in T:
 n=np.cross(B[b]-B[a],B[c]-B[a]);N[a]+=n;N[b]+=n;N[c]+=n
groups={}
for i,p in enumerate(B):groups.setdefault(tuple(np.round(p,6)),[]).append(i)
for ids in groups.values():N[ids]=N[ids].sum(axis=0)
N/=np.maximum(np.linalg.norm(N,axis=1)[:,None],1e-9)
def bl(p):return (float(p[0]),float(-p[2]),float(p[1]))
landmarks=ast.literal_eval(next(n.value for n in ast.parse((root/'fit_v2.py').read_text()).body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='landmarks' for t in n.targets)))
manifest=[]
for item in json.load(open(root/'v2/manifest.json')):
 name=item['id'];side='Left' if name.endswith('L') else 'Right';d=json.load(open(item['json']));V=np.array(d['vertices']);F=np.array(d['triangles']).reshape(-1,3);U=np.array(d['uv']);hand=bn['mixamorig:'+side+'Hand'];fingernames=['Thumb','Index','Middle','Ring','Pinky']
 fingerids={i for i,b in enumerate(bones) if any(side+'Hand'+f in b['name'] for f in fingernames)};handids={i for i,b in enumerate(bones) if side+'Hand' in b['name']}
 fw=np.array([sum(w for bi,w in ws if bi in fingerids) for ws in body['weights']]);hw=np.array([sum(w for bi,w in ws if bi in handids) for ws in body['weights']]);hmask=hw>.2
 palmend=np.mean([bn['mixamorig:'+side+'Hand'+f+'1'] for f in fingernames[1:]],axis=0);axis=palmend-hand;length=np.linalg.norm(axis);axis/=length
 # Keep original Meshy cuff and proximal palm. Distal palm/webbing patch overlaps the seam.
 prog=(V-hand)@axis;keep=prog[F].max(axis=1)<length*.62
 # Original source cuff/palm is fitted affinely, avoiding the folded v2 palm warp.
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=d['source']);so=next(o for o in bpy.context.scene.objects if o.type=='MESH');sm=so.data;sm.calc_loop_triangles();sv=np.array([tuple(so.matrix_world@vv.co) for vv in sm.vertices]);sw=np.mean(sv[sv[:,2]<-.30],axis=0)
 transverse=bn['mixamorig:'+side+'HandIndex1']-bn['mixamorig:'+side+'HandPinky1'];transverse-=axis*np.dot(transverse,axis);transverse/=np.linalg.norm(transverse)
 source_sign=1 if name.startswith(('S06','M06')) else -1
 oldverts=[];uvs=[];weights=[];faces=[]
 for tr in sm.loop_triangles:
  if max(sv[vi,2] for vi in tr.vertices)>.03:continue
  mid=sv[list(tr.vertices)].mean(axis=0)
  if any(sv[vi,0]*source_sign>.16 and sv[vi,2]>-.28 for vi in tr.vertices):continue
  face=[]
  for vi,li in zip(tr.vertices,tr.loops):
   q=sv[vi];along=(q[2]+.43)*.16-.025;width=(q[0]-sw[0])*source_sign*.19;depth=(q[1]-sw[1])*.15
   p=hand+axis*along+transverse*width+np.array([0,0,depth]);face.append(len(oldverts));oldverts.append(p.tolist());uvs.append(list(sm.uv_layers.active.data[li].uv));nearest=int(np.argmin(np.sum((B-p)**2,axis=1)));weights.append(body['weights'][nearest])
  faces.append(face)
 retained_count=len(faces)
 # Transfer original UV by closest triangle projection, retaining left/right independently.
 sourceV=[];sourceU=[];sourceF=[]
 for tr in sm.loop_triangles:
  face=[]
  for vi,li in zip(tr.vertices,tr.loops):face.append(len(sourceV));sourceV.append(sv[vi]);sourceU.append(tuple(sm.uv_layers.active.data[li].uv))
  sourceF.append(face)
 SV=np.array(sourceV);SU=np.array(sourceU);SF=np.array(sourceF);tree=BVHTree.FromPolygons([Vector(v) for v in SV],sourceF,all_triangles=True)
 patchids={};sourcepoints={}
 def patchvertex(bi):
  if bi in patchids:return patchids[bi]
  p=B[bi]+N[bi]*.0045
  totals=[sum(w for bo,w in body['weights'][bi] if side+'Hand'+f in bones[bo]['name']) for f in fingernames];j=int(np.argmax(totals));lm=landmarks[name[:3]]
  if totals[j]>.15:
   p1=bn['mixamorig:'+side+'Hand'+fingernames[j]+'1'];p3=bn['mixamorig:'+side+'Hand'+fingernames[j]+'3'];ta=p3-p1;tl=np.linalg.norm(ta);ta/=tl;tp=np.cross([0,0,1],ta);tp/=np.linalg.norm(tp)
   sb=np.array(lm['bases'][j]);st=np.array(lm['tips'][j]);sa=st-sb;sp=np.array([-sa[1],sa[0]]);sp/=np.linalg.norm(sp)
   if np.dot(sp,np.array(lm['bases'][1])-lm['bases'][4])*np.dot(tp,transverse)<0:tp=-tp
   phase=np.clip(np.dot(p-p1,ta)/(tl*1.25),0,1);sq=sb+sa*phase+sp*np.dot(p-p1,tp)*4
   sourcepoint=np.array([sq[0],(p[2]-p1[2])*5,sq[1]])
  else:sourcepoint=np.array([sw[0]+np.dot(p-hand,transverse)/(.19*source_sign),(p[2]-hand[2])/.15,((p-hand)@axis+.025)/.16-.43])
  sourcepoints[bi]=sourcepoint
  loc,normal,fi,dist=tree.find_nearest(Vector(sourcepoint));abc=SV[SF[fi]];a,b,c=abc;ab=b-a;ac=c-a;ap=np.array(loc)-a;den=np.dot(ab,ab)*np.dot(ac,ac)-np.dot(ab,ac)**2
  if abs(den)>1e-14:
   vv=(np.dot(ac,ac)*np.dot(ap,ab)-np.dot(ab,ac)*np.dot(ap,ac))/den;ww=(np.dot(ab,ab)*np.dot(ap,ac)-np.dot(ab,ac)*np.dot(ap,ab))/den;uv=(1-vv-ww)*SU[SF[fi,0]]+vv*SU[SF[fi,1]]+ww*SU[SF[fi,2]]
  else:uv=SU[SF[fi,0]]
  idx=len(oldverts);patchids[bi]=idx;oldverts.append(p.tolist());uvs.append(uv.tolist());weights.append(body['weights'][bi]);return idx
 bodyprog=(B-hand)@axis
 for t in T:
  if not (hw[t].max()>.2 and bodyprog[t].max()>-.015):continue
  ids=[patchvertex(int(bi)) for bi in t]
  sq=np.mean([sourcepoints[int(bi)] for bi in t],axis=0);loc,n,fi,dist=tree.find_nearest(Vector(sq));a,b,c=SV[SF[fi]];ab=b-a;ac=c-a;ap=np.array(loc)-a;den=np.dot(ab,ab)*np.dot(ac,ac)-np.dot(ab,ac)**2
  if abs(den)>1e-14:
   vv=(np.dot(ac,ac)*np.dot(ap,ab)-np.dot(ab,ac)*np.dot(ap,ac))/den;ww=(np.dot(ab,ab)*np.dot(ap,ac)-np.dot(ab,ac)*np.dot(ap,ab))/den;faceuv=(1-vv-ww)*SU[SF[fi,0]]+vv*SU[SF[fi,1]]+ww*SU[SF[fi,2]]
  else:faceuv=SU[SF[fi,0]]
  polygon=[(np.array(oldverts[ii]),weights[ii]) for ii in ids]
  # Clip connected forearm triangles exactly at cuff base instead of dropping whole faces.
  clipped=[]
  for k,cur in enumerate(polygon):
   prev=polygon[k-1];dc=-np.dot(cur[0]-hand,axis)-.025;dp=-np.dot(prev[0]-hand,axis)-.025
   if (dc<=0)!=(dp<=0):
    tt=dp/(dp-dc);pp=prev[0]+tt*(cur[0]-prev[0]);acc={}
    for bi,w in prev[1]:acc[bi]=acc.get(bi,0)+w*(1-tt)
    for bi,w in cur[1]:acc[bi]=acc.get(bi,0)+w*tt
    ww=sorted(acc.items(),key=lambda x:-x[1])[:4];total=sum(w for bi,w in ww);ww=[[bi,w/total] for bi,w in ww];clipped.append((pp,ww))
   if dc<=0:clipped.append(cur)
  polygon=clipped
  if name.startswith('R07'):
   totals=[sum(sum(w for bi,w in body['weights'][ti] if side+'Hand'+f in bones[bi]['name']) for ti in t)/3 for f in fingernames];j=int(np.argmax(totals))
   if totals[j]>.25:
    p1=bn['mixamorig:'+side+'Hand'+fingernames[j]+'1'];p3=bn['mixamorig:'+side+'Hand'+fingernames[j]+'3'];ta=p3-p1;tl=np.linalg.norm(ta);ta/=tl;limit=tl*.68;clipped=[]
    for k,cur in enumerate(polygon):
     prev=polygon[k-1];dc=np.dot(cur[0]-p1,ta)-limit;dp=np.dot(prev[0]-p1,ta)-limit
     if (dc<=0)!=(dp<=0):
      tt=dp/(dp-dc);pp=prev[0]+tt*(cur[0]-prev[0]);acc={}
      for bi,w in prev[1]:acc[bi]=acc.get(bi,0)+w*(1-tt)
      for bi,w in cur[1]:acc[bi]=acc.get(bi,0)+w*tt
      ww=sorted(acc.items(),key=lambda x:-x[1])[:4];total=sum(w for bi,w in ww);ww=[[bi,w/total] for bi,w in ww];clipped.append((pp,ww))
     if dc<=0:clipped.append(cur)
    polygon=clipped
  face=[]
  for pp,ww in polygon:face.append(len(oldverts));oldverts.append(pp.tolist());uvs.append(faceuv.tolist());weights.append(ww)
  for k in range(1,len(face)-1):faces.append([face[0],face[k],face[k+1]])
 # Remove unreferenced source vertices.
 used=sorted({i for f in faces for i in f});remap={v:i for i,v in enumerate(used)};verts=[oldverts[i] for i in used];uvs=[uvs[i] for i in used];weights=[weights[i] for i in used];faces=[[remap[i] for i in f] for f in faces]
 tex=out/(name+'_Albedo_256.png');shutil.copy2(d['texture'],tex);d.update(vertices=verts,triangles=[i for f in faces for i in f],uv=uvs,weights=weights,texture=str(tex),notes='v3 local fingers/webbing retopology from native hand surface; original Meshy cuff and proximal palm retained; UV transferred from fitted source; static pose review.')
 (out/(name+'.json')).write_text(json.dumps(d));manifest.append({'id':name,'json':str(out/(name+'.json')),'texture':str(tex),'triangles':len(faces),'retained_source_triangles':retained_count,'patch_triangles':len(faces)-retained_count})
 bpy.ops.wm.read_factory_settings(use_empty=True);m=bpy.data.meshes.new(name);m.from_pydata([bl(p) for p in verts],[],faces);m.update();o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o);layer=m.uv_layers.new()
 for po in m.polygons:
  for li in po.loop_indices:layer.data[li].uv=uvs[m.loops[li].vertex_index]
 mat=bpy.data.materials.new('original texture');mat.use_nodes=True;nt=mat.node_tree;texnode=nt.nodes.new('ShaderNodeTexImage');texnode.image=bpy.data.images.load(str(tex));texnode.interpolation='Closest';nt.links.new(texnode.outputs['Color'],next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color']);m.materials.append(mat)
 hm=bpy.data.meshes.new('native hand');hm.from_pydata([bl(p) for p in B],[],[t.tolist() for t in T if hmask[t].sum()>=2]);ho=bpy.data.objects.new('native hand',hm);bpy.context.collection.objects.link(ho);mat=bpy.data.materials.new('skin');mat.diffuse_color=(.36,.41,.16,1);mat.use_nodes=True;mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.36,.41,.16,1);hm.materials.append(mat)
 sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=8;sc.render.resolution_x=640;sc.render.resolution_y=640;sc.render.resolution_percentage=100;sc.world=bpy.data.worlds.new('studio');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.18,.19,.22,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.7
 center=Vector(bl(B[hmask].mean(axis=0)))
 for title,offset,power in [('Key',(-.3,-.5,.7),20),('Fill',(.3,.2,.4),12)]:
  ld=bpy.data.lights.new(title,'AREA');ld.energy=power;ld.size=.5;lo=bpy.data.objects.new(title,ld);sc.collection.objects.link(lo);lo.location=center+Vector(offset);lo.rotation_euler=(center-lo.location).to_track_quat('-Z','Y').to_euler()
 cd=bpy.data.cameras.new('review');co=bpy.data.objects.new('review',cd);sc.collection.objects.link(co);sc.camera=co;cd.type='ORTHO';cd.ortho_scale=.30
 for view,offset in [('front',(0,-1,.05)),('back',(0,1,.05))]:
  co.location=center+Vector(offset);co.rotation_euler=(center-co.location).to_track_quat('-Z','Y').to_euler();sc.render.filepath=str(out/(name+'_'+view+'.png'));bpy.ops.render.render(write_still=True)
(out/'manifest.json').write_text(json.dumps(manifest,indent=2));print(manifest)
