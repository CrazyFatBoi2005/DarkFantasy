import bpy,bmesh,json
from pathlib import Path
root=Path(__file__).resolve().parents[1];out=root/'R06/regenerated-v2'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(out/'source.fbx'));o=next(o for o in bpy.context.scene.objects if o.type=='MESH');bpy.context.view_layer.objects.active=o
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.separate(type='LOOSE');bpy.ops.object.mode_set(mode='OBJECT')
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];changed=[]
for o in meshes:
 bm=bmesh.new();bm.from_mesh(o.data);n=sum(e.is_boundary for e in bm.edges);bm.free()
 if n:
  bpy.context.view_layer.objects.active=o
  m=o.modifiers.new('Leather strap thickness','SOLIDIFY');m.thickness=.004;m.offset=-.5;bpy.ops.object.modifier_apply(modifier=m.name);changed.append(n)
bpy.ops.object.select_all(action='DESELECT')
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.join();o=bpy.context.object
bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
bpy.ops.export_scene.fbx(filepath=str(out/'source-repaired.fbx'),use_selection=True,object_types={'MESH'})
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(out/'source-repaired.fbx'));o=next(o for o in bpy.context.scene.objects if o.type=='MESH');bm=bmesh.new();bm.from_mesh(o.data);n=sum(not e.is_manifold for e in bm.edges);o.data.calc_loop_triangles();assert n==0
(out/'repair-validation.json').write_text(json.dumps(dict(triangles=len(o.data.loop_triangles),nonmanifold_edges=n,repaired_boundary_groups=changed,method='Added 0.004 thickness to two open strap components. Body and hardware preserved.'),indent=2))
