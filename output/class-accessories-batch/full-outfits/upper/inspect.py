import bpy,json,numpy as np
from pathlib import Path
base=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/class-accessories-batch/meshy')
spec={'S01':'review-v3/S01_Textured.fbx','S02':'repaired-v1/S02_Repaired.fbx','M02':'textured/M02_Main.fbx','R01':'textured/R01_Textured.fbx','R02':'regenerated-v2/textured/R02_Textured.fbx','K01':'regenerated-v2/textured/K01_Textured.fbx','K02':'review-v3/K02_Textured.fbx','K03':'review-v3/K03_Textured.fbx'}
for id,p in spec.items():
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(base/id/p))
 vs=np.array([list(o.matrix_world@v.co) for o in bpy.context.scene.objects if o.type=='MESH' for v in o.data.vertices])
 print(id,'min',vs.min(axis=0),'max',vs.max(axis=0),'mean',vs.mean(axis=0))
