import bpy,json
from mathutils import Vector
name='after' if 'leg-fixed' in bpy.data.filepath else 'before'
o=bpy.data.objects['char1'];a=o.find_armature();a.data.pose_position='POSE';pairs=[(1497,1498),(1146,1141),(1113,1101),(1114,1105),(1508,1507)];rest=[o.matrix_world@v.co for v in o.data.vertices];out={str(pair):{'max_ratio':0,'frame':None} for pair in pairs}
for f in range(1,32):
 bpy.context.scene.frame_set(f);d=bpy.context.evaluated_depsgraph_get();e=o.evaluated_get(d);m=e.to_mesh();v=[e.matrix_world@x.co for x in m.vertices];e.to_mesh_clear()
 for p in pairs:
  ratio=(v[p[0]]-v[p[1]]).length/(rest[p[0]]-rest[p[1]]).length
  if ratio>out[str(p)]['max_ratio']:out[str(p)]={'max_ratio':ratio,'frame':f}
open('/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/repair/edges-'+name+'.json','w').write(json.dumps(out,indent=2))
