import bpy,json
from pathlib import Path
root=Path(__file__).resolve().parent.parent
out={}
for id in ['R01','R04','R06','R07']:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(root/id/'source.fbx'))
 o=next(o for o in bpy.context.scene.objects if o.type=='MESH');bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 m=o.data
 out[id]={'bounds':[(min(v.co[i] for v in m.vertices),max(v.co[i] for v in m.vertices)) for i in range(3)],'faces':[dict(i=p.index,c=list(p.center),n=list(p.normal),vs=list(p.vertices)) for p in m.polygons]}
(root/'texture-rogue'/'mesh-inspect.json').write_text(json.dumps(out,indent=2))
