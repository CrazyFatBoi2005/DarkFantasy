"""Free local budget correction of the Meshy source; protect head, feet, cuff and tips."""
from pathlib import Path
import bpy, bmesh, hashlib, json
import numpy as np

JOB=Path(__file__).resolve().parent
SOURCE=JOB/'provider/model.glb'
OUT=JOB/'budget-1000'
OUT.mkdir(exist_ok=True)
source_hash=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(SOURCE))
objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
assert len(objects)==1
original=objects[0];bpy.context.view_layer.objects.active=original;original.select_set(True)
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
before=sum(len(p.vertices)-2 for p in original.data.polygons)
bm=bmesh.new();bm.from_mesh(original.data)
bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=0.000001)
bm.to_mesh(original.data);bm.free();original.data.update()
assert sum(len(p.vertices)-2 for p in original.data.polygons)==before
positions=np.array([tuple(v.co) for v in original.data.vertices])
# Blender uses Z-up after glTF import. The head, legs/cuff/chain and primary tips
# are immutable for this small reduction; only body/inner-wing edges may change.
protected=(positions[:,2]>.16)|(positions[:,2]<-.22)|(np.abs(positions[:,0])>.80)
bm=bmesh.new();bm.from_mesh(original.data)
boundary={v.index for edge in bm.edges if not edge.is_manifold for v in edge.verts}
bm.free()
for index in boundary:protected[index]=True
critical=positions[protected]
trials=[];selected=None
for invert in (False,True):
    obj=original.copy();obj.data=original.data.copy();bpy.context.scene.collection.objects.link(obj)
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    group=obj.vertex_groups.new(name='Budget_Region')
    for vertex in obj.data.vertices:group.add([vertex.index],0.0 if protected[vertex.index] else 1.0,'REPLACE')
    decimate=obj.modifiers.new('Small_Budget_Correction','DECIMATE');decimate.decimate_type='COLLAPSE'
    decimate.ratio=999/before;decimate.use_collapse_triangulate=True
    decimate.vertex_group=group.name;decimate.vertex_group_factor=1000;decimate.invert_vertex_group=invert
    bpy.ops.object.modifier_apply(modifier=decimate.name)
    count=sum(len(p.vertices)-2 for p in obj.data.polygons)
    after=np.array([tuple(v.co) for v in obj.data.vertices])
    drift=float(np.sqrt(((critical[:,None,:]-after[None,:,:])**2).sum(2).min(1)).max())
    trial={'inverted_group':invert,'triangles':count,'protected_vertex_max_nearest_drift':drift}
    trials.append(trial)
    if 980<=count<=1000 and drift<0.000001:selected=obj;break
    bpy.data.objects.remove(obj,do_unlink=True)
assert selected is not None, trials
bpy.data.objects.remove(original,do_unlink=True)
obj=selected;obj.name='Raven_ThreeEye_PSX_1000'
obj.vertex_groups.clear()
bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
for image in bpy.data.images:
    if image.size[0]>1:
        image.pack()
        for material in obj.data.materials:
            if material and material.use_nodes:
                for node in material.node_tree.nodes:
                    if node.type=='TEX_IMAGE':node.interpolation='Closest'
glb=OUT/'Raven_ThreeEye_PSX_1000.glb'
bpy.ops.export_scene.gltf(filepath=str(glb),export_format='GLB',use_selection=True,export_yup=True,export_materials='EXPORT',export_animations=False)
bpy.ops.export_scene.fbx(filepath=str(OUT/'Raven_ThreeEye_PSX_1000.fbx'),use_selection=True,object_types={'MESH'},add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True,axis_forward='-Z',axis_up='Y')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Raven_ThreeEye_PSX.blend'))
after=np.array([tuple(v.co) for v in obj.data.vertices])
report={'source':'provider/model.glb','source_sha256':source_hash,'source_unchanged':source_hash==hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
        'triangles_before':before,'triangles_after':sum(len(p.vertices)-2 for p in obj.data.polygons),
        'protected_vertices':len(critical),'protected_regions':'Head/eyes; lower legs, feet, cuff/chain; primary tips; preexisting boundary/nonmanifold vertices',
        'trials':trials,'bounds_before':[positions.min(0).tolist(),positions.max(0).tolist()],
        'bounds_after':[after.min(0).tolist(),after.max(0).tolist()],
        'budget_glb_sha256':hashlib.sha256(glb.read_bytes()).hexdigest(),
        'scope':'Local Blender budget copy only. No repaint, rig, animation, paid task, production topology or native Unity verification.'}
assert report['source_unchanged']
(OUT/'optimization-report.json').write_text(json.dumps(report,indent=2)+'\n')
print('BUDGET_REPORT '+json.dumps(report),flush=True)
