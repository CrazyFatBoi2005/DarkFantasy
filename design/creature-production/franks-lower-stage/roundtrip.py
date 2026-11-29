import bpy,sys,json
from pathlib import Path
from mathutils import Vector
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
 assert len(takes)==4 and all(any(a.endswith(k) for a in takes) for k in ('Idle','IdleVariation','Walk','Turn'))
 assert len(mesh.data.uv_layers)>0 and all(v.groups for v in mesh.data.vertices)
