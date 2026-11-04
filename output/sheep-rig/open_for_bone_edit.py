import bpy, os, json
from mathutils import Quaternion
source='/Users/1nternetdirector/Downloads/Meshy_AI_Woolly_Wanderer_20261104_animated_Walking/Meshy_AI_Woolly_Wanderer_20261104_animated_Walking.fbx'
out='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/WoollyWanderer-bone-edit.blend'
if os.path.exists(out):
    raise RuntimeError('Refusing to overwrite existing manual rig file')
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=source)
rigs=[o for o in bpy.context.scene.objects if o.type=='ARMATURE']
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
for image in bpy.data.images:
    if image.source=='FILE':
        candidate=os.path.join(os.path.dirname(source),os.path.basename(image.filepath))
        if os.path.exists(candidate): image.filepath=candidate
bpy.ops.file.pack_all()
bpy.ops.object.select_all(action='DESELECT')
if rigs:
    rig=rigs[0]
    rig.select_set(True); bpy.context.view_layer.objects.active=rig
    rig.show_in_front=True
    rig.data.display_type='OCTAHEDRAL'
    rig.data.pose_position='REST'
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                area.spaces.active.shading.type='MATERIAL'
                region=area.spaces.active.region_3d
                region.view_distance=max(max(o.dimensions) for o in meshes)*2.3 if meshes else 3
                from mathutils import Vector
                pts=[o.matrix_world @ Vector(v) for o in meshes for v in o.bound_box]
                if pts: region.view_location=sum(pts,Vector())/len(pts)
                region.view_rotation=Quaternion((0.7071068,0.7071068,0,0))
                region.view_perspective='ORTHO'
    bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.wm.save_as_mainfile(filepath=out)
print(json.dumps({'file':out,'rigs':[{'name':r.name,'bones':len(r.data.bones)} for r in rigs],'meshes':[o.name for o in meshes],'actions':[a.name for a in bpy.data.actions]}))
