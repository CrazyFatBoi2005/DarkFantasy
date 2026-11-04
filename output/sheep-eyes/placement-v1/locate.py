import bpy,json
from mathutils import Vector
s=bpy.context.scene;cam=s.camera;dg=bpy.context.evaluated_depsgraph_get()
for name,x,y in [('screenleft',419,415),('screenright',659,415)]:
 q=cam.matrix_world.to_quaternion();origin=cam.location+q@Vector(((x/900-.5)*cam.data.ortho_scale,(.5-y/900)*cam.data.ortho_scale,0));direction=q@Vector((0,0,-1));hit,loc,n,idx,obj,m=s.ray_cast(dg,origin,direction)
 print(name,'WORLD',list(loc),list(n),'LOCAL',list(obj.matrix_world.inverted()@loc),'poly',idx)
