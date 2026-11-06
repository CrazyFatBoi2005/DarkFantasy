import bpy, os, sys
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:]
source,out=args[0],args[1]
bpy.ops.wm.open_mainfile(filepath=source)
if bpy.context.object and bpy.context.object.mode!='OBJECT':bpy.ops.object.mode_set(mode='OBJECT')
scene=bpy.context.scene;rig=next(o for o in scene.objects if o.type=='ARMATURE');rig.data.pose_position='POSE'
if len(args)>2:rig.animation_data.action=bpy.data.actions[args[2]]
action=rig.animation_data.action
scene.frame_start=int(action.frame_range[0]);scene.frame_end=int(action.frame_range[1])-1
roots=[o for o in scene.objects if o.parent is None]
normalizer=bpy.data.objects.new('ReviewScaleOnly',None);scene.collection.objects.link(normalizer)
for obj in roots:obj.parent=normalizer
normalizer.scale=(100,100,100)
meshes=[o for o in scene.objects if o.type=='MESH'];points=[]
for f in range(scene.frame_start,scene.frame_end+1):
 scene.frame_set(f);dg=bpy.context.evaluated_depsgraph_get()
 for o in meshes:
  ev=o.evaluated_get(dg);points.extend(ev.matrix_world@Vector(c) for c in ev.bound_box)
lo=Vector(tuple(min(v[i] for v in points) for i in range(3)));hi=Vector(tuple(max(v[i] for v in points) for i in range(3)));center=(lo+hi)/2;size=max(hi-lo)
scene.world.use_nodes=True;bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.17,.19,.23,1);bg.inputs[1].default_value=.5
bpy.ops.object.camera_add();cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=size*1.5;scene.camera=cam
for name,offset,power,area in [('Key',(-2,-3,4),450,3),('Fill',(3,-1,2),220,3),('Rim',(1,3,3),300,2)]:
 bpy.ops.object.light_add(type='AREA',location=center+Vector(offset)*size);light=bpy.context.object;light.name=name;light.data.energy=power;light.data.shape='DISK';light.data.size=area*size;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
scene.render.engine='BLENDER_EEVEE';scene.render.resolution_x=768;scene.render.resolution_y=576;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.film_transparent=False
for view,offset in [('quarter',(1.35,-2.1,1.0)),('side',(2.2,0,.25))]:
 os.makedirs(out+'/'+view,exist_ok=True);cam.location=center+Vector(offset)*size;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=out+'/'+view+'/frame-';bpy.ops.render.render(animation=True)
print('Gait render complete',source,out,flush=True)
