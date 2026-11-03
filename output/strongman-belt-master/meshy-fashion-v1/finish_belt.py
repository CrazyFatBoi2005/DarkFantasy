import bpy, math, json
from pathlib import Path
from mathutils import Vector
from array import array
root=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root/'source.fbx'))
objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
for o in objects:
 bpy.context.view_layer.objects.active=o;o.select_set(True)
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
print('BOUNDS',[(o.name,[(min(v.co[i] for v in o.data.vertices),max(v.co[i] for v in o.data.vertices)) for i in range(3)]) for o in objects])
def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def color(p):
 x,y,z=p
 grain=(((math.floor(x*130)*73856093)^(math.floor(y*130)*19349663)^(math.floor(z*130)*83492791))&255)/255-.5
 noise=grain*.055
 # Metal follows raised clasp geometry, keeping the recessed strap dark.
 metal=(-.108<x<.112 and y>.425)
 stud=(-.155<x<-.125 and y>.439)
 if metal or stud:
  worn=((math.floor(x*65)+math.floor(z*65)*17)%13)<3
  c=(.69+noise,.51+noise,.28+noise*.7) if not worn else (.46+noise,.33+noise,.18+noise)
 else:
  t=(1-y/.48)/2
  top=.043+.128*max(0,min(1,t))
  bottom=-.128+.03*max(0,min(1,t))
  edge=min(abs(z-top),abs(z-bottom))
  c=(.22+noise,.195+noise,.17+noise)
  if edge<.008:c=(.34+noise,.23+noise,.14+noise)
  elif edge<.025:c=(.38+noise,.095+noise*.4,.10+noise*.4)
  if .15<x<.195 and y>.426:c=(.25+noise,.18+noise,.12+noise)
 return (*[linear(max(.01,min(1,v))) for v in c],1)
for o in objects:
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(65),island_margin=.025);bpy.ops.object.mode_set(mode='OBJECT')
 mesh=o.data;mesh.calc_loop_triangles();uv=mesh.uv_layers.active.data;W=256
 pixels=array('f',[0])*(W*W*4);painted=set()
 for tri in mesh.loop_triangles:
  a,b,c=[uv[i].uv*W for i in tri.loops];pa,pb,pc=[mesh.vertices[mesh.loops[i].vertex_index].co for i in tri.loops]
  den=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y)
  if abs(den)<1e-8:continue
  for iy in range(max(0,int(min(a.y,b.y,c.y))),min(W,int(max(a.y,b.y,c.y))+1)):
   for ix in range(max(0,int(min(a.x,b.x,c.x))),min(W,int(max(a.x,b.x,c.x))+1)):
    px=ix+.5;py=iy+.5;u=((b.y-c.y)*(px-c.x)+(c.x-b.x)*(py-c.y))/den;v=((c.y-a.y)*(px-c.x)+(a.x-c.x)*(py-c.y))/den;w=1-u-v
    if min(u,v,w)<-.001:continue
    pixels[(iy*W+ix)*4:(iy*W+ix)*4+4]=array('f',color(pa*u+pb*v+pc*w));painted.add((ix,iy))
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
scene.world=bpy.data.worlds.new('Studio');scene.world.color=(.3,.3,.3)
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
