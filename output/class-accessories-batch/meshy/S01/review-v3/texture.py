import bpy, math,json,hashlib
from pathlib import Path
from mathutils import Vector
from array import array
root=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/class-accessories-batch/meshy')

def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4

def groups(m):
 remain=set(range(len(m.vertices)));adj={i:set() for i in remain};sizes={}
 for e in m.edges:
  a,b=e.vertices;adj[a].add(b);adj[b].add(a)
 while remain:
  g={remain.pop()};todo=list(g)
  while todo:
   for v in adj[todo.pop()]&remain:remain.remove(v);g.add(v);todo.append(v)
  for v in g:sizes[v]=len(g)
 return sizes

def make(id,variant=''):
 out=root/id/'review-v3';out.mkdir(exist_ok=True);name=id+('_'+variant if variant else '')
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(root/id/'source.fbx'))
 obj=next(o for o in bpy.context.scene.objects if o.type=='MESH');bpy.context.view_layer.objects.active=obj;obj.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 mesh=obj.data;mesh.calc_loop_triangles();triangles=len(mesh.loop_triangles);before=[tuple(v.co) for v in mesh.vertices];sz=groups(mesh)
 kinds={}
 for p in mesh.polygons:
  x,y,z=p.center;size=sz[p.vertices[0]];kind='cloth'
  if id=='R04':kind='metal' if size in [25,10] else 'leather'
  if id=='R06':kind='metal' if size==8 else ('leather' if size in [12,13] else 'cloth')
  kinds[p.index]=kind
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.025);bpy.ops.object.mode_set(mode='OBJECT');mesh.calc_loop_triangles();uv=mesh.uv_layers.active.data
 # Cloth trim follows actual open mesh borders; also use real cuff heights for closed generated rims.
 edgecounts={}
 for p in mesh.polygons:
  for e in p.edge_keys:edgecounts[tuple(sorted(e))]=edgecounts.get(tuple(sorted(e)),0)+1
 borders=[(mesh.vertices[a].co.copy(),mesh.vertices[b].co.copy()) for (a,b),n in edgecounts.items() if n==1]
 def dist(p,a,b):
  d=b-a;t=max(0,min(1,(p-a).dot(d)/max(d.length_squared,1e-10)));return (p-a-t*d).length
 # Rim follows the lower silhouette at each angle, rather than a flat projected stripe.
 profile_cache={}
 body_edges=[(mesh.vertices[e.vertices[0]].co.copy(),mesh.vertices[e.vertices[1]].co.copy()) for e in mesh.edges]
 def rawbottom(theta):
  key=round(theta*150)
  if key in profile_cache:return profile_cache[key]
  heights=[]
  for a,b in body_edges:
   aa=math.atan2(math.sin(math.atan2(a.x,-a.y)-theta),math.cos(math.atan2(a.x,-a.y)-theta));bb=math.atan2(math.sin(math.atan2(b.x,-b.y)-theta),math.cos(math.atan2(b.x,-b.y)-theta))
   if aa*bb<=0 and 1e-8<abs(aa-bb)<math.pi:
    t=-aa/(bb-aa);q=a+(b-a)*t
    if math.hypot(q.x,q.y)>.25:heights.append(q.z)
  result=min(heights) if heights else -.25;profile_cache[key]=result;return result
 def bottom(theta):
  return sum(rawbottom(theta+d) for d in [-.06,-.03,0,.03,.06])/5
 def color(p,tri):
  x,y,z=p;theta=math.atan2(x,-y);height=z-bottom(theta)
  inner=Vector((x,y,0)).dot(tri.normal)<-.06
  # Restrained coarse hammered variation, less than 2 percent amplitude.
  grain=.012*math.sin(math.floor(x*45)*1.7+math.floor(z*45)*2.3)*math.cos(math.floor(y*45)*.9)
  base=(.23,.235,.245)
  if inner:base=(.115,.12,.125)
  else:
   if height<.108:base=(.195,.20,.21)
   if .097<height<.110 or height<.012:base=(.32,.315,.30)
   if .085<height<.096 or .012<height<.020:base=(.17,.17,.175)
   # Sparse edge oxidation follows the rim and avoids large muddy patches.
   wear=math.sin(theta*17)+math.sin(theta*31)*.3
   if (height<.022 or .093<height<.113) and wear>.75:base=(.29,.215,.16)
   # Three small painted rivets on outer band, spaced along its arc.
   for at in [-.76,0,.76]:
    dx=math.atan2(math.sin(theta-at),math.cos(theta-at))*.41;dy=height-.055;rr=math.hypot(dx,dy)
    if rr<.025:
     if rr>.019:base=(.12,.12,.125)
     else:base=(.43,.43,.42) if dy>0 else (.30,.30,.30)
     if rr<.012 and dy>.003:base=(.53,.52,.49)
   # Two restrained thin scuffs placed on broad upper shell, no text.
   if .06<z<.09 and -.14<x<-.06 and y<-.28:base=(.34,.34,.345)
  return (*[max(.01,min(1,c+grain)) for c in base],1)
 W=256;pixels=array('f',[0])*(W*W*4);painted=set()
 for tri in mesh.loop_triangles:
  a,b,c=[uv[i].uv*W for i in tri.loops];pa,pb,pc=[mesh.vertices[mesh.loops[i].vertex_index].co for i in tri.loops];den=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y)
  if abs(den)<1e-8:continue
  for iy in range(max(0,int(min(a.y,b.y,c.y))),min(W,int(max(a.y,b.y,c.y))+1)):
   for ix in range(max(0,int(min(a.x,b.x,c.x))),min(W,int(max(a.x,b.x,c.x))+1)):
    px=ix+.5;py=iy+.5;u=((b.y-c.y)*(px-c.x)+(c.x-b.x)*(py-c.y))/den;v=((c.y-a.y)*(px-c.x)+(a.x-c.x)*(py-c.y))/den;w=1-u-v
    if min(u,v,w)<-.001:continue
    pixels[(iy*W+ix)*4:(iy*W+ix)*4+4]=array('f',color(pa*u+pb*v+pc*w,tri));painted.add((ix,iy))
 for _ in range(5):
  adds={}
  for x,y in painted:
   for dx,dy in [(1,0),(-1,0),(0,1),(0,-1)]:
    xx,yy=x+dx,y+dy
    if 0<=xx<W and 0<=yy<W and (xx,yy) not in painted:adds[(xx,yy)]=pixels[(y*W+x)*4:(y*W+x)*4+4]
  for (x,y),rgba in adds.items():pixels[(y*W+x)*4:(y*W+x)*4+4]=rgba
  painted.update(adds)
 for i in range(W*W):
  if pixels[4*i+3]==0:pixels[4*i:4*i+4]=array('f',(.02,.02,.015,1))
 img=bpy.data.images.new(name+'_Diffuse256',width=W,height=W,alpha=False);img.pixels.foreach_set(pixels);img.filepath_raw=str(out/(name+'_Diffuse256.png'));img.file_format='PNG';img.save();img.pack()
 mat=bpy.data.materials.new(name+'_Pixel');mat.use_nodes=True;bsdf=mat.node_tree.nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=.78;bsdf.inputs['Metallic'].default_value=0;tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=img;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color']);mesh.materials.clear();mesh.materials.append(mat)
 obj.name=name
 bpy.ops.export_scene.fbx(filepath=str(out/(name+'_Textured.fbx')),use_selection=True,add_leaf_bones=False,path_mode='STRIP',axis_forward='-Z',axis_up='Y')
 assert before==[tuple(v.co) for v in mesh.vertices]
 scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=24;scene.render.resolution_x=700;scene.render.resolution_y=700;scene.render.resolution_percentage=100;scene.view_settings.view_transform='Standard';scene.world=bpy.data.worlds.new('Studio');scene.world.use_nodes=True;scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.16,.17,.18,1);scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.7
 center=Vector((0,0,0))
 for loc,energy,size in [((1,-3,4),260,3),((-3,-1,1),120,3),((1,2,3),230,3)]:
  bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.data.energy=energy;o.data.size=size;o.rotation_euler=(center-o.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=1.36;scene.camera=cam
 for view,loc in [('front',(1,-3,1.7)),('back',(-1,3,1.7)),('side',(3,-.3,1.2))]:
  cam.location=loc;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(out/(name+'_'+view+'.png'));bpy.ops.render.render(write_still=True)
 bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'_Textured.blend')))
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(out/(name+'_Textured.fbx')));r=next(o for o in bpy.context.scene.objects if o.type=='MESH');r.data.calc_loop_triangles();images=[n.image for m in r.data.materials if m and m.use_nodes for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
 check={'source_triangles':triangles,'export_reimport_triangles':len(r.data.loop_triangles),'uv_layers':len(r.data.uv_layers),'materials':len(r.data.materials),'textures_resolved':all(i.has_data and tuple(i.size)==(256,256) for i in images) and bool(images),'geometry_changed':False,'status':'GEOMETRY_BLOCKED: malformed finger openings; L/R are independent texture variants on same unfitted source mesh' if id=='R07' else 'texture review pending; not fitted','source_sha256':hashlib.sha256((root/id/'source.fbx').read_bytes()).hexdigest()}
 assert check['export_reimport_triangles']==triangles and check['uv_layers']==1 and check['textures_resolved'],check
 (out/(name+'_validation.json')).write_text(json.dumps(check,indent=2))
import sys
for id in (sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['S01']):
 for variant in (['L','R'] if id=='R07' else ['']):make(id,variant)
