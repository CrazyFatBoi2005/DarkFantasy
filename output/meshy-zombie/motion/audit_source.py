import bpy,json,math
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='/Users/1nternetdirector/Downloads/Meshy_AI_Goblin_Squire_biped/Meshy_AI_Goblin_Squire_biped_Animation_all_without_skin.fbx')
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
scene=bpy.context.scene;scene.frame_set(2)
initial={b.name:(b.matrix.to_quaternion().copy(),(rig.matrix_world@b.head).copy()) for b in rig.pose.bones}
angle=0;distance=0;angle_bone='';distance_bone='';activity=[];max_frame=0
for frame in range(2,532):
 scene.frame_set(frame)
 frame_distance=0
 for b in rig.pose.bones:
  q,p=initial[b.name];a=q.rotation_difference(b.matrix.to_quaternion()).angle;a=min(a,2*math.pi-a);d=(rig.matrix_world@b.head-p).length
  if a>angle:angle=a;angle_bone=b.name
  if d>distance:distance=d;distance_bone=b.name;max_frame=frame
  frame_distance=max(frame_distance,d)
 activity.append([frame,round(frame_distance,5)])
report={'source_bones':len(rig.data.bones),'frame_start':2,'frame_end':531,'fps':scene.render.fps,'maximum_bone_angle_degrees':math.degrees(angle),'angle_bone':angle_bone,'maximum_world_bone_displacement_m':distance,'displacement_bone':distance_bone,'max_displacement_frame':max_frame,'active_frames':[v for v in activity if v[1]>.01],'contains_mesh':any(o.type=='MESH' for o in bpy.data.objects)}
p=Path(__file__).with_name('blender-source-audit.json');p.write_text(json.dumps(report,indent=2));print(json.dumps(report))
