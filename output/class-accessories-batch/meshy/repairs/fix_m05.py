import bpy,json
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
helpers=(ROOT/'texture-mage/texture_mage.py').read_text().split('records=[]')[0]
exec(helpers,globals());ROOT=Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(ROOT/'M05/textured/M05_Main.fbx'))
objects=[o for o in bpy.context.scene.objects if o.type=='MESH'];out=ROOT/'M05/repaired-v1';out.mkdir(exist_ok=True)
changed=0
for o in objects:
 parts=connected(o.data);inv=o.matrix_world.inverted()
 for v in o.data.vertices:
  if parts[v.index] in [21,9]:
   p=o.matrix_world@v.co;p.x=.21+(p.x-.21)*1.09;p.y=.02+(p.y-.02)*1.09;v.co=inv@p;changed+=1
 for m in o.data.materials:
  for n in m.node_tree.nodes:
   if n.type=='TEX_IMAGE' and n.image:n.image.filepath_raw=str(out/'M05_Diffuse256.png');n.image.save()
render(objects,out,'Main')
bpy.ops.object.select_all(action='DESELECT')
for o in objects:o.select_set(True)
fbx=out/'M05_Repaired.fbx';bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},path_mode='COPY',embed_textures=True)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'M05_Repaired.blend'))
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(fbx));objs=[o for o in bpy.context.scene.objects if o.type=='MESH'];n=0
for o in objs:o.data.calc_loop_triangles();n+=len(o.data.loop_triangles)
assert n==158 and all(o.data.uv_layers for o in objs)
(out/'validation.json').write_text(json.dumps(dict(triangles=n,uv=True,changed_vertices=changed,method='strap and buckle clearance increased by 9% in horizontal plane; boot body preserved'),indent=2))
