import bpy,json
from pathlib import Path
out=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/class-accessories-batch/full-outfits/gloves')
base=out.parents[1]/'meshy'
sources={'S06_L':base/'S06/textured/S06-left.fbx','S06_R':base/'S06/textured/S06-right.fbx','M06_L':base/'M06/textured/M06_Left.fbx','M06_R':base/'M06/textured/M06_Right.fbx','K06_L':base/'K06/textured/K06_L_Textured.fbx','K06_R':base/'K06/textured/K06_R_Textured.fbx','R07_L':base/'R07/regenerated-v2/textured/R07_L_Textured.fbx','R07_R':base/'R07/regenerated-v2/textured/R07_R_Textured.fbx'}
for name,path in sources.items():
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(path))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
 o=meshes[0];pts=[tuple(o.matrix_world@v.co) for v in o.data.vertices]
 data={'path':str(path),'vertices':pts,'faces':[list(p.vertices) for p in o.data.polygons],'bounds':[[min(p[i] for p in pts),max(p[i] for p in pts)] for i in range(3)]}
 (out/(name+'_source.json')).write_text(json.dumps(data));print(name,len(pts),data['bounds'])
