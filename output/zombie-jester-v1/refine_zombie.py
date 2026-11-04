import bpy, json
from pathlib import Path
from mathutils import Matrix,Vector
OUT=Path(__file__).resolve().parent
scene=bpy.data.scenes['Zombie Jester - PSX Concept']
bpy.context.window.scene=scene
col=bpy.data.collections['CHARACTER | Zombie Jester']
objs=list(col.objects)
head_names={'Head','Pointed ear L','Pointed ear R','Ear inner L','Ear inner R','Eye socket L','Eye socket R','Ivory eye L','Ivory eye R','Square pupil L','Square pupil R','Nose','Nostril','Nostril.001','Crooked smile','Little tooth','Long tooth','Jester cap base','Drooping hat horn L','Drooping hat horn R','Hat bell L','Hat bell R','Hat bell L slit','Hat bell R slit'}
pivot=Vector((0,0,1.397))
tilt=Matrix.Translation(pivot) @ Matrix.Rotation(.115,4,'Y') @ Matrix.Translation(-pivot)
for o in objs:
    if o.name in head_names or o.name.startswith('Cap hem'):
        o.matrix_world=tilt @ o.matrix_world
    if o.name.startswith('Sceptre'):
        o.location.x += .07
# Union overlapping cap sections to remove the internal edges at their join.
cap=bpy.data.objects['Jester cap base']
bpy.ops.object.select_all(action='DESELECT')
cap.select_set(True)
bpy.context.view_layer.objects.active=cap
for name in ['Drooping hat horn L','Drooping hat horn R']:
    horn=bpy.data.objects[name]
    mod=cap.modifiers.new('Join hat fabric','BOOLEAN')
    mod.operation='UNION';mod.solver='EXACT';mod.object=horn
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(horn,do_unlink=True)
scene.render.filepath=str(OUT/'preview.png')
objs=list(col.objects)
bpy.ops.object.select_all(action='DESELECT')
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=bpy.data.objects['Head']
bpy.ops.export_scene.gltf(filepath=str(OUT/'zombie-jester.glb'),export_format='GLB',use_selection=True,export_cameras=False,export_lights=False)
bpy.ops.export_scene.fbx(filepath=str(OUT/'zombie-jester.fbx'),use_selection=True,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True)
meshes=[o for o in objs if o.type=='MESH']
stats={'meshes':len(meshes),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in meshes),'rigged':False,'textures':'64x64 nearest-neighbor','reference':'reference.png'}
(OUT/'model-info.json').write_text(json.dumps(stats,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'zombie-jester.blend'))
print(stats)
