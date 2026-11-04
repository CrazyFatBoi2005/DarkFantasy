import bpy,os,json
OUT=os.path.dirname(__file__)
m=bpy.data.objects['char1'];s=bpy.context.scene
bpy.ops.object.select_all(action='DESELECT');m.select_set(True);bpy.context.view_layer.objects.active=m
mat=m.data.materials[0];nt=mat.node_tree;bs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED');color=bs.inputs['Base Color'].links[0].from_socket
out=next(n for n in nt.nodes if n.type=='OUTPUT_MATERIAL');em=nt.nodes.new('ShaderNodeEmission');nt.links.new(color,em.inputs['Color']);nt.links.new(em.outputs[0],out.inputs['Surface'])
im=bpy.data.images.new('CursedBodyBaked2048',width=2048,height=2048,alpha=True);im.generated_color=(0,0,0,1);im.colorspace_settings.name='sRGB'
target=nt.nodes.new('ShaderNodeTexImage');target.image=im;nt.nodes.active=target
s.render.engine='CYCLES';s.cycles.samples=1;s.render.bake.margin=8;s.render.bake.use_clear=True
bpy.ops.object.bake(type='EMIT');im.filepath_raw=OUT+'/cursed-body-baked.png';im.file_format='PNG';im.save()
nt.links.new(bs.outputs[0],out.inputs['Surface']);nt.links.new(target.outputs['Color'],bs.inputs['Base Color']);nt.links.new(target.outputs['Color'],bs.inputs['Emission Color']);nt.nodes.remove(em)
s.render.engine='BLENDER_EEVEE'
from mathutils import Vector
for view,loc in [('quarter',(.55,-1.6,1)),('other',(-.65,-1.4,1))]:
 center=Vector((.05,-.44,.82));cam=s.camera;cam.location=loc;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=.65;s.render.filepath=OUT+'/baked-'+view+'.png';bpy.ops.render.render(write_still=True)
print('Baked',im.size[:],len(m.data.uv_layers),m.data.uv_layers.active.name)
