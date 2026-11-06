import bpy,json,math,os
from mathutils import Vector
arm=bpy.data.objects['Armature'];mesh=bpy.data.objects['char1'];action=arm.animation_data.action;scene=bpy.context.scene
kind='walk' if 'walk' in bpy.data.filepath.lower() else 'run'
rest=[mesh.matrix_world@v.co for v in mesh.data.vertices];edges=[tuple(e.vertices) for e in mesh.data.edges];lens=[(rest[x]-rest[y]).length for x,y in edges]
frames=[];poses={};worst=(0,None,None);nonfinite=False
for f in range(1,32):
 scene.frame_set(f);d=bpy.context.evaluated_depsgraph_get();ev=mesh.evaluated_get(d);m=ev.to_mesh();p=[ev.matrix_world@v.co for v in m.vertices];ev.to_mesh_clear()
 if f in (1,31):poses[f]=p
 ratio=0
 for i,(x,y) in enumerate(edges):
  if lens[i]>1e-8:
   v=(p[x]-p[y]).length/lens[i];ratio=max(v,ratio)
   if v>worst[0]:worst=(v,f,[x,y])
 finite=all(math.isfinite(c) for v in p for c in v);nonfinite|=not finite
 frames.append({'frame':f,'max_edge_ratio':ratio,'finite':finite,'bounds_size':[max(v[i] for v in p)-min(v[i] for v in p) for i in range(3)]})
valid={b.name for b in arm.data.bones if b.use_deform};sums=[sum(g.weight for g in v.groups if mesh.vertex_groups[g.group].name in valid) for v in mesh.data.vertices]
report={'action':action.name,'bones':len(arm.data.bones),'vertices':len(mesh.data.vertices),'triangles':sum(len(p.vertices)-2 for p in mesh.data.polygons),'unweighted':sum(s<1e-6 for s in sums),'not_normalized':sum(abs(s-1)>.001 for s in sums),'max_loop_vertex_delta_world':max((a-b).length for a,b in zip(poses[1],poses[31])),'worst_edge':worst,'nonfinite':nonfinite,'samples':frames}
open('/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/gait-v3/'+kind+'-validation.json','w').write(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='samples'}))
