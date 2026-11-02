import bpy
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
p=Path('/Users/1nternetdirector/Downloads/Meshy_AI_Gloom_Sprout_biped/Meshy_AI_Gloom_Sprout_biped_Animation_Walking_withSkin.fbx')
bpy.ops.import_scene.fbx(filepath=str(p))
for o in bpy.data.objects:
 if o.type=='ARMATURE':
  o.animation_data_clear();o.data.pose_position='REST'
s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=8
s.world=bpy.data.worlds.new('World');s.world.color=(.35,.35,.35)
s.render.resolution_x=640;s.render.resolution_y=720;s.render.resolution_percentage=100
s.view_settings.view_transform='Standard'
for pos,power in [((-3,-4,4),350),((3,-1,3),150)]:
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.shape='DISK';o.data.size=4;o.rotation_euler=(Vector((0,0,.85))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;s.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=1.95
for name,pos in [('front',(0,-4,.9)),('three-quarter',(2,-4,.9))]:
 cam.location=pos;cam.rotation_euler=(Vector((0,0,.85))-cam.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(root/'output/gloom-sprout'/f'{name}.png');bpy.ops.render.render(write_still=True)
