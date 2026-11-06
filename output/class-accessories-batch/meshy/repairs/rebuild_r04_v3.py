import bpy,bmesh,math,json
from pathlib import Path
root=Path(__file__).resolve().parents[1];out=root/'R04/review-v3';out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(root/'R04/source.fbx'));o=next(x for x in bpy.context.scene.objects if x.type=='MESH');bpy.context.view_layer.objects.active=o;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bm=bmesh.new();bm.from_mesh(o.data);bm.verts.ensure_lookup_table();indices=json.loads((root/'repairs/review-v3-parts.json').read_text())['R04'];ids=next(p['indices'] for p in indices if p['vertices']==51);bmesh.ops.delete(bm,geom=[bm.verts[i] for i in ids],context='VERTS');bm.to_mesh(o.data);bm.free()
verts=[];faces=[];N=24
for j in range(N):
 a=2*math.pi*j/N
 for d,z in [(0,-.047),(0,.036),(-.012,-.047),(-.012,.036)]:verts.append(((.475+d)*math.cos(a),.010+(.421+d)*math.sin(a),z))
for j in range(N):
 k=(j+1)%N
 for x,y in [(0,1),(3,2),(2,0),(1,3)]:faces.append((j*4+x,k*4+x,k*4+y,j*4+y))
m=bpy.data.meshes.new('ContinuousStrap');m.from_pydata(verts,[],faces);ob=bpy.data.objects.new('ContinuousStrap',m);bpy.context.collection.objects.link(ob)
bpy.ops.object.select_all(action='DESELECT');o.select_set(True);ob.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.join()
bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);assert all(e.is_manifold for e in bm.edges);bm.free()
bpy.ops.export_scene.fbx(filepath=str(out/'source-repaired.fbx'),use_selection=True,object_types={'MESH'})
(out/'repair.json').write_text(json.dumps(dict(method='Only collapsed strap replaced; original buckle, prong and free end retained',triangles=len(o.data.polygons),segments=24,thickness=.012,nonmanifold_edges=0),indent=2))
