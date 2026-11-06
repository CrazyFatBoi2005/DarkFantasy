import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/repair/WoollyWanderer-leg-fixed.fbx')
p='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/audit/audit_pose.py'
s=open(p).read().replace("out+'/corrected-rig-pose-audit.json'","'/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/repair/fixed-export-audit.json'")
exec(compile(s,p,'exec'))
