import bpy,bmesh,json
from pathlib import Path
root=Path(__file__).resolve().parents[1]
for ident in ['S02','M03','R04','K04','K01','R06']:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.fbx(filepath=str(next((root/ident/'textured').glob('*.fbx'))))
 for o in [o for o in bpy.context.scene.objects if o.type=='MESH']:
  bm=bmesh.new();bm.from_mesh(o.data);bm.verts.ensure_lookup_table();bm.edges.ensure_lookup_table()
  boundary=[e for e in bm.edges if e.is_boundary];remaining=set(boundary);loops=[]
  while remaining:
   stack=[remaining.pop()];group=[]
   while stack:
    e=stack.pop();group.append(e)
    for v in e.verts:
     for n in v.link_edges:
      if n in remaining:remaining.remove(n);stack.append(n)
   vs=set(v for e in group for v in e.verts)
   loops.append({'edges':len(group),'verts':[(v.index,list(v.co)) for v in vs]})
  print('AUDIT',ident,o.name,'faces',len(bm.faces),'boundary',len(boundary),'nonmanifold',sum(not e.is_manifold for e in bm.edges),'LOOPS',json.dumps(loops))
