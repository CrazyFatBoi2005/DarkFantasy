import bpy,bmesh,numpy as np,math,json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
report=[]
for ident in ['K01','K03']:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 src=next((ROOT/ident/'textured').glob('*.fbx'));bpy.ops.import_scene.fbx(filepath=str(src));o=next(o for o in bpy.context.scene.objects if o.type=='MESH');mesh=o.data
 before=len(mesh.polygons);out=ROOT/ident/'repaired-v1';out.mkdir(exist_ok=True)
 bm=bmesh.new();bm.from_mesh(mesh);uv=bm.loops.layers.uv.active
 bm.faces.ensure_lookup_table()
 if ident=='K03':
  bmesh.ops.delete(bm,geom=[bm.faces[i] for i in range(115,121)],context='FACES_ONLY')
  bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
  bpy.context.view_layer.objects.active=o
  mod=o.modifiers.new('Cloth thickness','SOLIDIFY');mod.thickness=.006;mod.offset=-1
  bpy.ops.object.modifier_apply(modifier=mod.name)
 else:
  boundary=[e for e in bm.edges if e.is_boundary]
  res=bmesh.ops.holes_fill(bm,edges=boundary,sides=0)
  bm.verts.ensure_lookup_table()
  for ids in [(10,20,53),(10,53,52),(10,52,36),(53,43,52)]:
   res['faces'].append(bm.faces.new([bm.verts[i] for i in ids]))
  for face in res['faces']:
   for loop in face.loops:
    neighbors=[l for f in loop.vert.link_faces if f!=face for l in f.loops if l.vert==loop.vert]
    if neighbors:loop[uv].uv=neighbors[0][uv].uv.copy()
  bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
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
 report.append(dict(id=ident,triangles=actual,boundary_edges=boundary,uv=True,original_preserved=True,method='local hole fill' if ident=='K01' else 'removed neck cap and added cloth thickness'))
(ROOT/'repairs/kostoprav-validation.json').write_text(json.dumps(report,indent=2))
