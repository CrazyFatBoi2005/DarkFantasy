import bpy,bmesh,json
from pathlib import Path
root=Path(__file__).resolve().parents[1]
for ident in ['R04','K01','K03','M05']:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(next((root/ident/'textured').glob('*.fbx'))))
 data=[]
 for o in [o for o in bpy.context.scene.objects if o.type=='MESH']:
  m=o.data
  data.append(dict(name=o.name,verts=[list(o.matrix_world@v.co) for v in m.vertices],faces=[dict(id=p.index,v=list(p.vertices),normal=list(o.matrix_world.to_3x3()@p.normal),area=p.area) for p in m.polygons]))
 (root/'repairs'/f'{ident}-mesh.json').write_text(json.dumps(data))
