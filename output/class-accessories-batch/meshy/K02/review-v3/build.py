import bpy,math,json,hashlib
from mathutils import Vector
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
N=256

def shade(id,p,normal,region):
 x,y,z=p;rad=normal.dot(Vector((x-.5,y-.5,0)))
 # Subtle coarse material variation, continuous across mesh faces.
 d=(math.sin(math.floor(x*26)*1.7+math.floor(y*26)*.8+math.floor(z*26)*.35))*2
 if id=='K02':
  c=(181,164,120)
  if rad<-.04:c=(57,43,31)
  else:
   t=(math.atan2(y-.5,x-.5)+math.pi)/(2*math.pi)
   edge=abs((t*8+.5)%1-.5)
   if edge<.034:c=(91,66,43)
   if z>.92:c=(205,188,143)
   if y<.18 and .42<x<.58 and .32<z<.58:c=(123,83,49)
 elif id=='K03':
  c=(65,51,43)
  if rad<-.06:c=(40,32,28)
  else:
   # Patches are broad rectangles with discrete X repair stitches.
   patches=[(.22,.52,.10,.18),(.72,.23,.13,.13)] if y<.5 else [(.37,.35,.13,.13)]
   for cx,cz,wx,wz in patches:
    dx=x-cx;dz=z-cz
    if abs(dx)<wx and abs(dz)<wz:c=(96,68,52)
   stitches=[(.23,.62,.06),(.72,.25,.06),(.77,.63,.065),(.32,.22,.045)] if y<.5 else [(.37,.35,.05)]
   for cx,cz,s in stitches:
    dx=x-cx;dz=z-cz
    if abs(dx)<s and abs(dz)<s and min(abs(dx-dz),abs(dx+dz))<.014:c=(185,163,115)
   if z<.055:c=(44,34,29)
 elif id=='K05':
  c=(65,47,36)
  if z<.12:c=(33,27,23)
  elif z<.39 and y<.35:c=(100,70,48)
  elif x>.69 and .3<z<.84:c=(91,60,42)
  if rad<-.13 and z>.78:c=(31,24,20)
  # Whole projecting clasp faces; preserve center leather binding.
  if region=='bone':c=(184,164,117)
  else:
   if y<.5:
    sx=.44+.10*z
    if .17<z<.91 and abs(x-sx)<.012:c=(29,24,21)
    for cz in [.27,.55,.79]:
     dx=x-(.44+.10*cz);dz=z-cz
     if abs(dx)<.06 and abs(dz)<.055 and min(abs(dx-dz),abs(dx+dz))<.012:c=(183,161,112)
 return tuple(max(0,min(255,v+d))/255 for v in c)+(1,)

def tris(objects):
 a=[]
 for o in objects:
  o.data.calc_loop_triangles()
  a.extend(sorted(tuple(round(v,5) for v in o.matrix_world@o.data.vertices[i].co) for i in t.vertices) for t in o.data.loop_triangles)
 return sorted(a)

def run(id):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 src=ROOT/id/('repaired-v1/K03_Repaired.fbx' if id=='K03' else 'source.fbx');out=ROOT/id/'review-v3';out.mkdir(exist_ok=True)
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
for id in ['K02','K03','K05']:run(id)
