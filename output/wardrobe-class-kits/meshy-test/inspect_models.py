import bpy,json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parent
report=[]
for id in ['S05','M01','R04']:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.fbx(filepath=str(root/(id+'.fbx')))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
 points=[o.matrix_world@Vector(v) for o in meshes for v in o.bound_box]
 lo=Vector(tuple(min(v[i] for v in points) for i in range(3)));hi=Vector(tuple(max(v[i] for v in points) for i in range(3)))
 center=(lo+hi)/2;extent=max(hi-lo)
 triangles=0
 for o in meshes:
  o.data.calc_loop_triangles();triangles+=len(o.data.loop_triangles)
  mat=bpy.data.materials.new('Neutral clay');mat.diffuse_color=(.32,.38,.43,1);mat.use_nodes=True;mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.32,.38,.43,1);mat.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=1;o.data.materials.clear();o.data.materials.append(mat)
 report.append({'id':id,'triangles':triangles,'vertices':sum(len(o.data.vertices) for o in meshes),'mesh_objects':len(meshes),'dimensions':list(hi-lo)})
 s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=12
 s.world=bpy.data.worlds.new('World');s.world.color=(.2,.2,.2)
 s.render.resolution_x=640;s.render.resolution_y=640;s.render.resolution_percentage=100
 s.view_settings.view_transform='Standard';s.render.image_settings.file_format='PNG'
 for d,power in [((-2,-3,4),400),((3,-1,2),160)]:
  bpy.ops.object.light_add(type='AREA',location=center+Vector(d)*extent)
  o=bpy.context.object;o.data.energy=power*extent*extent;o.data.size=extent*3;o.rotation_euler=(center-o.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();cam=bpy.context.object;s.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=extent*1.5
 cam.location=center+Vector((2,-4,2))*extent;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler()
 s.render.filepath=str(root/(id+'-preview.png'));bpy.ops.render.render(write_still=True)
(root/'inspection.json').write_text(json.dumps(report,indent=2)+'\n')
