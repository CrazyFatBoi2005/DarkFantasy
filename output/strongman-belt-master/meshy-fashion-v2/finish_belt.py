import bpy, math, json
from pathlib import Path
from mathutils import Vector
from array import array
root=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root.parent/'meshy-fashion-v1/source.fbx'))
objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
for o in objects:
 bpy.context.view_layer.objects.active=o;o.select_set(True)
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
print('BOUNDS',[(o.name,[(min(v.co[i] for v in o.data.vertices),max(v.co[i] for v in o.data.vertices)) for i in range(3)]) for o in objects])
def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def classify(face):
 x,y,z=face.center
 # Semantic regions of the two brackets and diagonal; assign WHOLE faces.
 clasp=(y>.421 and -.045<x<.201 and (x>.15 or z>.025 or z<-.084 or x<.008 or (y>.448 and abs(z-(.72*x-.035))<.028)))
 # Include the top/back bevels, which sit behind the visible face.
 bevel=(y>.399 and -.045<x<.20 and (z>.065 or z<-.122))
 studs=(.214<x<.26 and y>.395 and (abs(z-.015)<.025 or abs(z+.085)<.025))
 return 'metal' if clasp or bevel or studs else 'leather'
def noise(p,scale):
 x,y,z=p
 return (((math.floor(x*scale)*73856093)^(math.floor(y*scale)*19349663)^(math.floor(z*scale)*83492791))&255)/255-.5
def segment_dist(p,a,b):
 d=b-a;t=max(0,min(1,(p-a).dot(d)/max(d.length_squared,1e-12)))
 return (p-a-d*t).length
def color(p,tri):
 x,y,z=p;kind=kinds[tri.polygon_index];fine=noise(p,210);grain=noise(p,48)
 if kind=='metal':
  edge=min(segment_dist(p,a,b) for a,b in metal_edges)
  bevel=abs(tri.normal.z)>.45 or abs(tri.normal.x)>.45
  base=(.64,.49,.27) if not bevel else (.74,.60,.35)
  if edge<.004:base=(.81,.69,.44)
  elif edge<.009:base=(.67,.52,.29)
  scratch=(int((x+z*.35)*380)%53==0 and fine>.08)
  f=fine*.018+grain*.023
  c=tuple(v+f+(.10 if scratch else 0) for v in base)
 else:
  theta=math.atan2(x,y);top,bottom=profile(theta)
  edge=min(abs(z-top),abs(z-bottom))
  inner=Vector((x,y,0)).dot(tri.normal)<-.10
  base=(.30,.266,.226) if not inner else (.245,.207,.163)
  coarse=noise(p,22)
  f=grain*.085+fine*.042+coarse*.055
  c=tuple(v+f for v in base)
  if edge<.005:c=(.43+f,.325+f,.215+f)
  elif .012<edge<.021:c=(.37+f,.10+f*.5,.115+f*.5)
  elif .023<edge<.027:c=(.135,.107,.08)
  elif edge<.045:
   wear=(1-edge/.045)*.12
   c=(c[0]+wear,c[1]+wear*.56,c[2]+wear*.17)
  # Thin longitudinal leather creases, with slight offset from pixel to pixel.
  crease=math.sin(theta*15+z*8)*.0015
  if abs(z-(-.04+crease))<.002 and abs(theta)>.60:c=tuple(v*.77 for v in c)
  # Sparse rubbed flecks stay near the edges, rather than noisy camouflage.
  if edge<.035 and fine>.33 and grain>.05:c=(.48,.36,.23)
 return (*[linear(max(.01,min(1,v))) for v in c],1)
for o in objects:
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(65),island_margin=.025);bpy.ops.object.mode_set(mode='OBJECT')
 mesh=o.data;mesh.calc_loop_triangles();uv=mesh.uv_layers.active.data;W=256
 kinds={face.index:classify(face) for face in mesh.polygons}
 edge_faces={}
 for face in mesh.polygons:
  for a,b in face.edge_keys:edge_faces.setdefault(tuple(sorted((a,b))),[]).append(face.index)
 metal_edges=[(mesh.vertices[a].co.copy(),mesh.vertices[b].co.copy()) for (a,b),ids in edge_faces.items() if any(kinds[i]=='metal' for i in ids) and (len(ids)==1 or any(kinds[i]=='leather' for i in ids))]
 # Actual strap silhouette from angular neighbours; ignore raised front hardware.
 body_edges=[(mesh.vertices[e.vertices[0]].co.copy(),mesh.vertices[e.vertices[1]].co.copy()) for e in mesh.edges]
 profile_cache={}
 def profile(theta):
  if abs(theta)<.58:return (.040,-.129)
  key=round(theta*512)
  if key in profile_cache:return profile_cache[key]
  heights=[]
  for a,b in body_edges:
   aa=math.atan2(math.sin(math.atan2(a.x,a.y)-theta),math.cos(math.atan2(a.x,a.y)-theta))
   bb=math.atan2(math.sin(math.atan2(b.x,b.y)-theta),math.cos(math.atan2(b.x,b.y)-theta))
   if aa*bb<=0 and abs(aa-bb)<math.pi and abs(aa-bb)>1e-8:
    t=-aa/(bb-aa);heights.append(a.z+(b.z-a.z)*t)
  result=(max(heights),min(heights)) if heights else (.04,-.129)
  profile_cache[key]=result
  return result
 pixels=array('f',[0])*(W*W*4);painted=set()
 for tri in mesh.loop_triangles:
  a,b,c=[uv[i].uv*W for i in tri.loops];pa,pb,pc=[mesh.vertices[mesh.loops[i].vertex_index].co for i in tri.loops]
  den=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y)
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
  if pixels[i*4+3]==0:pixels[i*4:i*4+4]=array('f',(.02,.018,.015,1))
 img=bpy.data.images.new('StrongmanBelt_Albedo_256',width=W,height=W,alpha=False);img.pixels.foreach_set(pixels);img.filepath_raw=str(root/'StrongmanBelt_Albedo_256.png');img.file_format='PNG';img.save();img.pack()
 mat=bpy.data.materials.new('StrongmanBelt_Pixel');mat.use_nodes=True;bsdf=mat.node_tree.nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=.85
 tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=img;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color']);mesh.materials.clear();mesh.materials.append(mat)
 for face in mesh.polygons:face.use_smooth=False
 o.name='StrongmanBelt'
 bpy.ops.export_scene.fbx(filepath=str(root/'StrongmanBelt_Textured.fbx'),use_selection=True,add_leaf_bones=False,path_mode='STRIP',axis_forward='-Z',axis_up='Y')
 triangles=len(mesh.loop_triangles)
 # Empty waist check: generated mesh must have no vertices at the waist axis.
 min_radius=min(math.hypot(v.co.x,v.co.y) for v in mesh.vertices)
 (root/'validation.json').write_text(json.dumps({'task_id':'01a1a315-0465-77f3-82ca-f120e43384de','ai_model':'meshy-t2.5','credits':5,'requested_triangles':400,'actual_triangles':triangles,'vertices':len(mesh.vertices),'texture':[256,256],'min_vertex_radius':min_radius,'geometry_edits':'none; UV unwrap only','fit_status':'not fitted to zombie yet'},indent=2))
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=32
scene.world=bpy.data.worlds.new('Studio');scene.world.use_nodes=True;scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.32,.34,.37,1);scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.7
scene.view_settings.view_transform='Standard'
scene.render.resolution_x=1000;scene.render.resolution_y=850;scene.render.resolution_percentage=100
center=Vector((0,0,0))
for p,energy,size in [((-1,2,3),450,3),((2,1,1),160,2),((1,-2,2),240,2)]:
 bpy.ops.object.light_add(type='AREA',location=p);o=bpy.context.object;o.data.energy=energy;o.data.size=size;o.rotation_euler=(center-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(1.2,2.4,1.7));camera=bpy.context.object;camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=1.55;scene.camera=camera
scene.render.filepath=str(root/'StrongmanBelt-render.png');bpy.ops.render.render(write_still=True)
camera.location=(-1.2,-2.4,1.7);camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler()
scene.render.filepath=str(root/'StrongmanBelt-back-render.png');bpy.ops.render.render(write_still=True)
camera.location=(1.2,2.4,1.7);camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.wm.save_as_mainfile(filepath=str(root/'StrongmanBelt_Textured.blend'))
