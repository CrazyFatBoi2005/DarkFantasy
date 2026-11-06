import bpy,json
from mathutils import Vector
s={'arms':[],'meshes':[]}
for o in bpy.data.objects:
 if o.type=='ARMATURE':
  s['arms'].append({'name':o.name,'scale':list(o.scale),'bones':[{'name':b.name,'parent':b.parent.name if b.parent else None,'head':list(b.head_local),'tail':list(b.tail_local),'length':b.length} for b in o.data.bones]})
 if o.type=='MESH':s['meshes'].append({'name':o.name,'vertices':len(o.data.vertices),'poly':len(o.data.polygons)})
print(json.dumps(s,indent=2))
