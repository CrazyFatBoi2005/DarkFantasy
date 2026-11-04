import bpy,json
from pathlib import Path
root=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/class-accessories-batch/meshy')
for id in ['S01']:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(root/id/'source.fbx'))
 o=next(o for o in bpy.context.scene.objects if o.type=='MESH');bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 m=o.data; remaining=set(range(len(m.vertices)));adj={i:set() for i in remaining}
 for e in m.edges:
  a,b=e.vertices;adj[a].add(b);adj[b].add(a)
 print(id)
 while remaining:
  group={remaining.pop()};todo=list(group)
  while todo:
   n=todo.pop()
   for v in adj[n]&remaining:remaining.remove(v);group.add(v);todo.append(v)
  print(len(group),[(round(min(m.vertices[v].co[i] for v in group),3),round(max(m.vertices[v].co[i] for v in group),3)) for i in range(3)])
