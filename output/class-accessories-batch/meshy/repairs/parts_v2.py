import bpy,bmesh,json
from pathlib import Path
root=Path(__file__).resolve().parents[1];data={}
for id in ['R02','R06','R07']:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(root/id/'regenerated-v2/source.fbx'));o=next(o for o in bpy.context.scene.objects if o.type=='MESH');bm=bmesh.new();bm.from_mesh(o.data);seen=set();result=[]
 for v in bm.verts:
  if v in seen:continue
  todo=[v];seen.add(v);comp=[]
  while todo:
   a=todo.pop();comp.append(a)
   for e in a.link_edges:
    n=e.other_vert(a)
    if n not in seen:seen.add(n);todo.append(n)
  pts=[o.matrix_world@v.co for v in comp];edges=set(e for v in comp for e in v.link_edges)
  result.append(dict(vertices=len(comp),indices=[v.index for v in comp],boundary=sum(e.is_boundary for e in edges),bounds=[[min(v[i] for v in pts),max(v[i] for v in pts)] for i in range(3)]))
 data[id]=result
 print(id,[(r['vertices'],r['boundary'],r['bounds']) for r in result])
(root/'repairs/v2-parts.json').write_text(json.dumps(data,indent=2))
