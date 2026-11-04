import bpy
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath='/Users/1nternetdirector/Unity/DarkFantasy/output/class-accessories-batch/meshy/M05/regenerated-v2/source.fbx')
o=next(o for o in bpy.context.scene.objects if o.type=='MESH');adj={v.index:set() for v in o.data.vertices}
for e in o.data.edges:a,b=e.vertices;adj[a].add(b);adj[b].add(a)
seen=set()
for v in adj:
 if v in seen:continue
 stack=[v];comp=[];seen.add(v)
 while stack:
  q=stack.pop();comp.append(q)
  for n in adj[q]:
   if n not in seen:seen.add(n);stack.append(n)
 pts=[o.matrix_world@o.data.vertices[i].co for i in comp];print('component',len(comp),'bounds',[(min(p[i] for p in pts),max(p[i] for p in pts)) for i in range(3)])
