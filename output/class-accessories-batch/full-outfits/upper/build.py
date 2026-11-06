import bpy,json,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from pathlib import Path
root=Path('/Users/1nternetdirector/Unity/DarkFantasy');base=root/'output/class-accessories-batch/meshy';out=root/'output/class-accessories-batch/full-outfits/upper'
bd=json.load(open(out.parent/'body.json'));bv=[Vector(v) for v in bd['vertices']];bt=[bd['triangles'][i:i+3] for i in range(0,len(bd['triangles']),3)]
bvh=BVHTree.FromPolygons(bv,bt,all_triangles=True)
spec={
'S01':('review-v3/S01_Textured.fbx','review-v3/S01_Diffuse256.png','shoulders','mixamorig:LeftArm'),
'S02':('repaired-v1/S02_Repaired.fbx','repaired-v1/S02_Diffuse256.png','torso','mixamorig:Spine2'),
'M02':('textured/M02_Main.fbx','textured/M02_Main_Albedo_256.png','shoulders','mixamorig:Spine2'),
'R01':('textured/R01_Textured.fbx','textured/R01_Diffuse256.png','head','mixamorig:Head'),
'R02':('regenerated-v2/textured/R02_Textured.fbx','regenerated-v2/textured/R02_Diffuse256.png','shoulders','mixamorig:Spine2'),
'K01':('regenerated-v2/textured/K01_Textured.fbx','regenerated-v2/textured/K01_Diffuse256.png','neck','mixamorig:Head'),
'K02':('review-v3/K02_Textured.fbx','review-v3/K02_Diffuse256.png','neck','mixamorig:Spine2'),
'K03':('review-v3/K03_Textured.fbx','review-v3/K03_Diffuse256.png','shoulders','mixamorig:Spine2')}
def toU(p):return np.array([p[0],p[2],-p[1]])
def toB(p):return (p[0],-p[2],p[1])
def bodyradius(y,dx,dz):
 origin=Vector((-.003,y,-.07));direction=Vector((dx,0,dz)).normalized();h=bvh.ray_cast(origin,direction,2)
 return h[3] if h[0] is not None else 0
all_mesh=[];manifest=[]
for id,(fbx,texture,slot,bone) in spec.items():
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(base/id/fbx));objs=[o for o in bpy.context.scene.objects if o.type=='MESH']
 source=np.array([toU(o.matrix_world@v.co) for o in objs for v in o.data.vertices]);lo=source.min(0);hi=source.max(0);center=(lo+hi)/2;size=hi-lo
 if id=="S02":
  eigen,axes=np.linalg.eigh(np.cov((source-center).T));strapAxes=axes[:,[2,1,0]];sp=(source-center)@strapAxes;strapScale=np.max(np.abs(sp),axis=0)
 def fitted(p):
  p=toU(p);q=(p-center)/size
  if id=='S01':return q*np.array([.30,.15,.26])+np.array([-.20,.864,-.075])
  if id in ['K01','K02']:
   return q*np.array([.205 if id=='K01' else .245,.045 if id=='K01' else .050,.185 if id=='K01' else .21])+np.array([-.003,.956 if id=='K01' else .908,-.05])
  if id=='R01':
   u=q*np.array([.78,.58,.77])+np.array([-.003,1.442,-.045])
   # Raise the front rim above eyes while keeping the silly hood around the ears.
   front=max(0,min(1,(q[2]+.08)/.58));u[1]=max(u[1],1.22+.31*front)
   cen=Vector((-.003,1.36,-.05));d=Vector(u)-cen;hit=bvh.ray_cast(cen,d.normalized(),2)
   if hit[0] is not None and d.length<hit[3]+.055:u=np.array(cen+d.normalized()*(hit[3]+.055))
   return u
  if id=='S02':
   sp=(p-center)@strapAxes;sp=sp/strapScale;u=np.array([-.003+.16*sp[0],.72-.17*sp[0]+.016*sp[2],-.07+.15*sp[1]]);dx=u[0]+.003;dz=u[2]+.07;r=math.hypot(dx,dz)
   if r>.001:
    target=bodyradius(u[1],dx,dz)+.010+r*.04;u[0]=-.003+dx/r*target;u[2]=-.07+dz/r*target
   return u
  # shoulder wraps: retain asymmetry, open collars and hem silhouette.
  scale={'M02':[.58,.235,.39],'R02':[.57,.24,.38],'K03':[.58,.27,.40]}[id]
  u=q*np.array(scale)+np.array([-.003,.837 if id!='K03' else .825,-.07]);dx=u[0]+.003;dz=u[2]+.07;r=math.hypot(dx,dz)
  if r>.001:
   minimum=bodyradius(u[1],dx,dz)+.035
   if r<minimum:u[0]=-.003+dx/r*minimum;u[2]=-.07+dz/r*minimum
  return u
 vertices=[];triangles=[];uv=[]
 for o in objs:
  o.data.calc_loop_triangles();layer=o.data.uv_layers.active
  for tri in o.data.loop_triangles:
   for vi,li in zip(tri.vertices,tri.loops):
    triangles.append(len(vertices));vertices.append(fitted(o.matrix_world@o.data.vertices[vi].co).tolist());uv.append(list(layer.data[li].uv) if layer else [0,0])
 # Unity front face follows source mesh winding after handedness conversion? toU determinant +1, preserve.
 result={'id':id,'slot':slot,'texture':str(base/id/texture),'bone':bone,'vertices':vertices,'triangles':triangles,'uv':uv,'source':str(base/id/fbx)}
 (out/(id+'.json')).write_text(json.dumps(result,separators=(',',':')));manifest.append({'id':id,'file':str(out/(id+'.json')),'triangles':len(triangles)//3,'bone':bone})
 all_mesh.append(result)
# Final Blender review scene with actual original UV textures and grey base.
bpy.ops.wm.read_factory_settings(use_empty=True)
mesh=bpy.data.meshes.new('Zombie body');mesh.from_pydata([toB(v) for v in bd['vertices']],[],bt);body=bpy.data.objects.new('Base zombie',mesh);bpy.context.collection.objects.link(body)
mat=bpy.data.materials.new('Neutral base');mat.diffuse_color=(.38,.43,.24,1);mat.use_nodes=True;next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=(.38,.43,.24,1);mesh.materials.append(mat)
accessories={}
for data in all_mesh:
 m=bpy.data.meshes.new(data['id']);m.from_pydata([toB(v) for v in data['vertices']],[],[data['triangles'][i:i+3] for i in range(0,len(data['triangles']),3)]);layer=m.uv_layers.new(name='UVMap')
 for poly in m.polygons:
  for li in poly.loop_indices:layer.data[li].uv=data['uv'][m.loops[li].vertex_index]
 o=bpy.data.objects.new(data['id'],m);bpy.context.collection.objects.link(o);accessories[data['id']]=o
 mat=bpy.data.materials.new(data['id']);mat.use_nodes=True;bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Roughness'].default_value=1;tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(data['texture']);tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color']);m.materials.append(mat)
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=16;scene.render.resolution_x=800;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Studio');scene.world.use_nodes=True;bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.15,.17,.2,1);bg.inputs[1].default_value=.8
for name,loc,power in [('Key',(-2,-3,4),250),('Fill',(3,-1,3),130)]:
 d=bpy.data.lights.new(name,'AREA');d.energy=power;d.size=3;o=bpy.data.objects.new(name,d);scene.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
d=bpy.data.cameras.new('Review');cam=bpy.data.objects.new('Review',d);scene.collection.objects.link(cam);scene.camera=cam;d.type='ORTHO';d.ortho_scale=1.75
for cls,ids in {'S':['S01','S02'],'M':['M02'],'R':['R01','R02'],'K':['K01','K02','K03']}.items():
 for id,o in accessories.items():o.hide_render=id not in ids
 for view,loc in [('front',(0,-4,1.5)),('side',(3,-3,1.6))]:
  cam.location=loc;cam.rotation_euler=(Vector((0,0,1.0))-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(out/(cls+'-'+view+'.png'));bpy.ops.render.render(write_still=True)
(out/'manifest.json').write_text(json.dumps(manifest,indent=2));bpy.ops.wm.save_as_mainfile(filepath=str(out/'UpperFitting.blend'))
print('DONE',manifest)
