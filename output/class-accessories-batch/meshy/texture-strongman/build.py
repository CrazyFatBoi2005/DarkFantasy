import bpy,math,json,random
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
def atlas(path,variant,item):
 image=bpy.data.images.new(path.stem,256,256,alpha=False);pixels=[0.0]*(256*256*4)
 colors=[(63,40,29),(105,107,101),(91,35,35),(39,28,23)]
 for y in range(256):
  for x in range(256):
   tile=x//128+2*(y//128);u=x%128;v=y%128;c=list(colors[tile]);noise=((u//9*17+v//11*13)%7-3)
   c=[n+noise for n in c]
   if tile==1:
    if (v<14 and ((u//17)%3!=0)) or ((u-36)**2/90+(v-45)**2/140<1):c=[93+noise,56+noise,33+noise]
    if v in (24,25) and 22<u<42:c=[105,104,95]
   if tile==0 or (tile==3 and item=='S06'):
    if variant=='left' and 24<u<43 and 48<v<82:c=[78+noise,49+noise,30+noise]
    if variant=='right' and 77<u<96 and 30<v<61:c=[47+noise,32+noise,25+noise]
    if (variant=='left' and u in (22,23,44,45) and 48<v<82 and v%9<3) or (variant=='right' and v in (28,29,62,63) and 77<u<96 and u%9<3):c=[119,96,65]
   if item=='S06' and tile==0 and 25<u<101 and 62<v<84:
    c=[97+noise,99+noise,94+noise]
    if u in (26,27,99,100) or v in (63,64,82,83):c=[125,124,108]
   pixels[(y*256+x)*4:(y*256+x)*4+4]=[(max(0,min(255,n))/255)**1.35 for n in c]+[1]
 image.pixels=pixels;image.filepath_raw=str(path);image.file_format='PNG';image.save();return image
results=[]
for id in ['S01','S02','S06']:
 variants=['left','right'] if id=='S06' else ['base']
 for variant in variants:
  bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(ROOT/id/'source.fbx'))
  meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];out=ROOT/id/'textured';out.mkdir(exist_ok=True)
  tag=id+('-'+variant if id=='S06' else '')
  image=atlas(out/(tag+'_Albedo_256.png'),variant,id)
  mat=bpy.data.materials.new(tag);mat.use_nodes=True;nodes=mat.node_tree.nodes;bs=nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.9
  tex=nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
  triangles=0
  for o in meshes:
   mesh=o.data;mesh.calc_loop_triangles();triangles+=len(mesh.loop_triangles);uv=mesh.uv_layers.new(name='UVMap')
   coords=[v.co for v in mesh.vertices];lo=Vector([min(v[i] for v in coords) for i in range(3)]);hi=Vector([max(v[i] for v in coords) for i in range(3)])
   buckle=set()
   if id=='S02':
    adj={v.index:set() for v in mesh.vertices}
    for e in mesh.edges:a,b=e.vertices;adj[a].add(b);adj[b].add(a)
    seen=set();comps=[]
    for v in adj:
     if v in seen:continue
     todo=[v];seen.add(v);comp=set()
     while todo:
      k=todo.pop();comp.add(k)
      for n in adj[k]-seen:seen.add(n);todo.append(n)
     comps.append(comp)
    buckle=min(comps,key=len)
   for p in mesh.polygons:
    center=p.center;tile=1 if id=='S01' or (id=='S02' and p.vertices[0] in buckle) else 0
    if id=='S06':
     if center.y<lo.y+(hi.y-lo.y)*.15:tile=2
     elif p.normal.z<0:tile=3
    axis=max(range(3),key=lambda i:abs(p.normal[i]));axes=[i for i in range(3) if i!=axis]
    if id=='S06':axes=[0,1]
    for li in p.loop_indices:
     co=mesh.vertices[mesh.loops[li].vertex_index].co
     u=(co[axes[0]]-lo[axes[0]])/max(hi[axes[0]]-lo[axes[0]],.001);v=(co[axes[1]]-lo[axes[1]])/max(hi[axes[1]]-lo[axes[1]],.001)
     if id=='S01':
      u=(math.atan2(co.z,co.x)+math.pi)/(2*math.pi);v=(co.y-lo.y)/(hi.y-lo.y)
     uv.data[li].uv=((tile%2*128+4+u*120)/256,(tile//2*128+4+v*120)/256)
   mesh.materials.clear();mesh.materials.append(mat)
  bpy.ops.object.select_all(action='DESELECT')
  for o in meshes:o.select_set(True)
  bpy.context.view_layer.objects.active=meshes[0]
  fbx=out/(tag+'.fbx');bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},path_mode='COPY',embed_textures=True,add_leaf_bones=False)
  # Render authored exported material on normalized copies; source geometry untouched.
  points=[o.matrix_world@v.co for o in meshes for v in o.data.vertices];lo=Vector([min(v[i] for v in points) for i in range(3)]);hi=Vector([max(v[i] for v in points) for i in range(3)]);center=(lo+hi)*.5;size=max(hi-lo)
  for o in meshes:m=o.matrix_world.copy();o.parent=None;o.matrix_world=m;o.location=(o.location-center)/size;o.scale/=size
  scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=16;scene.render.resolution_x=640;scene.render.resolution_y=640;scene.render.resolution_percentage=100
  scene.world=bpy.data.worlds.new('World');scene.world.use_nodes=True;scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.27,.25,.23,1);scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.7
  cd=bpy.data.cameras.new('Camera');cam=bpy.data.objects.new('Camera',cd);scene.collection.objects.link(cam);scene.camera=cam;cd.type='ORTHO';cd.ortho_scale=1.4
  for name,pos,power in [('Key',(2,-3,4),350),('Fill',(-3,-1,2),180),('Rim',(1,3,3),220)]:
   ld=bpy.data.lights.new(name,'AREA');ld.energy=power;ld.shape='DISK';ld.size=3;ob=bpy.data.objects.new(name,ld);scene.collection.objects.link(ob);ob.location=pos;ob.rotation_euler=(-ob.location).to_track_quat('-Z','Y').to_euler()
  for view,pos in [('front',(2,-4,2)),('back',(-2,4,2))]:
   cam.location=pos;cam.rotation_euler=(-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(out/(tag+'-'+view+'.png'));bpy.ops.render.render(write_still=True)
  bpy.ops.wm.save_as_mainfile(filepath=str(out/(tag+'.blend')))
  bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(fbx));loaded=[o for o in bpy.context.scene.objects if o.type=='MESH'];count=0
  for o in loaded:o.data.calc_loop_triangles();count+=len(o.data.loop_triangles)
  textures=[n.image for m in bpy.data.materials if m.use_nodes for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
  check={'id':id,'variant':variant,'triangles':count,'source_triangles':triangles,'uv':all(len(o.data.uv_layers)>0 for o in loaded),'texture_images':len(textures),'dimensions':[list(i.size) for i in textures]}
  assert count==triangles and check['uv'] and textures
  results.append(check);(ROOT/'texture-strongman'/'validation.json').write_text(json.dumps(results,indent=2));print('FINISHED',tag,flush=True)
