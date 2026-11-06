import bpy,json,math,bmesh
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1]
results=[]
for source in sorted(root.glob('M05/regenerated-v2/source.fbx')):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.fbx(filepath=str(source))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
 record={'id':source.parent.parent.name,'meshes':len(meshes),'triangles':0,'vertices':0,'uv_layers':[]}
 record["boundary_edges"]=0;record["nonmanifold_edges"]=0
 points=[]
 for o in meshes:
  o.data.calc_loop_triangles();record['triangles']+=len(o.data.loop_triangles);record['vertices']+=len(o.data.vertices);record['uv_layers'].append(len(o.data.uv_layers))
  bm=bmesh.new();bm.from_mesh(o.data);record["boundary_edges"]+=sum(e.is_boundary for e in bm.edges);record["nonmanifold_edges"]+=sum(not e.is_manifold for e in bm.edges);bm.free()
  points.extend(o.matrix_world@v.co for v in o.data.vertices)
 low=Vector([min(v[i] for v in points) for i in range(3)]);high=Vector([max(v[i] for v in points) for i in range(3)])
 center=(low+high)*.5;size=max(high-low)
 record['source_dimensions']=list(high-low)
 # Normalize only review scene, preserving source FBX and relative object transforms.
 for o in meshes:
  m=o.matrix_world.copy();o.parent=None;o.matrix_world=m
  o.location=(o.location-center)/size;o.scale/=size
  o.color=(.62,.65,.67,1)
 scene=bpy.context.scene;scene.render.engine='BLENDER_WORKBENCH'
 scene.render.resolution_x=640;scene.render.resolution_y=640;scene.render.resolution_percentage=100
 scene.display.shading.light='STUDIO';scene.display.shading.color_type='OBJECT'
 scene.display.shading.show_shadows=True;scene.display.shading.show_cavity=True;scene.display.shading.cavity_type='BOTH'
 scene.display.shading.background_type='WORLD';scene.world=bpy.data.worlds.new('ReviewWorld');scene.world.color=(.12,.12,.12)
 camdata=bpy.data.cameras.new('ReviewCamera');cam=bpy.data.objects.new('ReviewCamera',camdata);scene.collection.objects.link(cam);scene.camera=cam
 camdata.type='ORTHO';camdata.ortho_scale=1.5;camdata.clip_start=.001
 for label,pos in [('front',(2,-4,2)),('back',(-2,4,2)),('top',(0,-.5,4)),('bottom',(0,.5,-4))]:
  cam.location=pos;cam.rotation_euler=(-cam.location).to_track_quat('-Z','Y').to_euler()
  scene.render.filepath=str(source.parent/(label+'.png'));bpy.ops.render.render(write_still=True)
 results.append(record)
 (root/'repairs/m05-regeneration-review.json').write_text(json.dumps(results,indent=2))
 print('REVIEW',record['id'],record['triangles'],flush=True)
