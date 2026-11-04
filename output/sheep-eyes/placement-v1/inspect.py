import bpy,json
from mathutils import Vector
bpy.context.scene.frame_set(1)
for o in bpy.data.objects:
 if o.type in ['MESH','ARMATURE']:
  print('OBJ',o.name,'matrix',list(map(list,o.matrix_world)))
  if o.type=='MESH':
   print('bounds',list(map(list,o.bound_box)))
   print('materials',[(m.name,[(n.name,n.image.filepath,n.image.size[:]) for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]) for m in o.data.materials])
  else:print('head',list(o.data.bones['head'].head_local),list(o.data.bones['head'].tail_local))
im=next(n.image for n in bpy.data.materials['Material_1'].node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
im.save_render('/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-eyes/placement-v1/body-atlas-inspection.png')
o=bpy.data.objects['char1'];uv=o.data.uv_layers.active.data
pix=list(im.pixels);w,h=im.size
for p in o.data.polygons:
 c=p.center
 if c.y<.35 or c.z<.25:continue
 u=sum(uv[i].uv.x for i in p.loop_indices)/len(p.loop_indices);v=sum(uv[i].uv.y for i in p.loop_indices)/len(p.loop_indices)
 x=min(w-1,max(0,int(u*w)));y=min(h-1,max(0,int(v*h)));r,g,b,a=pix[(y*w+x)*4:(y*w+x)*4+4]
 if r>.28 and g>.23 and b<g*.75:print('gold',p.index,list(c),(r,g,b),(u,v))
