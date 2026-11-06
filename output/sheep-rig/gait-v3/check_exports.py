import bpy,json
out='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/gait-v3'
r=[]
for kind,fps in [('walk',24),('run',36)]:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.scene.render.fps=fps;bpy.ops.import_scene.fbx(filepath=out+'/WoollyWanderer-'+kind+'-v3.fbx')
 a=next(o for o in bpy.data.objects if o.type=='ARMATURE');m=next(o for o in bpy.data.objects if o.type=='MESH');act=a.animation_data.action
 r.append({'kind':kind,'bones':len(a.data.bones),'vertices':len(m.data.vertices),'triangles':sum(len(p.vertices)-2 for p in m.data.polygons),'fps':fps,'range':list(act.frame_range),'action':act.name,'has_texture_images':any(i.source=='FILE' for i in bpy.data.images)})
open(out+'/export-verification.json','w').write(json.dumps(r,indent=2));print(json.dumps(r))
