import bpy,json
from pathlib import Path
root=Path(__file__).resolve().parent.parent
for id in ['M02','M03','M05','M06']:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(root/id/'source.fbx'))
 for o in [o for o in bpy.context.scene.objects if o.type=='MESH']:
  verts=[list(o.matrix_world@v.co) for v in o.data.vertices]
  edges={i:set() for i in range(len(verts))}
  for e in o.data.edges:a,b=e.vertices;edges[a].add(b);edges[b].add(a)
  comps=[];unseen=set(edges)
  while unseen:
   todo=[unseen.pop()];group=[]
   while todo:
    v=todo.pop();group.append(v)
    for u in edges[v]&unseen:unseen.remove(u);todo.append(u)
   comps.append(group)
  print(id,'bounds',[[min(v[k] for v in verts),max(v[k] for v in verts)] for k in range(3)])
  print('components',[(len(c),[round(sum(verts[v][k] for v in c)/len(c),3) for k in range(3)]) for c in comps])
