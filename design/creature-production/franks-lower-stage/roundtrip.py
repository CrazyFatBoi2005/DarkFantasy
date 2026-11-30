import bpy,sys
from pathlib import Path
out=Path(sys.argv[sys.argv.index('--')+1])
for path in sorted(out.glob('*.fbx')):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.context.scene.render.fps=24
 bpy.ops.import_scene.fbx(filepath=str(path), automatic_bone_orientation=False)
 rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
 mesh=next(o for o in bpy.data.objects if o.type=='MESH')
 rig.animation_data.action=None
 rig.data.pose_position='REST'
 geo=[tuple(mesh.matrix_world@v.co) for v in mesh.data.vertices]
 ranges=list(zip(*geo))
 takes={a.name:tuple(a.frame_range) for a in bpy.data.actions}
 print(path.name,'takes',takes,'world bounds',[(round(min(x),4),round(max(x),4)) for x in ranges], 'bones',len(rig.data.bones), 'vertices with weights',sum(bool(v.groups) for v in mesh.data.vertices))
 names={'Idle','IdleVariation','Walk','Turn','Inspect','ReleaseReady','PenIdle','PenVariation'}
 if path.stem=='RustMonster': names.add('InspectionReply')
 if path.stem=='BlinkDog': names.add('NightReveal')
 assert {name.rsplit('|',1)[-1] for name in takes} == names
 assert max(v[2] for v in geo)>0.28 and abs(min(v[2] for v in geo)) < .0002
 assert len(mesh.data.uv_layers)>0 and all(v.groups for v in mesh.data.vertices)
