import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parent.parent
checks=[]
def load(p):
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(p));meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];tri=[]
 for o in meshes:
  o.data.calc_loop_triangles()
  for t in o.data.loop_triangles:
   tri.append(sorted(tuple(round(x,5) for x in (o.matrix_world@o.data.vertices[v].co)) for v in t.vertices))
 return meshes,sorted(tri)
for id in ['K01','K02','K03','K04','K05','K06']:
 _,source=load(root/id/'source.fbx')
 for variant in (['L','R'] if id=='K06' else ['main']):
  objects,geo=load(root/id/'textured'/f'{id}_{variant}_Textured.fbx')
  images=[n.image for o in objects for m in o.data.materials for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
  result={'id':id,'variant':variant,'triangle_positions_match_5dp':source==geo,'images_256':all(tuple(im.size)==(256,256) for im in images),'all_faces_material_0':all(p.material_index==0 for o in objects for p in o.data.polygons),'uv_in_bounds':all(0<=u.uv.x<=1 and 0<=u.uv.y<=1 for o in objects for u in o.data.uv_layers.active.data)}
  assert all(v for k,v in result.items() if isinstance(v,bool)),result
  checks.append(result)
(root/'texture-kostoprav'/'export_checks.json').write_text(json.dumps(checks,indent=2));print(checks)
