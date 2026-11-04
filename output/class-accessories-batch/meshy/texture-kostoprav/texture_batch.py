import bpy, math, json, hashlib
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent.parent
COLORS={'bone':(176,157,111),'boneedge':(204,187,143),'inside':(80,66,46),'cloth':(57,46,39),'leather':(71,51,36),'patch':(98,68,46),'stitch':(179,158,115),'seam':(34,27,22),'pale':(178,153,104),'rustpatch':(130,94,68),'greenpatch':(108,106,69)}
def noise(p):
 # Low contrast, coarse deterministic dye variation, shared across adjacent faces.
 x,y,z=[math.floor(v*25) for v in p];return (((x*13+y*7+z*19)%11)-5)*1.2

def color(id,p,n,region,variant):
 x,y,z=p;theta=math.atan2(y-.5,x-.5);t=(theta+math.pi)/(2*math.pi)
 c=COLORS[region]; delta=noise(p)
 if id in ('K01','K02'):
  if region=='bone':
   # Deliberate narrow segment seams; matching collar halves have same layout.
   if abs((t*8)%1-.5)<.028:c=COLORS['inside']
   if z>.88 or z<.09:c=COLORS['boneedge']
 elif id=='K04':
  if region=='cloth':
   if z>.87 or z<.11:c=COLORS['leather']
   if (.76<z<.83 or .18<z<.25) and (t*36)%1<.58:c=COLORS['stitch']
   if .12<t<.25 and .36<z<.72:c=COLORS['patch']
 elif id=='K03':
  # Broad repaired patches with oversized painted cross-stitches.
  for cx,cz in [(.2,.35),(.7,.3),(.43,.58),(.8,.65)]:
   dx=x-cx;dz=z-cz
   if abs(dx)<.095 and abs(dz)<.095:
    c=COLORS['patch']
    if abs(dx-dz)<.018 or abs(dx+dz)<.018:c=COLORS['stitch']
  if z<.10:c=COLORS['leather']
 elif id=='K05':
  if region=='leather':
   if z<.10:c=COLORS['seam']
   if (x<.3 and z<.45) or (x>.65 and .3<z<.75):c=COLORS['patch']
   # Repair seam down instep and ankle, with thick oblique bars.
   seam=.49+.07*math.sin(z*5)
   if abs(x-seam)<.012:c=COLORS['seam']
   if abs(x-seam)<.09 and (z*8)%1<.18:c=COLORS['stitch']
 elif id=='K06':
  if region=='pale':
   patchx=.3 if variant=='L' else .65
   if x<patchx and .25<z<.55:c=COLORS['rustpatch']
   if x> (.65 if variant=='L' else .35) and .13<z<.32:c=COLORS['greenpatch']
   if z<.10:c=COLORS['boneedge']
   # Different repair routes for left/right, not a mirrored painted image.
   seam=(.3+.18*z) if variant=='L' else (.63-.10*z)
   if .25<z<.63 and abs(x-seam)<.016:c=COLORS['seam']
   if .25<z<.63 and abs(x-seam)<.08 and (z*11+(0 if variant=='L' else .4))%1<.22:c=COLORS['seam']
 return tuple(max(0,min(255,k+delta))/255 for k in c)+(1,)

def classify(id,center,normal):
 x,y,z=center
 if id in ('K01','K02'):
  radial=Vector((x-.5,y-.5,0));out=normal.dot(radial)
  if out<-.03:return 'inside'
  if abs(x-.5)<.12 and y<.10 and .2<z<.8:return 'leather'
  return 'bone'
 if id=='K04':return 'cloth'
 if id=='K03':return 'cloth'
 if id=='K05':
  # Small projecting clasp uses whole faces, not an image-space cut across the buckle.
  if .48<x<.87 and y<.13 and .42<z<.7:return 'bone'
  return 'leather'
 if id=='K06':return 'pale'

def counts(meshes):
 total=0
 for o in meshes:o.data.calc_loop_triangles();total+=len(o.data.loop_triangles)
 return total

def run(id):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 source=ROOT/id/'source.fbx';digest=hashlib.sha256(source.read_bytes()).hexdigest()
 bpy.ops.import_scene.fbx(filepath=str(source))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];before=counts(meshes)
 points=[o.matrix_world@v.co for o in meshes for v in o.data.vertices]
 low=Vector([min(p[i] for p in points) for i in range(3)]);high=Vector([max(p[i] for p in points) for i in range(3)]);extent=high-low
 out=ROOT/id/'textured';out.mkdir(exist_ok=True)
 info={'id':id,'triangles':before,'source_sha256':digest,'geometry_changed':False,'geometry_blocked':id=='K03','variants':{}}
 for variant in (['L','R'] if id=='K06' else ['main']):
  pixels=[0.12,0.10,0.08,1.0]*(256*256);fi=0
  for o in meshes:
   mesh=o.data
   uv=mesh.uv_layers.get('DiffuseUV') or mesh.uv_layers.new(name='DiffuseUV')
   for face in mesh.polygons:
    assert len(face.vertices)==3,'Source must be triangulated already'
    ps=[o.matrix_world@mesh.vertices[i].co for i in face.vertices]
    normps=[Vector([(p[i]-low[i])/max(extent[i],1e-6) for i in range(3)]) for p in ps]
    center=sum(normps,Vector())/3;normal=(o.matrix_world.to_3x3()@face.normal).normalized();region=classify(id,center,normal)
    tilex=(fi%16)*16;tiley=(fi//16)*16;fi+=1
    coords=[(tilex+2,tiley+2),(tilex+14,tiley+2),(tilex+2,tiley+14)]
    for li,(u,v) in zip(face.loop_indices,coords):uv.data[li].uv=(u/256,v/256)
    for py in range(16):
     for px in range(16):
      b=(px+.5-2)/12;c=(py+.5-2)/12;a=1-b-c
      point=normps[0]*a+normps[1]*b+normps[2]*c
      rgba=color(id,point,normal,region,variant)
      k=((tiley+py)*256+tilex+px)*4;pixels[k:k+4]=rgba
  image=bpy.data.images.new(id+'_'+variant+'_Albedo_256',256,256,alpha=False);image.pixels.foreach_set(pixels);image.filepath_raw=str(out/(id+'_'+variant+'_Albedo_256.png'));image.file_format='PNG';image.save()
  mat=bpy.data.materials.new(id+'_'+variant+'_Diffuse');mat.use_nodes=True
  nt=mat.node_tree;bsdf=nt.nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=1;bsdf.inputs['Metallic'].default_value=0
  tex=nt.nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest';nt.links.new(tex.outputs['Color'],bsdf.inputs['Base Color']);nt.nodes.active=tex
  for o in meshes:
   o.data.materials.clear();o.data.materials.append(mat)
   for face in o.data.polygons:face.material_index=0
  bpy.ops.object.select_all(action='DESELECT')
  for o in meshes:o.select_set(True)
  bpy.context.view_layer.objects.active=meshes[0]
  fbx=out/(id+'_'+variant+'_Textured.fbx')
  bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},path_mode='COPY',embed_textures=True,add_leaf_bones=False)
  # Export re-import: confirm all geometry and texture channels before render-only normalization.
  old=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(fbx));new=[o for o in bpy.data.objects if o not in old];roundmeshes=[o for o in new if o.type=='MESH']
  validation={'triangles':counts(roundmeshes),'uv_layers':[len(o.data.uv_layers) for o in roundmeshes],'materials':[len(o.data.materials) for o in roundmeshes]}
  validation['image_nodes']=sum(1 for o in roundmeshes for m in o.data.materials if m and m.use_nodes for node in m.node_tree.nodes if node.type=='TEX_IMAGE' and node.image)
  assert validation['triangles']==before and all(validation['uv_layers']) and validation['image_nodes']>0
  for o in new:bpy.data.objects.remove(o,do_unlink=True)
  info['variants'][variant]=validation
  bpy.ops.wm.save_as_mainfile(filepath=str(out/(id+'_'+variant+'_Textured.blend')))
  # Workbench texture mode gives honest real mesh/material review without post-processing.
  originals=[(o,o.matrix_world.copy()) for o in meshes];center=(low+high)*.5;size=max(extent)
  for o,m in originals:o.parent=None;o.matrix_world=m;o.location=(o.location-center)/size;o.scale/=size
  scene=bpy.context.scene;scene.render.engine='BLENDER_WORKBENCH';scene.render.resolution_x=768;scene.render.resolution_y=768;scene.render.resolution_percentage=100
  scene.display.shading.show_specular_highlight=False;scene.display.shading.light='STUDIO';scene.display.shading.color_type='TEXTURE';scene.display.shading.show_shadows=True;scene.display.shading.show_cavity=True;scene.display.shading.cavity_type='BOTH';scene.display.shading.background_type='WORLD';scene.world=bpy.data.worlds.new('World');scene.world.color=(.12,.12,.12)
  cd=bpy.data.cameras.new('Review');camera=bpy.data.objects.new('Review',cd);scene.collection.objects.link(camera);scene.camera=camera;cd.type='ORTHO';cd.ortho_scale=1.35
  for label,point in [('front',(2,-4,2)),('back',(-2,4,2)),('side',(4,1,1))]:
   camera.location=point;camera.rotation_euler=(-camera.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(out/(variant+'-'+label+'.png'));bpy.ops.render.render(write_still=True)
  bpy.data.objects.remove(camera,do_unlink=True)
  for o,m in originals:o.matrix_world=m
 assert hashlib.sha256(source.read_bytes()).hexdigest()==digest
 (out/'validation.json').write_text(json.dumps(info,indent=2));print('FINISHED',id,info,flush=True)
 return info
results=[]
for id in ['K01','K02','K03','K04','K05','K06']:
 results.append(run(id))
 (ROOT/'texture-kostoprav'/'validation.json').write_text(json.dumps(results,indent=2))
