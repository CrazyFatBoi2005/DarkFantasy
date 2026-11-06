import bpy
from mathutils import Vector
m=bpy.data.objects['char1'].data
for c in [Vector((-.014138043,.845039904,.46833849)),Vector((.13056469,.84515816,.400060893))]:
 ns=Vector();cnt=0
 for p in m.polygons:
  if (p.center-c).length<.045:
   ns+=p.normal*p.area;cnt+=1;print('poly',p.index,'c',list(p.center),'n',list(p.normal))
 print('average',cnt,list(ns.normalized()))
