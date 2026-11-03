import bpy,bmesh,math,json,shutil
from pathlib import Path
from mathutils import Vector
from array import array
root=Path(__file__).resolve().parents[0];project=root.parents[2]
assets=project/'Assets/Game/Art/ClassAccessories';assets.mkdir(parents=True,exist_ok=True)
report=[]
def select(o):
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
def imported(path):
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(path))
 o=next(o for o in bpy.context.scene.objects if o.type=='MESH');select(o);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return o
def shade_pixel(p,n,name):
 x,y,z=p;noise=(((math.floor(x*40)*73856093)^(math.floor(y*40)*19349663)^(math.floor(z*40)*83492791))&255)/255-.5
 f=noise*.045
 if name=='StrongmanBoot':
  base=(.29+f,.145+f*.6,.065+f*.3)
  # Black leather sole, large dull iron toe cap, broad ankle strap and painted brass buckle.
  if z<-.225:base=(.12+f*.4,.085,.055)
  elif y<-.19 and z<-.025:base=(.37+f*.9,.355+f*.7,.29+f*.5)
  elif .035<z<.12:base=(.20+f,.105,.045)
  if -.075<x<.075 and -.07<y<.05 and .02<z<.15:
   if abs(x)>.045 or z<.045 or z>.125:base=(.61,.48,.26)
  # A few broad iron studs; texture only.
  for sx in [-.12,.12]:
   if (x-sx)**2+(y+.31)**2<.001 and z>-.22:base=(.50,.44,.30)
  return (*base,1)
 # Belt: leather body, warmer pouch flaps, dark seams, a central dull brass buckle.
 base=(.27+f,.14+f*.55,.065+f*.3)
 pouch=abs(x)>.17 and y<-.28
 if pouch:
  base=(.34+f,.20+f*.6,.09+f*.3)
  if z>.065:base=(.25+f,.125,.045)
  if -.01<z<.005:base=(.14,.075,.035)
  if abs(abs(x)-.245)<.025 and .06<z<.105:base=(.62,.46,.20)
 if abs(x)<.115 and y<-.35 and -.065<z<.105:
  if abs(x)>.072 or z<-.033 or z>.07:base=(.60+f,.46+f*.5,.24)
  else:base=(.12,.07,.035)
 return (*base,1)
def texture(o,name):
 select(o);bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
 m=o.data;m.calc_loop_triangles();uv=m.uv_layers.active.data;W=256;pixels=array('f',[0])*(W*W*4);painted=set()
 for tri in m.loop_triangles:
  ids=tri.loops;a,b,c=[uv[i].uv*W for i in ids];pa,pb,pc=[m.vertices[m.loops[i].vertex_index].co for i in ids]
  den=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y)
  if abs(den)<1e-8:continue
  for iy in range(max(0,int(min(a.y,b.y,c.y))),min(W,int(max(a.y,b.y,c.y))+1)):
   for ix in range(max(0,int(min(a.x,b.x,c.x))),min(W,int(max(a.x,b.x,c.x))+1)):
    px=ix+.5;py=iy+.5;u=((b.y-c.y)*(px-c.x)+(c.x-b.x)*(py-c.y))/den;v=((c.y-a.y)*(px-c.x)+(a.x-c.x)*(py-c.y))/den;w=1-u-v
    if min(u,v,w)<-.001:continue
    pixels[(iy*W+ix)*4:(iy*W+ix)*4+4]=array('f',shade_pixel(pa*u+pb*v+pc*w,tri.normal,name));painted.add((ix,iy))
 for _ in range(4):
  adds={}
  for x,y in painted:
   for dx,dy in [(1,0),(-1,0),(0,1),(0,-1)]:
    xx=x+dx;yy=y+dy
    if 0<=xx<W and 0<=yy<W and (xx,yy) not in painted:adds[(xx,yy)]=pixels[(y*W+x)*4:(y*W+x)*4+4]
  for (x,y),rgba in adds.items():pixels[(y*W+x)*4:(y*W+x)*4+4]=rgba
  painted.update(adds)
 for i in range(W*W):
  if pixels[i*4+3]==0:pixels[i*4:i*4+4]=array('f',(.20,.10,.045,1))
 image=bpy.data.images.new(name+'_Albedo_256',width=W,height=W,alpha=False);image.pixels.foreach_set(pixels);image.filepath_raw=str(assets/(name+'_Albedo_256.png'));image.file_format='PNG';image.save()
 mat=bpy.data.materials.new(name+'_Pixel');mat.use_nodes=True;bsdf=mat.node_tree.nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=.95;bsdf.inputs['Metallic'].default_value=0
 tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color']);m.materials.clear();m.materials.append(mat)
 for p in m.polygons:p.use_smooth=False
 return image
def save(o,name):
 select(o);o.name=name;o.data.calc_loop_triangles()
 bpy.ops.export_scene.fbx(filepath=str(assets/(name+'.fbx')),use_selection=True,add_leaf_bones=False,path_mode='STRIP',axis_forward='-Z',axis_up='Y')
 report.append({'name':name,'triangles':len(o.data.loop_triangles),'vertices':len(o.data.vertices),'dimensions':list(o.dimensions),'uv_layers':len(o.data.uv_layers)})
def render(o,name):
 s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=16;s.world=bpy.data.worlds.new('World');s.world.color=(.25,.25,.25);s.view_settings.view_transform='Standard';s.render.resolution_x=640;s.render.resolution_y=640;s.render.resolution_percentage=100
 pts=[o.matrix_world@Vector(v) for v in o.bound_box];lo=Vector(tuple(min(v[i] for v in pts) for i in range(3)));hi=Vector(tuple(max(v[i] for v in pts) for i in range(3)));center=(lo+hi)/2;size=max(hi-lo)
 for d,p in [((-2,-3,4),350),((3,2,3),180)]:
  bpy.ops.object.light_add(type='AREA',location=center+Vector(d)*size);light=bpy.context.object;light.data.energy=p*size*size;light.data.size=size*3;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();cam=bpy.context.object;s.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=size*1.5;cam.location=center+Vector((2,-4,3))*size;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(root/(name+'-textured.png'));bpy.ops.render.render(write_still=True)
# Keep existing approved hat texture and geometry.
hat=imported(root.parent/'textured-mage-hat/MageHat_Textured.fbx');save(hat,'MageHat');shutil.copy2(root.parent/'textured-mage-hat/MageHat_Albedo_256.png',assets/'MageHat_Albedo_256.png')
# Normalize toe direction to Blender-Y (Unity+Z), retaining the existing boot geometry.
boot=imported(root.parent/'meshy-test/S05.fbx');boot.rotation_euler.z=math.pi/2;select(boot);bpy.ops.object.transform_apply(location=False,rotation=True,scale=False);texture(boot,'StrongmanBoot');save(boot,'StrongmanBoot')
left=boot.copy();left.data=boot.data.copy();bpy.context.collection.objects.link(left)
for v in left.data.vertices:v.co.x=-v.co.x
bm=bmesh.new();bm.from_mesh(left.data);bmesh.ops.reverse_faces(bm,faces=list(bm.faces));bm.to_mesh(left.data);bm.free();save(left,'StrongmanBootLeft');left.hide_render=True;render(boot,'StrongmanBoot')
# Cut out the generated filled belt centre, retaining original outside shape and pouches.
belt=imported(root.parent/'meshy-test/R04.fbx');select(belt)
bpy.ops.mesh.primitive_cylinder_add(vertices=10,radius=1,depth=2,location=(0,.06,0));cutter=bpy.context.object;cutter.scale=(.295,.315,1);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
select(belt);mod=belt.modifiers.new('Wearable waist opening','BOOLEAN');mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter;bpy.ops.object.modifier_apply(modifier=mod.name);bpy.data.objects.remove(cutter,do_unlink=True)
bm=bmesh.new();bm.from_mesh(belt.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(belt.data);bm.free()
# The waist axis must actually pass through the hole.
hit=belt.ray_cast(Vector((0,.06,1)),Vector((0,0,-1)))[0]
if hit:raise RuntimeError('Belt centre remains closed; do not ship fitting asset')
texture(belt,'RogueBelt');save(belt,'RogueBelt');render(belt,'RogueBelt')
(root/'art-validation.json').write_text(json.dumps({'assets':report,'belt_centre_open':not hit,'belt_inner_radii':[.295,.315],'additional_meshy_credits':0,'shoe_front':'Blender -Y / Unity +Z'},indent=2)+'\n')
