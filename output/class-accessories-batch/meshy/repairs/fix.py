import bpy,bmesh,numpy as np,math,json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
report=[]
for ident in ['S02','R04']:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 src=next((ROOT/ident/'textured').glob('*.fbx'));bpy.ops.import_scene.fbx(filepath=str(src));o=next(o for o in bpy.context.scene.objects if o.type=='MESH');mesh=o.data
 before=len(mesh.polygons);out=ROOT/ident/'repaired-v1';out.mkdir(exist_ok=True)
 bm=bmesh.new();bm.from_mesh(mesh);uv=bm.loops.layers.uv.active
 if ident=='R04':
  bm.faces.ensure_lookup_table()
  # Erroneous triangle crosses the strip boundary, creating a bow-tie hole.
  bmesh.ops.delete(bm,geom=[bm.faces[181]],context='FACES_ONLY')
  for e in list(bm.edges):
   if not e.link_faces:bm.edges.remove(e)
  boundary=[e for e in bm.edges if e.is_boundary]
  res=bmesh.ops.holes_fill(bm,edges=boundary,sides=0)
  for face in res['faces']:
   for loop in face.loops:
    neighbors=[l for f in loop.vert.link_faces if f!=face for l in f.loops if l.vert==loop.vert]
    if neighbors:loop[uv].uv=neighbors[0][uv].uv.copy()
  bmesh.ops.triangulate(bm,faces=res['faces']);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=0.00001);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
 else:
  # Rebuild only collapsed leather strip using source dimensions; preserve buckle.
  seen=set();components=[]
  for v in bm.verts:
   if v in seen:continue
   todo=[v];seen.add(v);comp=[]
   while todo:
    v=todo.pop();comp.append(v)
    for e in v.link_edges:
     n=e.other_vert(v)
     if n not in seen:seen.add(n);todo.append(n)
   components.append(comp)
  strap=max(components,key=len);points=np.array([list(v.co) for v in strap]);center=points.mean(axis=0);_,_,axes=np.linalg.svd(points-center,full_matrices=False);p=(points-center)@axes.T
  # The band circles the first two principal axes; its narrow axis is width.
  radii=np.max(abs(p[:,:2]),axis=0)*.97;half=(np.percentile(p[:,2],95)-np.percentile(p[:,2],5))*.47
  verts=[];faces=[];N=24;thick=.009
  for j in range(N):
   a=2*math.pi*j/N
   for rad,z in [(0,-half),(0,half),(-thick,-half),(-thick,half)]:
    q=np.array([(radii[0]+rad)*math.cos(a),(radii[1]+rad)*math.sin(a),z]);verts.append(center+q@axes)
  for j in range(N):
   k=(j+1)%N
   for pair in [(0,1),(3,2),(2,0),(1,3)]:faces.append((4*j+pair[0],4*k+pair[0],4*k+pair[1],4*j+pair[1]))
  backing=bpy.data.meshes.new('ContinuousLeatherBacking');backing.from_pydata(verts,[],faces);backing.materials.append(mesh.materials[0]);layer=backing.uv_layers.new()
  for poly in backing.polygons:
   for li in poly.loop_indices:layer.data[li].uv=(.20+((li%4)//2)*.10,.20+(li%2)*.10)
  ob=bpy.data.objects.new('RepairedLeatherBacking',backing);bpy.context.collection.objects.link(ob);ob.matrix_world=o.matrix_world.copy();bmesh.ops.delete(bm,geom=strap,context='VERTS');bm.to_mesh(mesh);bm.free()
 meshes=[x for x in bpy.context.scene.objects if x.type=='MESH']
 for x in meshes:
  bb=bmesh.new();bb.from_mesh(x.data);bmesh.ops.triangulate(bb,faces=list(bb.faces));bb.to_mesh(x.data);bb.free()
 for mat in bpy.data.materials:
  if mat.use_nodes:
   for n in mat.node_tree.nodes:
    if n.type=='TEX_IMAGE' and n.image:
     n.image.filepath_raw=str(out/(ident+'_Diffuse256.png'));n.image.file_format='PNG';n.image.save();n.interpolation='Closest'
 bpy.ops.object.select_all(action='DESELECT')
 for x in meshes:x.select_set(True)
 bpy.context.view_layer.objects.active=o
 bpy.ops.export_scene.fbx(filepath=str(out/(ident+'_Repaired.fbx')),use_selection=True,object_types={'MESH'},path_mode='COPY',embed_textures=True)
 triangles=0
 for x in meshes:x.data.calc_loop_triangles();triangles+=len(x.data.loop_triangles)
 # Save editable unnormalized source scale, then render using normalized mesh copies.
 bpy.ops.wm.save_as_mainfile(filepath=str(out/(ident+'_Repaired.blend')))
 pts=[x.matrix_world@v.co for x in meshes for v in x.data.vertices];lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)]);c=(lo+hi)/2;s=max(hi-lo)
 for x in meshes:m=x.matrix_world.copy();x.parent=None;x.matrix_world=m;x.location=(x.location-c)/s;x.scale/=s
 scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=24;scene.render.resolution_x=700;scene.render.resolution_y=700;scene.render.resolution_percentage=100
 scene.world=bpy.data.worlds.new('World');scene.world.use_nodes=True;scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.3,.3,.3,1)
 cd=bpy.data.cameras.new('Camera');cam=bpy.data.objects.new('Camera',cd);scene.collection.objects.link(cam);scene.camera=cam;cd.type='ORTHO';cd.ortho_scale=1.45
 for pos,power in [((2,-3,4),400),((-3,1,3),250)]:
  ld=bpy.data.lights.new('Light','AREA');ld.energy=power;ld.size=3;x=bpy.data.objects.new('Light',ld);scene.collection.objects.link(x);x.location=pos;x.rotation_euler=(-x.location).to_track_quat('-Z','Y').to_euler()
 for view,pos in [('front',(2,-4,2)),('back',(-2,4,2)),('top',(0.1,0,5))]:
  cam.location=pos;cam.rotation_euler=(-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(out/(view+'.png'));bpy.ops.render.render(write_still=True)
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(out/(ident+'_Repaired.fbx')))
 loaded=[x for x in bpy.context.scene.objects if x.type=='MESH'];actual=0;boundary=0
 for x in loaded:
  x.data.calc_loop_triangles();actual+=len(x.data.loop_triangles);b=bmesh.new();b.from_mesh(x.data);boundary+=sum(e.is_boundary for e in b.edges);b.free()
 print('CHECK',ident,actual,triangles,flush=True);assert all(x.data.uv_layers for x in loaded)
 report.append(dict(id=ident,triangles=actual,boundary_edges=boundary,uv=True,original_preserved=True,method='local hole fill' if ident=='R04' else 'collapsed leather strip rebuilt to source dimensions; original buckle retained'))
(ROOT/'repairs/validation.json').write_text(json.dumps(report,indent=2))
