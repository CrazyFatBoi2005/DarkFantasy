import bpy, os, json
from mathutils import Vector
root='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig'
bpy.ops.wm.open_mainfile(filepath=root+'/WoollyWanderer-corrected-review.blend')
if bpy.context.object and bpy.context.object.mode!='OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
scene=bpy.context.scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
rig.data.pose_position='POSE'
action=rig.animation_data.action
scene.frame_start=int(action.frame_range[0]); scene.frame_end=int(action.frame_range[1])-1
scene.render.fps=30
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True)
for o in scene.objects:
 if o.type=='MESH': o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=root+'/WoollyWanderer-corrected-walking.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0.0,path_mode='COPY',embed_textures=True,axis_forward='-Z',axis_up='Y')
# Normalize presentation only; exported FBX above retains supplied transforms.
roots=[o for o in scene.objects if o.parent is None]
normalizer=bpy.data.objects.new('ReviewScaleOnly',None);scene.collection.objects.link(normalizer)
for obj in roots: obj.parent=normalizer
normalizer.scale=(100,100,100)
meshes=[o for o in scene.objects if o.type=='MESH']
points=[]
for f in range(scene.frame_start,scene.frame_end+1):
 scene.frame_set(f); dg=bpy.context.evaluated_depsgraph_get()
 for o in meshes:
  ev=o.evaluated_get(dg)
  points.extend(ev.matrix_world@Vector(c) for c in ev.bound_box)
lo=Vector(tuple(min(v[i] for v in points) for i in range(3)));hi=Vector(tuple(max(v[i] for v in points) for i in range(3)))
center=(lo+hi)/2; size=max(hi-lo)
scene.world.color=(.12,.12,.12)
scene.world.use_nodes=True
bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.17,.19,.23,1);bg.inputs[1].default_value=.5
bpy.ops.object.camera_add(location=center+Vector((1.35,-2.1,1.0))*size)
cam=bpy.context.object;cam.name='ReviewCamera';cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=size*1.5;scene.camera=cam
for name,offset,power,area in [('Key',(-2,-3,4),450,3),('Fill',(3,-1,2),220,3),('Rim',(1,3,3),300,2)]:
 bpy.ops.object.light_add(type='AREA',location=center+Vector(offset)*size)
 light=bpy.context.object;light.name=name;light.data.energy=power;light.data.shape='DISK';light.data.size=area*size;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
scene.render.engine='BLENDER_EEVEE'
scene.render.resolution_x=960;scene.render.resolution_y=720;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.film_transparent=False
os.makedirs(root+'/walk-frames',exist_ok=True)
scene.render.filepath=root+'/walk-frames/frame-'
scene.frame_set(scene.frame_start)
bpy.ops.wm.save_as_mainfile(filepath=root+'/WoollyWanderer-walk-render.blend')
print('REVIEW_BOUNDS',list(lo),list(hi),flush=True)
bpy.ops.render.render(animation=True)
