import bpy,json
from pathlib import Path
R=Path('/Users/1nternetdirector/Unity/DarkFantasy')
for n in ['StrongmanBoot','StrongmanBootLeft']:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(R/'Assets/Game/Art/ClassAccessories'/(n+'.fbx')))
 for o in bpy.context.scene.objects:
  if o.type!='MESH':continue
  v=[o.matrix_world@p.co for p in o.data.vertices];mn=[min(p[i] for p in v) for i in range(3)];mx=[max(p[i] for p in v) for i in range(3)];upper=[p for p in v if p.z>mx[2]-(mx[2]-mn[2])*.13];cf=[(min(p[i] for p in upper)+max(p[i] for p in upper))*.5 for i in range(3)];print(n,'bounds',mn,mx,'cuff',cf,'verts',len(v),'uv',len(o.data.uv_layers))
