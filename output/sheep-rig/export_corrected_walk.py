import bpy, os, json
from mathutils import Vector
root='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig'
bpy.ops.wm.open_mainfile(filepath=root+'/WoollyWanderer-corrected-review.blend')
if bpy.context.object and bpy.context.object.mode!='OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
scene=bpy.context.scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
rig.data.pose_position='POSE'
action=rig.animation_data.action
scene.frame_start=int(action.frame_range[0]); scene.frame_end=int(action.frame_range[1])
scene.render.fps=30
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True)
for o in scene.objects:
 if o.type=='MESH': o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=root+'/WoollyWanderer-corrected-walking.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0.0,path_mode='COPY',embed_textures=True,axis_forward='-Z',axis_up='Y')
