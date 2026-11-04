import bpy,json
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='/Users/1nternetdirector/Downloads/Meshy_AI_Low_Poly_Teeth_Study_20261104_generate.fbx')
for o in list(bpy.context.scene.objects):
 if o.type!='MESH':continue
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.separate(type='LOOSE');bpy.ops.object.mode_set(mode='OBJECT')
print('TEETH_REPORT',json.dumps([{'name':o.name,'verts':len(o.data.vertices),'faces':len(o.data.polygons),'dimensions':list(o.dimensions),'center':[sum((o.matrix_world@v.co)[i] for v in o.data.vertices)/len(o.data.vertices) for i in range(3)]} for o in bpy.context.scene.objects if o.type=='MESH']))
bpy.ops.wm.save_as_mainfile(filepath='/Users/1nternetdirector/Unity/DarkFantasy/output/teeth-models/v1/inspection.blend')
