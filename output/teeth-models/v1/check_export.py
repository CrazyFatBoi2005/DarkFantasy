import bpy,json
from pathlib import Path
p=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/teeth-models/v1')
expected=[124,130,120,112,128];results=[]
for i,n in enumerate(expected,1):
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(p/('Tooth_%02d.fbx'%i)))
 objs=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert len(objs)==1
 o=objs[0];o.data.calc_loop_triangles();assert len(o.data.loop_triangles)==n;assert len(o.data.uv_layers)==1
 mats=o.data.materials;assert len(mats)==1
 nodes=[n for n in mats[0].node_tree.nodes if n.type=='TEX_IMAGE' and n.image];assert nodes and nodes[0].image.size[0]==256
 results.append({'file':'Tooth_%02d.fbx'%i,'triangles':n,'uv':True,'texture256':True})
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(p/'Teeth_All_Separated.fbx'))
objs=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert len(objs)==5
for o in objs:o.data.calc_loop_triangles()
assert sum(len(o.data.loop_triangles) for o in objs)==sum(expected)
(p/'export-validation.json').write_text(json.dumps(results,indent=2));print('PASS: 5 individual FBXs and 5 objects in combined FBX, total 614 triangles, UV and embedded texture checked')
