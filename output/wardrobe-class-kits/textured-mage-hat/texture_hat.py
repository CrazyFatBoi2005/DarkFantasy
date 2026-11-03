"""Author a UV-mapped 256px albedo on the unchanged Meshy hat; no paid generation."""
import bpy, math, json
from mathutils import Vector
from pathlib import Path
from array import array
root=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root.parent/'meshy-test/M01.fbx'))
hat=next(o for o in bpy.context.scene.objects if o.type=='MESH')
bpy.context.view_layer.objects.active=hat;hat.select_set(True)
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
hat.name='MageHat_M01';mesh=hat.data
mesh.calc_loop_triangles();original_triangles=len(mesh.loop_triangles)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.015)
bpy.ops.object.mode_set(mode='OBJECT')
uv=mesh.uv_layers.active.data
lo=min(v.co.z for v in mesh.vertices);hi=max(v.co.z for v in mesh.vertices);height=hi-lo
W=256;pixels=array('f',[0.0])*(W*W*4);painted=set()
def noise(x,y,z):return ((x*73856093)^(y*19349663)^(z*83492791))&255
def distline(x,y,ax,ay,bx,by):
 dx=bx-ax;dy=by-ay;t=max(0,min(1,((x-ax)*dx+(y-ay)*dy)/max(1e-8,dx*dx+dy*dy)))
 return math.hypot(x-ax-t*dx,y-ay-t*dy)
def colour(p,normal):
 x,y,z=p;t=(z-lo)/height;angle=math.atan2(y,x)
 qx=math.floor(x*45);qy=math.floor(y*45);qz=math.floor(z*45)
 n=noise(qx,qy,qz);f=(n/255-.5)*.045
 base=(.36+f,.19+f*.55,.285+f*.8)
 if normal.z<-.6 and t<.28:base=(.16+f*.5,.09+f*.3,.13+f*.4)
 elif t<.23:base=(.40+f,.215+f*.5,.31+f*.8)
 # A rough ochre patch at the front left of the cone; wholly painted, no new geometry.
 a=(angle+2.02)/.68;v=(t-.49)/.24
 border=abs(a)<.53 and abs(v)<.53 and t>.22
 patch=abs(a)<.48 and abs(v)<.48 and t>.22
 gold=(.69,.42,.14);thread=(.80,.57,.24)
 if border:base=(.29,.16,.12)
 if patch:
  f2=(noise(math.floor(a*10),math.floor(v*10),3)/255-.5)*.07
  base=(gold[0]+f2,gold[1]+f2*.7,gold[2]+f2*.3)
 # Short ochre repair stitches around the patch perimeter.
 for k in [-.33,0,.33]:
  if ((abs(a-k)<.035 and .43<abs(v)<.64) or (abs(v-k)<.045 and .43<abs(a)<.63)) and t>.22:base=thread
 # Four large diagonal cross stitches down the front right seam.
 sa=(angle+1.05)*.22
 if abs(sa)<.015 and .36<t<.85:base=(.22,.11,.17)
 for cz in [.40,.52,.64,.76]:
  sy=(t-cz)*.67
  if min(distline(sa,sy,-.024,-.018,.024,.018),distline(sa,sy,-.024,.018,.024,-.018))<.006:base=thread
 return tuple(max(0,min(1,c)) for c in base)+(1,)
for tri in mesh.loop_triangles:
 idx=tri.loops
 a,b,c=[uv[i].uv*W for i in idx]
 pa,pb,pc=[mesh.vertices[mesh.loops[i].vertex_index].co for i in idx]
 den=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y)
 if abs(den)<1e-8:continue
 for iy in range(max(0,int(min(a.y,b.y,c.y))),min(W,int(max(a.y,b.y,c.y))+1)):
  for ix in range(max(0,int(min(a.x,b.x,c.x))),min(W,int(max(a.x,b.x,c.x))+1)):
   px=ix+.5;py=iy+.5
   u=((b.y-c.y)*(px-c.x)+(c.x-b.x)*(py-c.y))/den
   v=((c.y-a.y)*(px-c.x)+(a.x-c.x)*(py-c.y))/den;w=1-u-v
   if min(u,v,w)<-.001:continue
   rgba=colour(pa*u+pb*v+pc*w,tri.normal)
   off=(iy*W+ix)*4;pixels[off:off+4]=array('f',rgba);painted.add((ix,iy))
# Dilate only empty texels, preserving island interiors, for robust sampling at UV seams.
for step in range(4):
 adds={}
 for ix,iy in painted:
  for dx,dy in [(1,0),(-1,0),(0,1),(0,-1)]:
   xx=ix+dx;yy=iy+dy
   if 0<=xx<W and 0<=yy<W and (xx,yy) not in painted:
    adds[(xx,yy)]=pixels[(iy*W+ix)*4:(iy*W+ix)*4+4]
 for (ix,iy),rgba in adds.items():pixels[(iy*W+ix)*4:(iy*W+ix)*4+4]=rgba
 painted.update(adds)
for i in range(W*W):
 if pixels[i*4+3]==0:pixels[i*4:i*4+4]=array('f',(.22,.11,.17,1))
image=bpy.data.images.new('MageHat_Albedo_256',width=W,height=W,alpha=False)
image.pixels.foreach_set(pixels);image.filepath_raw=str(root/'MageHat_Albedo_256.png');image.file_format='PNG';image.save()
mat=bpy.data.materials.new('MageHat_Plum_Pixel');mat.use_nodes=True
bsdf=mat.node_tree.nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=.95
bsdf.inputs['Metallic'].default_value=0
tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest'
mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
mesh.materials.clear();mesh.materials.append(mat)
for p in mesh.polygons:p.use_smooth=False
bpy.ops.object.select_all(action='DESELECT');hat.select_set(True);bpy.context.view_layer.objects.active=hat
bpy.ops.export_scene.fbx(filepath=str(root/'MageHat_Textured.fbx'),use_selection=True,add_leaf_bones=False,path_mode='COPY',embed_textures=False,axis_forward='-Z',axis_up='Y')
bpy.ops.export_scene.gltf(filepath=str(root/'MageHat_Textured.glb'),export_format='GLB',use_selection=True)
# Neutral product lighting, no texture-baked highlights/shadows.
s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=24
s.world=bpy.data.worlds.new('World');s.world.color=(.22,.22,.22)
s.render.resolution_x=800;s.render.resolution_y=800;s.render.resolution_percentage=100;s.view_settings.view_transform='Standard'
center=Vector((0,0,(lo+hi)/2));extent=.98
for d,power in [((-2,-3,4),320),((3,-1,2),130)]:
 bpy.ops.object.light_add(type='AREA',location=center+Vector(d)*extent)
 o=bpy.context.object;o.data.energy=power;o.data.size=3;o.rotation_euler=(center-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;s.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=1.25
for name,d in [('front',(0,-4,1.7)),('three-quarter',(2,-4,1.8)),('back',(-2,4,1.8))]:
 cam.location=center+Vector(d);cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler()
 s.render.filepath=str(root/(name+'.png'));bpy.ops.render.render(write_still=True)
image.pack();bpy.ops.wm.save_as_mainfile(filepath=str(root/'MageHat_Textured.blend'))
mesh.calc_loop_triangles()
(root/'validation.json').write_text(json.dumps({'source_triangles':original_triangles,'output_triangles':len(mesh.loop_triangles),'texture_size':[W,W],'uv_layers':len(mesh.uv_layers),'materials':len(mesh.materials),'additional_meshy_credits':0,'geometry_changed':False},indent=2)+'\n')
