import bpy, math, json, shutil
import numpy as np
from pathlib import Path
from mathutils import Vector
out=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/teeth-models/v1')
bpy.ops.wm.open_mainfile(filepath=str(out/'inspection.blend'))
objs=sorted([o for o in bpy.context.scene.objects if o.type=='MESH'],key=lambda o:sum((o.matrix_world@v.co).x for v in o.data.vertices)/len(o.data.vertices))
for i,o in enumerate(objs):
 o.name='Tooth_%02d'%(i+1)
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.035);bpy.ops.object.mode_set(mode='OBJECT')
 for uv in o.data.uv_layers.active.data:uv.uv.x=(uv.uv.x*.92+.04+i)/5;uv.uv.y=uv.uv.y*.92+.04
 for p in o.data.polygons:p.use_smooth=False
# Paint shared atlas from surface height, not arbitrary face colors. Opaque ivory padding.
N=256
pix=np.zeros((N,N,4),dtype=np.float32);pix[:]=(.82,.76,.59,1)
mask=np.zeros((N,N),dtype=bool)
for o in objs:
 m=o.data;m.calc_loop_triangles();zs=[v.co.z for v in m.vertices];lo,hi=min(zs),max(zs)
 for tri in m.loop_triangles:
  uv=np.array([m.uv_layers.active.data[l].uv[:] for l in tri.loops])*N
  heights=np.array([(m.vertices[v].co.z-lo)/(hi-lo) for v in tri.vertices])
  a,b,c=uv;den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
  if abs(den)<1e-7:continue
  for y in range(max(0,int(uv[:,1].min())),min(N,int(uv[:,1].max())+1)):
   for x in range(max(0,int(uv[:,0].min())),min(N,int(uv[:,0].max())+1)):
    u=((b[1]-c[1])*(x+.5-c[0])+(c[0]-b[0])*(y+.5-c[1]))/den
    v=((c[1]-a[1])*(x+.5-c[0])+(a[0]-c[0])*(y+.5-c[1]))/den;w=1-u-v
    if min(u,v,w)<-.001:continue
    h=float(np.dot([u,v,w],heights));t=max(0,min(1,(h-.12)/.45));t=t*t*(3-2*t)
    col=np.array([.65,.54,.30])*(1-t)+np.array([.88,.835,.68])*t
    variation=(((x//3*31+y//3*17)%13)/12-.5)*.025
    pix[y,x,:3]=np.clip(col+variation,0,1);mask[y,x]=True
# Dilate UV borders without wrapping around atlas.
for _ in range(5):
 old=mask.copy();src=pix.copy()
 for dy,dx in [(0,1),(0,-1),(1,0),(-1,0)]:
  shifted=np.roll(old,(dy,dx),(0,1));valid=shifted&~mask
  if dy==1:valid[0]=False
  if dy==-1:valid[-1]=False
  if dx==1:valid[:,0]=False
  if dx==-1:valid[:,-1]=False
  pix[valid]=np.roll(src,(dy,dx),(0,1))[valid];mask[valid]=True
image=bpy.data.images.new('Teeth_Diffuse256',width=N,height=N,alpha=False)
image.pixels.foreach_set(pix.ravel());image.filepath_raw=str(out/'Teeth_Diffuse256.png');image.file_format='PNG';image.save()
mat=bpy.data.materials.new('Teeth_Ivory');mat.use_nodes=True
bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Roughness'].default_value=.86
tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
report=[]
for o in objs:
 o.data.materials.clear();o.data.materials.append(mat)
 # Origin at root tip, preserving geometry in the assembled lineup.
 pts=[o.matrix_world@v.co for v in o.data.vertices];zmin=min(v.z for v in pts);root=[v for v in pts if v.z<zmin+.018]
 bpy.context.scene.cursor.location=Vector((sum(v.x for v in root)/len(root),sum(v.y for v in root)/len(root),zmin))
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
 loc=o.location.copy();o.location=(0,0,0)
 bpy.ops.export_scene.fbx(filepath=str(out/(o.name+'.fbx')),use_selection=True,object_types={'MESH'},add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True)
 o.location=loc
 import bmesh
 bm=bmesh.new();bm.from_mesh(o.data)
 report.append({'object':o.name,'triangles':len(o.data.loop_triangles),'boundary_edges':sum(e.is_boundary for e in bm.edges),'nonmanifold_edges':sum(not e.is_manifold for e in bm.edges),'uv':len(o.data.uv_layers),'pivot':'root tip','texture':'Teeth_Diffuse256.png'})
 bm.free()
bpy.ops.object.select_all(action='DESELECT')
for o in objs:o.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(out/'Teeth_All_Separated.fbx'),use_selection=True,object_types={'MESH'},add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True)
scene=bpy.context.scene
scene.render.engine='CYCLES';scene.cycles.samples=32
scene.render.resolution_x=1800;scene.render.resolution_y=650;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Tooth studio');scene.world.use_nodes=True
bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.12,.14,.17,1);bg.inputs[1].default_value=.6
for name,pos,power,size in [('Key',(-.5,-1,1.5),60,2),('Fill',(1,0,1),35,1.5)]:
 data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size;o=bpy.data.objects.new(name,data);scene.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector((0,0,0))-o.location).to_track_quat('-Z','Y').to_euler()
camdata=bpy.data.cameras.new('Review');cam=bpy.data.objects.new('Review',camdata);scene.collection.objects.link(cam);scene.camera=cam;camdata.type='ORTHO';camdata.ortho_scale=1.12
scene.view_settings.view_transform='Standard'
for view,pos in [('front',(0,-2,.65)),('back',(0,2,.65))]:
 cam.location=pos;cam.rotation_euler=(Vector((0,0,0))-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(out/(view+'.png'));bpy.ops.render.render(write_still=True)
cam.location=(0,-2,.65);cam.rotation_euler=(Vector((0,0,0))-cam.location).to_track_quat('-Z','Y').to_euler()
image.pack();bpy.ops.wm.save_as_mainfile(filepath=str(out/'Teeth_Textured.blend'))
(out/'validation.json').write_text(json.dumps(report,indent=2));print('VALIDATION',report)
shutil.copy2('/Users/1nternetdirector/Downloads/Meshy_AI_Low_Poly_Teeth_Study_20261104_generate.fbx',out/'source.fbx')
