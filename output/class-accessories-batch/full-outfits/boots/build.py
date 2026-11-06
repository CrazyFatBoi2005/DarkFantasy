import bpy,json,math,shutil
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
ROOT=Path('/Users/1nternetdirector/Unity/DarkFantasy');OUT=ROOT/'output/class-accessories-batch/full-outfits/boots';OUT.mkdir(exist_ok=True)
BODY=json.loads((ROOT/'output/class-accessories-batch/full-outfits/body.json').read_text());bv=np.array(BODY['vertices']);bones=BODY['bones']
def load(path):
 before=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(path));obs=[o for o in set(bpy.data.objects)-before if o.type=='MESH'];o=obs[0];bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return o
bpy.ops.wm.read_factory_settings(use_empty=True)
# Transfer the approved palette/panel arrangement from old boot to new geometry, keeping new silhouette.
old=load(ROOT/'output/class-accessories-batch/meshy/M05/textured/M05_Main.fbx');old.data.calc_loop_triangles()
old_v=[v.co.copy() for v in old.data.vertices];old_t=[tuple(t.vertices) for t in old.data.loop_triangles];old_uv=[[old.data.uv_layers.active.data[l].uv.copy() for l in t.loops] for t in old.data.loop_triangles]
tree=BVHTree.FromPolygons(old_v,old_t,all_triangles=True)
oldtex=bpy.data.images.load(str(ROOT/'output/class-accessories-batch/meshy/M05/textured/M05_Main_Albedo_256.png'));ow,oh=oldtex.size;oldpix=np.array(oldtex.pixels[:]).reshape(oh,ow,4)
oldmin=np.min(np.array(old_v),axis=0);oldmax=np.max(np.array(old_v),axis=0)
new=load(ROOT/'output/class-accessories-batch/meshy/M05/regenerated-v2/source.fbx');new.name='M05';new.data.calc_loop_triangles();nv=np.array([v.co[:] for v in new.data.vertices]);nmin=nv.min(0);nmax=nv.max(0)
bpy.context.view_layer.objects.active=new;bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(68),island_margin=.025);bpy.ops.object.mode_set(mode='OBJECT');new.data.calc_loop_triangles()
adj={v.index:set() for v in new.data.vertices}
for e in new.data.edges:
 a,b=e.vertices;adj[a].add(b);adj[b].add(a)
component_sizes={}
for vi in adj:
 if vi in component_sizes:continue
 seen={vi};todo=[vi]
 while todo:
  q=todo.pop()
  for nn in adj[q]:
   if nn not in seen:seen.add(nn);todo.append(nn)
 for nn in seen:component_sizes[nn]=len(seen)
N=256;pixels=np.zeros((N,N,4),dtype=np.float32);pixels[:]=(.1,.12,.2,1);mask=np.zeros((N,N),bool)
for tri in new.data.loop_triangles:
 uv=np.array([new.data.uv_layers.active.data[l].uv[:] for l in tri.loops])*N;a,b,c=uv
 den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
 if abs(den)<1e-8:continue
 coords=nv[list(tri.vertices)]
 for y in range(max(0,int(uv[:,1].min())),min(N,int(uv[:,1].max())+1)):
  for x in range(max(0,int(uv[:,0].min())),min(N,int(uv[:,0].max())+1)):
   u=((b[1]-c[1])*(x+.5-c[0])+(c[0]-b[0])*(y+.5-c[1]))/den;v=((c[1]-a[1])*(x+.5-c[0])+(a[0]-c[0])*(y+.5-c[1]))/den;w=1-u-v
   if min(u,v,w)<-.001:continue
   p=np.array([u,v,w])@coords;p=(p-nmin)/(nmax-nmin)*(oldmax-oldmin)+oldmin
   co,normal,index,dist=tree.find_nearest(Vector(p))
   if index is None:continue
   inds=old_t[index];tuv=old_uv[index];hituv=barycentric_transform(co,*[old_v[i] for i in inds],*[Vector((q.x,q.y,0)) for q in tuv]);xx=min(ow-1,max(0,int(hituv.x*ow)));yy=min(oh-1,max(0,int(hituv.y*oh)))
   # Surface regions follow the new boot; disconnected buckle/tongue are explicit hardware.
   original=np.array([u,v,w])@coords
   z=original[2];cx=float(coords[:,0].mean());cy=float(coords[:,1].mean());cz=float(coords[:,2].mean())
   # Main garment, sole, cuff binding and ankle strap. Hardware meshes are separated components.
   col=np.array([.17,.19,.29])
   if z < -.25: col=np.array([.055,.05,.055])
   elif z < -.235: col=np.array([.22,.13,.10])
   if z > .278: col=np.array([.25,.105,.16])
   if .015 < z < .123: col=np.array([.25,.105,.16])
   comp_size=component_sizes[tri.vertices[0]]
   if comp_size==14: col=np.array([.25,.105,.16])
   elif comp_size in (28,10): col=np.array([.43,.31,.105])
   noise=(((x//2*11+y//2*23)%9)/8-.5)*.017
   pixels[y,x,:3]=np.clip(col+noise,0,1);pixels[y,x,3]=1;mask[y,x]=True
for _ in range(4):
 oldmask=mask.copy();src=pixels.copy()
 for dy,dx in [(1,0),(-1,0),(0,1),(0,-1)]:
  valid=np.roll(oldmask,(dy,dx),(0,1))&~mask
  if dy==1:valid[0]=False
  if dy==-1:valid[-1]=False
  if dx==1:valid[:,0]=False
  if dx==-1:valid[:,-1]=False
  pixels[valid]=np.roll(src,(dy,dx),(0,1))[valid];mask[valid]=True
im=bpy.data.images.new('M05_Diffuse256',N,N);im.pixels.foreach_set(pixels.ravel());im.filepath_raw=str(OUT/'M05_Diffuse256.png');im.file_format='PNG';im.save()
bpy.data.objects.remove(old,do_unlink=True)
r=load(ROOT/'output/class-accessories-batch/meshy/R06/regenerated-v2/textured/R06_Textured.fbx');r.name='R06';shutil.copy2(ROOT/'output/class-accessories-batch/meshy/R06/regenerated-v2/textured/R06_Diffuse256.png',OUT/'R06_Diffuse256.png')

def material(name,path):
 m=bpy.data.materials.new(name);m.use_nodes=True;n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');n.inputs['Roughness'].default_value=.9;t=m.node_tree.nodes.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(path));t.interpolation='Closest';m.node_tree.links.new(t.outputs['Color'],n.inputs['Base Color']);return m
mats={k:material(k,OUT/(k+'_Diffuse256.png')) for k in ['M05','R06']}
results=[];render_objs=[]
for src in [new,r]:
 src.data.calc_loop_triangles();raw=np.array([v.co[:] for v in src.data.vertices]); # Blender: up Z, toe -X
 canonical=np.stack([-raw[:,1],raw[:,2],-raw[:,0]],axis=1)
 # Cuff centre from top ring, not whole bounding box.
 bmin=canonical.min(0);bmax=canonical.max(0);upper=canonical[canonical[:,1]>bmax[1]-(bmax[1]-bmin[1])*.13];cuff=(upper.min(0)+upper.max(0))*.5
 for side in ['Left','Right']:
  footidx=next(i for i,b in enumerate(bones) if b['name']=='mixamorig:'+side+'Foot');toeidx=next(i for i,b in enumerate(bones) if b['name']=='mixamorig:'+side+'ToeBase');ankle=np.array(bones[footidx]['position']);toe=np.array(bones[toeidx]['position'])
  forward=toe-ankle;forward[1]=0;forward/=np.linalg.norm(forward);up=np.array([0,1,0]);right=np.cross(up,forward);frame=np.column_stack([right,up,forward])
  points=bv[[sum(w for j,w in weights if j in (footidx,toeidx))>.35 for weights in BODY['weights']]];local=(points-ankle)@frame;fmin=local.min(0);fmax=local.max(0)
  cv=canonical.copy();cf=cuff.copy()
  if side=='Left':cv[:,0]*=-1;cf[0]*=-1
  mn=cv.min(0);mx=cv.max(0)
  sx=max((fmax[0]+.014)/(mx[0]-cf[0]),(-fmin[0]+.014)/(cf[0]-mn[0]))*1.22
  sz=max((fmax[2]+.016)/(mx[2]-cf[2]),(-fmin[2]+.016)/(cf[2]-mn[2]))*1.22
  sy=max(.235,(fmax[1]-fmin[1])*1.65)/(mx[1]-mn[1]);scale=np.array([sx,sy,sz]);offset=np.array([-cf[0]*sx,fmin[1]-.025-mn[1]*sy,-cf[2]*sz]);fitted=(cv*scale+offset)@frame.T+ankle
  verts=[];uvs=[];tris=[]
  for t in src.data.loop_triangles:
   start=len(verts)
   order=list(range(3)) if side=='Right' else [0,2,1]
   for k in order:
    verts.append(fitted[t.vertices[k]].tolist());uvs.append(list(src.data.uv_layers.active.data[t.loops[k]].uv))
   tris.extend([start,start+1,start+2])
  data={'id':src.name+'_'+side,'slot':side.lower()+'-foot','texture':str(OUT/(src.name+'_Diffuse256.png')),'bone':'mixamorig:'+side+'Foot','vertices':verts,'triangles':tris,'uv':uvs}
  (OUT/(data['id']+'.json')).write_text(json.dumps(data,separators=(',',':')))
  # Use exactly the JSON mesh for the review render.
  mesh=bpy.data.meshes.new(data['id']);mesh.from_pydata([(v[0],-v[2],v[1]) for v in verts],[],[tris[i:i+3] for i in range(0,len(tris),3)]);mesh.update();uv=mesh.uv_layers.new()
  for loop in mesh.loops:uv.data[loop.index].uv=uvs[loop.vertex_index]
  ob=bpy.data.objects.new(data['id'],mesh);bpy.context.scene.collection.objects.link(ob);ob.data.materials.append(mats[src.name]);render_objs.append(ob)
  results.append({'id':data['id'],'triangles':len(tris)//3,'json':str(OUT/(data['id']+'.json')),'scale':scale.tolist(),'ankle':ankle.tolist()})
 src.hide_render=True;src.hide_viewport=True
# Gray body for checking toes and ankle coverage.
mesh=bpy.data.meshes.new('Body');mesh.from_pydata([(p[0],-p[2],p[1]) for p in BODY['vertices']],[],[BODY['triangles'][i:i+3] for i in range(0,len(BODY['triangles']),3)]);mesh.update();ob=bpy.data.objects.new('Base body',mesh);bpy.context.scene.collection.objects.link(ob)
mat=bpy.data.materials.new('Body review');mat.diffuse_color=(.35,.4,.22,1);mat.use_nodes=True;next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=(.35,.4,.22,1);ob.data.materials.append(mat)
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=24;scene.render.resolution_x=1000;scene.render.resolution_y=700;scene.render.resolution_percentage=100;scene.world=bpy.data.worlds.new('World');scene.world.use_nodes=True;next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.15,.17,.2,1)
for pos,power,size in [((0,-2,3),120,3),((2,1,2),70,2)]:
 d=bpy.data.lights.new('Light','AREA');d.energy=power;d.shape='DISK';d.size=size;o=bpy.data.objects.new('Light',d);scene.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector((0,0,.2))-o.location).to_track_quat('-Z','Y').to_euler()
d=bpy.data.cameras.new('Camera');c=bpy.data.objects.new('Camera',d);scene.collection.objects.link(c);scene.camera=c;d.type='ORTHO';d.ortho_scale=.82;c.location=(.65,-1.4,.55);c.rotation_euler=(Vector((0,0,.19))-c.location).to_track_quat('-Z','Y').to_euler();scene.view_settings.view_transform='AgX'
for label in ['M05','R06']:
 for o in render_objs:o.hide_render=not o.name.startswith(label)
 scene.render.filepath=str(OUT/(label+'-fitted.png'));bpy.ops.render.render(write_still=True)
(OUT/'manifest.json').write_text(json.dumps(results,indent=2));bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Boots_Fitted.blend'));print('RESULT',results)
