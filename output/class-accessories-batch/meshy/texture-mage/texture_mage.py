import bpy,math,json
from pathlib import Path
from mathutils import Vector
import numpy as np
ROOT=Path(__file__).resolve().parent.parent
N=256

def connected(mesh):
 adj={i:set() for i in range(len(mesh.vertices))}
 for e in mesh.edges:a,b=e.vertices;adj[a].add(b);adj[b].add(a)
 unseen=set(adj);out={}
 while unseen:
  todo=[unseen.pop()];c=[]
  while todo:
   v=todo.pop();c.append(v)
   for u in adj[v]&unseen: unseen.remove(u);todo.append(u)
  for v in c:out[v]=len(c)
 return out

def color(id,p,part,variant):
 x,y,z=p;u=int(math.floor(x*72));v=int(math.floor(z*72));w=int(math.floor(y*72))
 # Restrained woven tonal blocks, no stochastic speckles.
 weave=((u//3+v//5+w//3)%4-1.5)*1.6
 cloth=np.array([83.,76.,113.]);plum=np.array([113.,61.,88.]);gold=np.array([136.,111.,65.])
 if id=='M03':
  theta=math.atan2(y,x);stripe=int(theta*52+z*180)%9
  c=np.array([130.,111.,71.])+(7 if stripe<3 else -4 if stripe>6 else 0)
  if part<30:c+=3
  return c+weave
 if id=='M02':
  if part<20:return gold+(int(x*90+z*120)%4-1.5)*3
  c=cloth+weave
  # Collar and hem are textured edges, not separate geometry.
  if z>.185 or math.sqrt((x/.48)**2+(y/.28)**2)>.92: c=plum+weave
  # A handful of large distressed geometric cloth markings.
  for cx,cz in [(-.24,-.02),(.25,-.12),(-.1,.1)]:
   if abs(abs(x-cx)+abs(z-cz)-.025)<.008 and y<-.10:c=np.array([118.,109.,130.])
  return c
 if id=='M05':
  if part==9:return gold+(u//2+v//2)%3*3
  c=np.array([69.,67.,99.])+weave
  if part==21 or z>.25:c=plum+weave
  if z<-.245:c=np.array([39.,33.,39.])+weave
  if -.235<z<-.215:c=np.array([109.,77.,75.])+weave
  return c
 # M06 cuff and independent left/right repairs are painted on unchanged mesh.
 c=cloth+weave
 if z<-.31:c=plum+weave
 if -.32<z<-.295:c=np.array([132.,105.,126.])+weave
 cx=-.015 if variant=='Left' else .055;cz=-.045
 d=abs(x-cx)+abs(z-cz)
 if y<0 and abs(d-.085)<.018:c=np.array([163.,144.,156.])
 if y<0 and d<.04:c=plum+5
 if variant=='Left':
  patch=(x<-.11 and x>-.24 and z<-.12 and z>-.22)
 else:patch=(x>.08 and x<.2 and z<-.17 and z>-.27)
 if patch and y<0:
  c=np.array([75.,64.,96.])+weave
  if (u%6==0 or v%6==0) and (u+v)%3==0:c=np.array([139.,122.,145.])
 return c

def atlas(id,objects,variant,out):
 pixels=np.zeros((N,N,4),dtype=np.float32);pixels[:,:,:3]=.18;pixels[:,:,3]=1;mask=np.zeros((N,N),bool)
 for o in objects:
  mesh=o.data;parts=connected(mesh);uv=mesh.uv_layers.active.data;mesh.calc_loop_triangles()
  for tri in mesh.loop_triangles:
   pts=[o.matrix_world@mesh.vertices[i].co for i in tri.vertices]
   tex=np.array([uv[i].uv[:] for i in tri.loops])*N
   lo=np.maximum(np.floor(tex.min(axis=0)).astype(int)-1,0);hi=np.minimum(np.ceil(tex.max(axis=0)).astype(int)+1,N-1)
   a,b,c=tex;den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
   if abs(den)<1e-8:continue
   for yy in range(lo[1],hi[1]+1):
    for xx in range(lo[0],hi[0]+1):
     q=np.array([xx+.5,yy+.5]);wa=((b[1]-c[1])*(q[0]-c[0])+(c[0]-b[0])*(q[1]-c[1]))/den;wb=((c[1]-a[1])*(q[0]-c[0])+(a[0]-c[0])*(q[1]-c[1]))/den;wc=1-wa-wb
     if min(wa,wb,wc)<-.01:continue
     p=pts[0]*wa+pts[1]*wb+pts[2]*wc
     pixels[yy,xx,:3]=np.clip(color(id,p,parts[tri.vertices[0]],variant)/255,0,1);mask[yy,xx]=True
 for _ in range(4):
  old=mask.copy()
  for dy,dx in [(0,1),(0,-1),(1,0),(-1,0)]:
   near=np.roll(old,(dy,dx),(0,1));new=near&~mask
   pixels[new]=np.roll(pixels,(dy,dx),(0,1))[new];mask|=new
 image=bpy.data.images.new(id+'_'+variant+'_Albedo_256',N,N,alpha=False);image.pixels.foreach_set(pixels.ravel());image.filepath_raw=str(out/(id+'_'+variant+'_Albedo_256.png'));image.file_format='PNG';image.save();return image

def material(image):
 m=bpy.data.materials.new(image.name);m.use_nodes=True
 tree=m.node_tree;bsdf=tree.nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=.9
 tex=tree.nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest';tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color']);tree.nodes.active=tex;return m

def render(objects,out,variant):
 points=[o.matrix_world@v.co for o in objects for v in o.data.vertices];lo=Vector([min(v[k] for v in points) for k in range(3)]);hi=Vector([max(v[k] for v in points) for k in range(3)]);center=(lo+hi)/2;size=max(hi-lo)
 scene=bpy.context.scene;scene.render.engine='BLENDER_WORKBENCH';scene.render.resolution_x=768;scene.render.resolution_y=768;scene.render.resolution_percentage=100
 scene.display.shading.light='STUDIO';scene.display.shading.color_type='TEXTURE';scene.display.shading.show_shadows=True;scene.display.shading.show_specular_highlight=False;scene.display.shading.show_cavity=True;scene.display.shading.cavity_type='BOTH';scene.display.shading.background_type='WORLD';scene.world=bpy.data.worlds.new('World');scene.world.color=(.12,.12,.12)
 camdata=bpy.data.cameras.new('Camera');cam=bpy.data.objects.new('Camera',camdata);scene.collection.objects.link(cam);scene.camera=cam;camdata.type='ORTHO';camdata.ortho_scale=size*1.4;camdata.clip_start=.001
 for label,vec in [('front',(2,-4,2)),('back',(-2,4,2)),('side',(4,0,1))]:
  cam.location=center+Vector(vec)*size;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(out/(variant+'-'+label+'.png'));bpy.ops.render.render(write_still=True)
 bpy.data.objects.remove(cam,do_unlink=True)

records=[]
for id in ['M02','M03','M05','M06']:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(ROOT/id/'source.fbx'));objects=[o for o in bpy.context.scene.objects if o.type=='MESH'];out=ROOT/id/'textured';out.mkdir(exist_ok=True)
 original=[[(tuple(v.co)) for v in o.data.vertices] for o in objects]
 original_tris=sum(len(o.data.polygons) for o in objects)
 for o in objects:
  bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(70),island_margin=.025);bpy.ops.object.mode_set(mode='OBJECT')
 variants=['Left','Right'] if id=='M06' else ['Main']
 for variant in variants:
  image=atlas(id,objects,variant,out);mat=material(image)
  for o in objects:o.data.materials.clear();o.data.materials.append(mat)
  render(objects,out,variant)
  bpy.ops.object.select_all(action='DESELECT')
  for o in objects:o.select_set(True)
  fbx=out/(id+'_'+variant+'.fbx');bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},path_mode='COPY',embed_textures=True,add_leaf_bones=False)
  bpy.ops.wm.save_as_mainfile(filepath=str(out/(id+'_'+variant+'.blend')))
  before=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(fbx));imported=[o for o in bpy.data.objects if o not in before and o.type=='MESH']
  tris=0
  for o in imported:o.data.calc_loop_triangles();tris+=len(o.data.loop_triangles)
  report={'id':id,'variant':variant,'triangles':tris,'original_triangles':original_tris,'UV_present':all(len(o.data.uv_layers)>0 for o in imported),'material_present':all(len(o.data.materials)>0 for o in imported),'texture_size':[N,N],'source_geometry_unchanged':all([tuple(v.co) for v in o.data.vertices]==orig for o,orig in zip(objects,original)), 'reimport_texture_present':all(any(n.type=='TEX_IMAGE' and n.image for m in o.data.materials if m and m.use_nodes for n in m.node_tree.nodes) for o in imported)}
  assert report['triangles']==original_tris and report['UV_present'] and report['source_geometry_unchanged'] and report['reimport_texture_present'],report
  for o in list(bpy.data.objects):
   if o not in before:bpy.data.objects.remove(o,do_unlink=True)
  records.append(report);(out/(variant+'-validation.json')).write_text(json.dumps(report,indent=2));print('DONE',report,flush=True)
(ROOT/'texture-mage'/'validation.json').write_text(json.dumps(records,indent=2))
