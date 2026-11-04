import bpy,json,math
from pathlib import Path
root=Path('/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig')
reports={}
for filename in ['WoollyWanderer-corrected-review.blend','WoollyWanderer-bones-v3-snapshot.blend']:
 bpy.ops.wm.open_mainfile(filepath=str(root/filename))
 arm=next(o for o in bpy.data.objects if o.type=='ARMATURE')
 bones={}
 for b in arm.data.bones:
  mat=b.matrix_local.to_3x3()
  bones[b.name]={'parent':b.parent.name if b.parent else None,'connected':b.use_connect,'head':list(b.head_local),'tail':list(b.tail_local),'length':b.length,'axes':[list(mat.col[i]) for i in range(3)],'world_axes':[list((arm.matrix_world.to_3x3()@mat.col[i]).normalized()) for i in range(3)]}
 reports[filename]={'bones':bones,'matrix_world':[list(r) for r in arm.matrix_world], 'pose_position':arm.data.pose_position,'active_action':arm.animation_data.action.name if arm.animation_data and arm.animation_data.action else None}
a,b=[reports[x] for x in reports]
diffs=[]
from mathutils import Vector
for name,v in b['bones'].items():
 old=a['bones'].get(name)
 if not old: diffs.append({'name':name,'new':True});continue
 shift=max((Vector(v['head'])-Vector(old['head'])).length,(Vector(v['tail'])-Vector(old['tail'])).length)
 angles=[math.degrees(Vector(x).angle(Vector(y))) for x,y in zip(v['axes'],old['axes'])]
 if shift>1e-5 or max(angles)>0.01 or v['parent']!=old['parent']:
  diffs.append({'name':name,'shift':shift,'axis_angles':angles,'old':old,'new':v})
(root/'gait-v3/reviewer/rest-comparison.json').write_text(json.dumps({'files':reports,'diffs':diffs},indent=2))
print('DIFFS',json.dumps(diffs))
print('ALL_BONES',json.dumps(b))
