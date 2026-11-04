import bpy,json,math
from mathutils import Vector
out='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/repair'
o=bpy.data.objects['char1'];a=o.find_armature();valid={b.name for b in a.data.bones if b.use_deform}
rest=[o.matrix_world@v.co for v in o.data.vertices];edges=[tuple(e.vertices) for e in o.data.edges];lengths=[(rest[x]-rest[y]).length for x,y in edges];worst=[]
for f in range(1,32):
 a.data.pose_position='POSE';bpy.context.scene.frame_set(f);d=bpy.context.evaluated_depsgraph_get();ev=o.evaluated_get(d);m=ev.to_mesh();p=[ev.matrix_world@v.co for v in m.vertices];ev.to_mesh_clear()
 for i,(x,y) in enumerate(edges):
  l=(p[x]-p[y]).length
  if lengths[i]>1e-8:worst.append((l/lengths[i],f,x,y,l,lengths[i]))
worst.sort(reverse=True);vset={i for e in worst[:30] for i in e[2:4]};bad=[]
for v in o.data.vertices:
 ws={o.vertex_groups[g.group].name:g.weight for g in v.groups};total=sum(w for n,w in ws.items() if n in valid)
 if total<1e-6:vset.add(v.index);bad.append(v.index)
summary={'bad_vertices':bad,'worst_edges':worst[:30],'vertices':{i:{'rest_world':list(rest[i]),'weights':{o.vertex_groups[g.group].name:g.weight for g in o.data.vertices[i].groups},'neighbours':sorted({y if x==i else x for x,y in edges if i in (x,y)})} for i in vset}}
open(out+'/weight-diagnosis.json','w').write(json.dumps(summary,indent=2));print(json.dumps(summary))
