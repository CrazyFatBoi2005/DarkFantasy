import bpy,math,json,hashlib
from mathutils import Vector
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
N=256

def shade(id,p,normal,region):
 x,y,z=p
 # Pixel clusters form material grain, with low amplitude and no face-local randomness.
 gx,gy,gz=math.floor(x*44),math.floor(y*44),math.floor(z*44)
 grain=(math.sin(gx*1.9+gy*.8+gz*.6)+.5*math.sin(gx*.6-gy*1.2+gz*2.1))*5
 fine=((gx*13+gy*7+gz*3)%5-2)*1.1
 if id=='K04':
  t=(math.atan2(y-.5,x-.5)+math.pi)/(2*math.pi)
  c=(79,58,47)
  inside=normal.dot(Vector((x-.5,y-.5,0)))<-.04
  if inside:c=(58,44,36)
  if z<.08 or z>.92:c=(52,37,30)
  elif z<.12 or z>.88:c=(103,77,58)
  # Double running stitches follow the band, uninterrupted by triangle edges.
  if (.17<z<.22 or .78<z<.83) and (t*42)%1<.56:c=(156,134,97)
  if (.145<z<.17 or .755<z<.78) and (t*42)%1<.56:c=(40,30,25)
  # Free-end seam, restrained cloth panel, no extra decorative symbol.
  if y<.12 and .47<x<.49 and .25<z<.74:c=(42,31,26)
  if y<.12 and .50<x<.53 and .25<z<.74 and (z*14)%1<.48:c=(156,134,97)
  grain*=.7
 else:
  c=(88,65,51)
  seam=.40+.12*z
  toe=x<.30 and z<.45
  panel=x>seam and x<.83 and .32<z<.82
  if toe:c=(119,87,63)
  if panel:c=(110,76,54)
  if z<.11:c=(39,30,25)
  elif z<.145:c=(65,45,33)
  if z>.94:c=(117,93,73)
  inside=normal.dot(Vector((x-.65,y-.5,0)))<-.15 and z>.73
  if inside:c=(39,30,25)
  if region=='bone':
   c=(184,164,122)
   # Leather binding across the middle of the clasp; ends remain bone.
   if .64<x<.73:c=(82,55,39)
   else:
    if .48<z<.51:c=(132,113,80)
    if .58<z<.63:c=(207,188,145)
  elif not inside:
   if x<.30 and .145<z<.45 and abs(x-.29)<.018:c=(72,50,37)
   if y<.45 and .18<z<.93:
    if abs(x-seam)<.014:c=(43,30,24)
    elif .014<abs(x-seam)<.026:c=(125,90,64)
    for cz in [.28,.54,.79]:
     dx=x-(.40+.12*cz);dz=z-cz
     # Each stitch has a narrow shadow and two short ivory threads.
     if abs(dx)<.044 and abs(dz)<.041:
      d=min(abs(dx-dz),abs(dx+dz))
      if d<.016:c=(48,34,25)
      if d<.009:c=(190,171,131)
  # Broad worn patches on toe/heel; never a checkerboard of entire faces.
  if not inside and region!='bone' and z>.15:
   for cx,cy,cz in [(.13,.16,.30),(.87,.22,.25),(.66,.86,.54)]:
    dd=((x-cx)/.09)**2+((y-cy)/.13)**2+((z-cz)/.065)**2
    if dd<1 and (gx+gz)%4!=0:c=tuple(v+16 for v in c)
 return tuple(max(0,min(255,v+grain+fine))/255 for v in c)+(1,)

def tris(objects):
 a=[]
 for o in objects:
  o.data.calc_loop_triangles()
  a.extend(sorted(tuple(round(v,5) for v in o.matrix_world@o.data.vertices[i].co) for i in t.vertices) for t in o.data.loop_triangles)
 return sorted(a)

def run(id):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 src=ROOT/id/('repaired-v1/K03_Repaired.fbx' if id=='K03' else 'source.fbx');out=ROOT/id/'review-v4';out.mkdir(exist_ok=True)
 digest=hashlib.sha256(src.read_bytes()).hexdigest();bpy.ops.import_scene.fbx(filepath=str(src));obs=[o for o in bpy.context.scene.objects if o.type=='MESH'];original=tris(obs)
 points=[o.matrix_world@v.co for o in obs for v in o.data.vertices];lo=Vector([min(p[i] for p in points) for i in range(3)]);hi=Vector([max(p[i] for p in points) for i in range(3)]);ext=hi-lo
 bpy.ops.object.select_all(action='DESELECT')
 for o in obs:o.select_set(True)
 bpy.context.view_layer.objects.active=obs[0];bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.035,area_weight=.25);bpy.ops.object.mode_set(mode='OBJECT')
 pix=[0.0]*(N*N*4);filled=set()
 for o in obs:
  m=o.data;m.calc_loop_triangles();uv=m.uv_layers.active
  for tri in m.loop_triangles:
   vs=[o.matrix_world@m.vertices[i].co for i in tri.vertices];ps=[Vector([(p[j]-lo[j])/max(ext[j],1e-6) for j in range(3)]) for p in vs]
   u=[uv.data[i].uv*N for i in tri.loops];a,b,c=u;den=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y)
   if abs(den)<1e-8:continue
   normal=(o.matrix_world.to_3x3()@tri.normal).normalized()
   centroid=sum(ps,Vector())/3
   region='bone' if id=='K05' and .48<centroid.x<.87 and centroid.y<.13 and .42<centroid.z<.70 else 'base'
   for yy in range(max(0,int(min(v.y for v in u))),min(N,math.ceil(max(v.y for v in u)))):
    for xx in range(max(0,int(min(v.x for v in u))),min(N,math.ceil(max(v.x for v in u)))):
     px=xx+.5;py=yy+.5;wa=((b.y-c.y)*(px-c.x)+(c.x-b.x)*(py-c.y))/den;wb=((c.y-a.y)*(px-c.x)+(a.x-c.x)*(py-c.y))/den;wc=1-wa-wb
     if min(wa,wb,wc)<-.0001:continue
     q=ps[0]*wa+ps[1]*wb+ps[2]*wc;idx=yy*N+xx;pix[idx*4:idx*4+4]=shade(id,q,normal,region);filled.add(idx)
 # Dilate UV padding without blurring the deliberately pixel-painted surface.
 frontier=filled.copy()
 for _ in range(8):
  new=set()
  for i in frontier:
   for j in [i-1,i+1,i-N,i+N]:
    if 0<=j<N*N and j not in filled and j not in new:
     pix[j*4:j*4+4]=pix[i*4:i*4+4];new.add(j)
  filled.update(new);frontier=new
 for i in range(N*N):
  if i not in filled:pix[i*4:i*4+4]=(.12,.09,.07,1)
 im=bpy.data.images.new(id+'_Diffuse256',N,N,alpha=False);im.pixels.foreach_set(pix);im.filepath_raw=str(out/(id+'_Diffuse256.png'));im.file_format='PNG';im.save()
 mat=bpy.data.materials.new(id+'_Mat');mat.use_nodes=True;nodes=mat.node_tree.nodes;bs=nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=1;bs.inputs['Metallic'].default_value=0;tex=nodes.new('ShaderNodeTexImage');tex.image=im;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color']);nodes.active=tex
 for o in obs:
  o.data.materials.clear();o.data.materials.append(mat)
  for p in o.data.polygons:p.material_index=0
 bpy.ops.export_scene.fbx(filepath=str(out/(id+'_Textured.fbx')),use_selection=True,object_types={'MESH'},path_mode='COPY',embed_textures=True,add_leaf_bones=False)
 old=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(out/(id+'_Textured.fbx')));new=[o for o in bpy.data.objects if o not in old];newmeshes=[o for o in new if o.type=='MESH'];ims=[n.image for o in newmeshes for m in o.data.materials for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
 result={'id':id,'source':str(src),'triangles':len(original),'geometry_matches':tris(newmeshes)==original,'uv_layers':[len(o.data.uv_layers) for o in newmeshes],'material_count':[len(o.data.materials) for o in newmeshes],'image_count':len(ims),'images_256':all(tuple(i.size)==(256,256) for i in ims),'source_sha256':digest}
 assert result['geometry_matches'] and all(result['uv_layers']) and ims and result['images_256']
 for o in new:bpy.data.objects.remove(o,do_unlink=True)
 bpy.ops.wm.save_as_mainfile(filepath=str(out/(id+'_Textured.blend')))
 center=(lo+hi)*.5;size=max(ext)
 for o in obs:
  m=o.matrix_world.copy();o.parent=None;o.matrix_world=m;o.location=(o.location-center)/size;o.scale/=size
 sc=bpy.context.scene;sc.render.engine='BLENDER_WORKBENCH';sc.render.resolution_x=900;sc.render.resolution_y=900;sc.render.resolution_percentage=100
 sh=sc.display.shading;sh.light='STUDIO';sh.color_type='TEXTURE';sh.show_specular_highlight=False;sh.show_shadows=True;sh.show_cavity=True;sh.cavity_type='BOTH';sh.background_type='WORLD';sc.world=bpy.data.worlds.new('ReviewWorld');sc.world.color=(.10,.10,.10)
 cd=bpy.data.cameras.new('Camera');cam=bpy.data.objects.new('Camera',cd);sc.collection.objects.link(cam);sc.camera=cam;cd.type='ORTHO';cd.ortho_scale=1.28
 for label,pos in [('front',(2,-4,2)),('back',(-2,4,2)),('side',(4,1,1))]:
  cam.location=pos;cam.rotation_euler=(-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.filepath=str(out/(label+'.png'));bpy.ops.render.render(write_still=True)
 assert hashlib.sha256(src.read_bytes()).hexdigest()==digest
 (out/'validation.json').write_text(json.dumps(result,indent=2));print(result)
for id in ['K04','K05']:run(id)
