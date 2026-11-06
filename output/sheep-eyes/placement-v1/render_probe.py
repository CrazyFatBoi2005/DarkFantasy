import bpy,os,json
from mathutils import Vector
out=os.path.dirname(__file__);scene=bpy.context.scene;rig=bpy.data.objects['Armature'];rig.data.pose_position='REST';scene.frame_set(1)
roots=[o for o in scene.objects if o.parent is None];norm=bpy.data.objects.new('EyeReviewScale',None);scene.collection.objects.link(norm)
for o in roots:o.parent=norm
norm.scale=(100,100,100);bpy.context.view_layer.update()
scene.world.use_nodes=True;bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.18,.18,.18,1);bg.inputs[1].default_value=.7
center=Vector((0,-.45,.82))
bpy.ops.object.camera_add(location=(.55,-1.6,1.0));cam=bpy.context.object;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=.6;scene.camera=cam
for loc,power in [((-1,-2,2),100),((1,-1,1.7),70)]:
 bpy.ops.object.light_add(type='AREA',location=loc);l=bpy.context.object;l.data.energy=power;l.data.size=2;l.rotation_euler=(center-l.location).to_track_quat('-Z','Y').to_euler()
scene.render.engine='BLENDER_EEVEE';scene.render.resolution_x=900;scene.render.resolution_y=900;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.filepath=out+'/normal-probe.png';bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=out+'/probe.blend')
