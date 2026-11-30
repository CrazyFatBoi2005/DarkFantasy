import bpy,sys
from pathlib import Path
from mathutils import Vector
masters,out=(Path(x) for x in sys.argv[sys.argv.index('--')+1:]);out.mkdir(exist_ok=True)
for path in sorted(masters.glob('*.blend')):
 bpy.ops.wm.open_mainfile(filepath=str(path))
 s=bpy.context.scene
 s.render.engine='BLENDER_WORKBENCH'; s.render.resolution_percentage=100
 s.render.resolution_x=450;s.render.resolution_y=360;s.render.image_settings.file_format='PNG'
 s.display.shading.color_type='TEXTURE';s.display.shading.light='STUDIO';s.display.shading.show_shadows=True
 s.display.shading.show_specular_highlight=False;s.display.shading.show_cavity=True
 s.display.shading.cavity_type='BOTH';s.display.shading.show_object_outline=False
 s.display.shading.background_type='WORLD'
 s.world=bpy.data.worlds.new('Review Grey');s.world.color=(.09,.12,.13)
 s.view_settings.view_transform='Standard'
 m=next(o for o in bpy.data.objects if o.type=='MESH')
 mat=m.data.materials[0];mat.node_tree.nodes.active=next(x for x in mat.node_tree.nodes if x.type=='TEX_IMAGE')
 a=next(o for o in bpy.data.objects if o.type=='ARMATURE')
 cam=bpy.data.objects.new('Review', bpy.data.cameras.new('Review'));s.collection.objects.link(cam);s.camera=cam
 cam.data.type='ORTHO';cam.data.ortho_scale=2.30 if path.stem=='RustMonster' else 1.93
 for variant,angle,action,frame in [('quarter',(1.37,-2.5,1.11),'Idle',12),('side',(2.7,-.35,.83),'Walk',10),
  ('front',(.2,-2.8,.94),'IdleVariation',23),('step',(2.7,-.35,.83),'Walk',19)]:
  cam.location=angle; target=Vector((0,0,.5 if path.stem!='RustMonster' else .32));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
  a.animation_data.action=bpy.data.actions[action]
  s.frame_set(frame)
  s.render.filepath=str(out/(path.stem+'-'+variant+'.png'))
  bpy.ops.render.render(write_still=True)
