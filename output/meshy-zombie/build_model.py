"""Prepare the supplied Meshy texture and a mesh fitted to the existing game rig.
Run with Blender --background --python. Source FBX is never modified.
"""
import bpy,bmesh,json,math,os
import numpy as np
from mathutils import Vector
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'output/meshy-zombie'; ASSET=ROOT/'Assets/Game/Art/Models/MeshyZombie'
OUT.mkdir(parents=True,exist_ok=True);ASSET.mkdir(parents=True,exist_ok=True)
SOURCE='/Users/1nternetdirector/Downloads/Meshy_AI_Goblin_Squire_20261102_texture_fbx/Meshy_AI_Goblin_Squire_20261102_texture.fbx'
REFERENCE='/Users/1nternetdirector/Desktop/Изображение ChatGPT 2 нояб. 2026 г., 20_46_13.png'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SOURCE)
o=next(o for o in bpy.data.objects if o.type=='MESH');o.name='MeshyZombie'
bpy.context.view_layer.objects.active=o;o.select_set(True)
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
m=o.data
bm=bmesh.new();bm.from_mesh(m)
# Close the short source boundary loops and recalculate consistent normals.
boundary=[e for e in bm.edges if e.is_boundary]
bmesh.ops.holes_fill(bm,edges=boundary,sides=12)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(m);bm.free();m.update()
# Keep the supplied UVs and albedo; no generated projection is used.
verts=np.array([v.co[:] for v in m.vertices])
image=next(i for i in bpy.data.images if i.packed_file)
image.filepath_raw=str(ASSET/'MeshyZombie_Albedo.png');image.file_format='PNG';image.save()
mat=m.materials[0]
# Fit the new body to the unchanged game skeleton; preserve its soles/head height and limb joints.
source=verts.copy();fitted=source.copy();z=source[:,2]
fitted[:,2]=np.interp(z,[-.476,-.425,-.31,-.20,.10,.15,.476],[-.926415,-.867,-.729,-.407,.13,.197,.885079])
fitted[:,0]*=np.interp(z,[-.476,-.24,-.18,.15,.476],[1.85,1.85,2.2,2.15,2.15])
fitted[:,1]=source[:,1]*2.05+np.interp(z,[-.476,.10,.17,.22,.476],[.04,.07,.04,-.005,-.005])
for v,p in zip(m.vertices,fitted):v.co=p
m.update()
# Import the original rig for exact bone references, preview posing and export.
before=set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=str(ROOT/'Assets/Game/Art/Models/zombie-rigged.fbx'))
original=next(q for q in set(bpy.data.objects)-before if q.type=='MESH');rig=next(q for q in set(bpy.data.objects)-before if q.type=='ARMATURE')
bone_names=[g.name for g in original.vertex_groups]
bones={b.name:(rig.matrix_world@b.head_local,rig.matrix_world@b.tail_local) for b in rig.data.bones}
weights=[]
def segdist(p,a,b):
 v=b-a;t=max(0,min(1,(p-a).dot(v)/v.length_squared));return (p-(a+t*v)).length
for g in bone_names:o.vertex_groups.new(name=g)
for i,(sp,fp) in enumerate(zip(source,fitted)):
 x,y,z=sp;p=Vector(fp);side='Left' if x>=0 else 'Right'
 # The raised shoulder plate overlaps the neck's height band, but is not skull geometry.
 if .132<z<.178 and abs(x)>.085:w={side+'UpperArm':1.0}
 elif z>=.155:w={'Head':1.0}
 elif z<-.24:
  if z<-.397:w={side+'Foot':1.0}
  elif z<-.380:
   t=(z+.397)/.017;w={side+'Foot':1-t,side+'LowerLeg':t}
  elif z<-.329:w={side+'LowerLeg':1.0}
  elif z<-.292:
   t=(z+.329)/.037;w={side+'LowerLeg':1-t,side+'UpperLeg':t}
  else:w={side+'UpperLeg':1.0}
 elif abs(x)>.135 and z<.13 and z>-.235:
  ns=[side+'UpperArm',side+'LowerArm',side+'Hand']
  ds=np.array([segdist(p,*bones[n]) for n in ns]);j=np.argsort(ds)[:2];vals=1/(ds[j]+.008)**4;vals/=vals.sum();w={ns[k]:float(a) for k,a in zip(j,vals)}
  if z>.075 and x>.08:w={side+'UpperArm':1.0}
 elif -.12<z<-.066 and abs(x)<.135:w={'Hips':1.0}
 elif z>.132:
  t=min(1,(z-.132)/.023);w={'Neck':1-t,'Head':t}
 elif z>.005:
  t=min(1,(z-.005)/.085);w={'Spine':1-t,'Chest':t}
 elif z>-.11:
  t=(z+.11)/.115;w={'Hips':1-t,'Spine':t}
 else:w={'Hips':1.0}
 if .205<abs(x)<.262 and -.15<z<-.075:w={side+'LowerArm':1.0}
 w={k:v for k,v in w.items() if v>1e-5};total=sum(w.values());w={k:v/total for k,v in w.items()}
 for name,value in w.items():o.vertex_groups[name].add([i],value,'REPLACE')
 weights.append(w)
mod=o.modifiers.new('Game skeleton','ARMATURE');mod.object=rig;o.parent=rig;o.matrix_parent_inverse=rig.matrix_world.inverted()
bpy.data.objects.remove(original,do_unlink=True)
m.calc_loop_triangles()
# Unity imports the payload against the original avatar and maps bone names to its renderer order.
data={'vertices':[dict(zip(('x','y','z'),map(float,p))) for p in fitted],'normals':[dict(zip(('x','y','z'),v.normal[:])) for v in m.vertices],'uv':[dict(zip(('x','y'),v.uv[:])) for v in m.uv_layers.active.data],'loops':[l.vertex_index for l in m.loops], 'triangles':[i for t in m.loop_triangles for i in t.loops], 'weights':[{'names':list(w),'values':list(w.values())} for w in weights], 'sourceBones':[{'name':n,'position':dict(zip(('x','y','z'),bones[n][0]))} for n in ['Hips','Head','LeftFoot','RightFoot']],'source':'Meshy_AI_Goblin_Squire_20261102_texture.fbx','triangleCount':len(m.loop_triangles)}
(ASSET/'MeshyZombie_Source.json').write_text(json.dumps(data,separators=(',',':')))
# Portable, editable asset with the exact existing skeleton.
bpy.ops.object.select_all(action='DESELECT');o.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(OUT/'MeshyZombie_Rigged.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True)
image.pack();bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MeshyZombie.blend'))
# Neutral inspection previews using the same atlas, with restrained additional lighting.
s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=16;s.cycles.use_denoising=True
s.world=bpy.data.worlds.new('Preview World');s.world.color=(.35,.35,.35)
for pos,power,size in [((-3,-4,5),400,4),((3,-1,2),180,3),((0,3,4),250,3)]:
 bpy.ops.object.light_add(type='AREA',location=pos);light=bpy.context.object;light.data.energy=power;light.data.shape='DISK';light.data.size=size;light.rotation_euler=(Vector((0,0,0))-light.location).to_track_quat('-Z','Y').to_euler()
s.render.resolution_x=800;s.render.resolution_y=900;s.render.resolution_percentage=100
s.view_settings.view_transform='Standard'
bpy.ops.object.camera_add();cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=2.13;s.camera=cam
for name,pos in [('front',(0,-4,.05)),('three-quarter',(2,-4,.10)),('back',(0,4,.05))]:
 cam.location=pos;cam.rotation_euler=(Vector((0,0,-.02))-cam.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)
print('PREPARED',len(m.vertices),'vertices',len(m.loop_triangles),'triangles',len(rig.data.bones),'bones')
