import bpy,json
from pathlib import Path
root=Path('/Users/1nternetdirector/Unity/DarkFantasy')
for label,fn in [('M05','output/class-accessories-batch/meshy/M05/regenerated-v2/source.fbx'),('R06','output/class-accessories-batch/meshy/R06/regenerated-v2/textured/R06_Textured.fbx')]:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(root/fn));o=next(o for o in bpy.context.scene.objects if o.type=='MESH');v=[o.matrix_world@p.co for p in o.data.vertices]
 print(label, 'bounds',[(min(p[i] for p in v),max(p[i] for p in v)) for i in range(3)],'verts',len(v),'uv',len(o.data.uv_layers))
 print('TOP', [tuple(p) for p in v if p.z>max(p.z for p in v)-.05][:15])
