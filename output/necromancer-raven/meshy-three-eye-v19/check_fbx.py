"""Reimport the budget FBX to verify triangles, UVs and its embedded texture."""
from pathlib import Path
import bpy, json
ROOT=Path(__file__).resolve().parent/'budget-1000'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(ROOT/'Raven_ThreeEye_PSX_1000.fbx'))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
triangles=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in meshes)
images=[{'name':i.name,'size':list(i.size),'packed':bool(i.packed_file)} for i in bpy.data.images if i.size[0]>1]
assert triangles==998,triangles
assert meshes and all(len(o.data.uv_layers)>0 for o in meshes)
assert any(i['size']==[2048,2048] for i in images),images
result={'mesh_objects':len(meshes),'triangles_after_reimport':triangles,'uvs_present':True,'images':images,'passed':True,'scope':'FBX structure and texture round-trip, not native Unity or animation.'}
(ROOT/'fbx-check.json').write_text(json.dumps(result,indent=2)+'\n')
print('FBX_CHECK '+json.dumps(result),flush=True)
