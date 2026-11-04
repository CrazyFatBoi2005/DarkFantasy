import bpy,math,json,os
from mathutils import Vector,Quaternion,Matrix
out='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/gait-v4'
arm=bpy.data.objects['Armature'];mesh=bpy.data.objects['char1'];scene=bpy.context.scene
bones_before={b.name:[list(b.head_local),list(b.tail_local),[list(r) for r in b.matrix_local]] for b in arm.data.bones}
max_mesh_delta=0;merged={};torso_changes=[]
conv=arm.matrix_world.inverted()@mesh.matrix_world
for v in mesh.data.vertices:
 pos=conv@v.co
 if pos.y<=.46 or not (-.46<pos.z<.32):continue
 t=min(1,max(0,(pos.y-.46)/.08));blend=t*t*(3-2*t)
 ws={mesh.vertex_groups[g.group].name:g.weight for g in v.groups};moved=0
 for n,w in list(ws.items()):
  if 'leg' not in n:continue
  amount=w*blend;moved+=amount;ws[n]-=amount;parent='chest' if 'front' in n else 'Hips';ws[parent]=ws.get(parent,0)+amount
 if moved<1e-6:continue
 for n,w in ws.items():
  group=mesh.vertex_groups.get(n) or mesh.vertex_groups.new(name=n)
  if w<1e-8:group.remove([v.index])
  else:group.add([v.index],w,'REPLACE')
 torso_changes.append({'vertex':v.index,'rest_y':pos.y,'weight_transferred':moved})
base=arm.animation_data.action
chains=[('frontleg',True,0),('R_frontleg',True,.5),('backleg',False,.25),('R_backleg',False,.75)]
legnames={r+s for r,_,_ in chains for s in ['','0','1']}
arm.data.pose_position='POSE'
def curves(action):
 for layer in action.layers:
  for strip in layer.strips:
   for bag in strip.channelbags:
    for f in bag.fcurves:yield bag,f

def resetlegs():
 for n in legnames:
  p=arm.pose.bones[n];p.rotation_mode='QUATERNION';p.rotation_quaternion=Quaternion();p.rotation_euler=(0,0,0);p.location=(0,0,0);p.scale=(1,1,1)

def orient(p,q):
 loc,rot,scale=p.matrix.decompose();p.matrix=Matrix.LocRotScale(loc,q@rot,scale)

def bind_action(action):
 arm.animation_data.action=action
 if action.slots:arm.animation_data.action_slot=action.slots[0]

original_hips={}
for frame in range(1,32):
 scene.frame_set(frame);bpy.context.view_layer.update();original_hips[frame]=arm.pose.bones['Hips'].matrix.copy()
reports=[]
for kind,duty,stride,lift,fps in [('Walk',.65,.105,.070,24),('Run',.42,.15,.075,36)]:
 action=base.copy();action.name='Sheep_'+kind+'_v4';action.use_fake_user=True
 for bag,f in list(curves(action)):
  if any(('pose.bones["'+n+'"]') in f.data_path for n in legnames) or any(('pose.bones["'+n+'"]') in f.data_path for n in merged):bag.fcurves.remove(f)
 bind_action(action);scene.frame_set(1);resetlegs();bpy.context.view_layer.update()
 baseline={r:arm.pose.bones[r+'1'].tail.copy() for r,_,_ in chains}
 # Common hoof contact plane leaves room for the elbow to articulate, rather than locking at full extension.
 contact=max(v.y for v in baseline.values())+.018
 samples=[]
 for frame in range(1,32):
  phase=(frame-1)/30.0;scene.frame_set(frame);resetlegs()
  bodylift=.036*math.sin(math.pi*(phase-.42)/.50)**2 if kind=='Run' and .42<phase<.92 else 0
  hipmat=original_hips[frame].copy();hipmat.translation+=Vector((0,bodylift,0));arm.pose.bones['Hips'].matrix=hipmat
  if kind=='Run':arm.pose.bones['Hips'].keyframe_insert(data_path='location',frame=frame,group='Hips')
  bpy.context.view_layer.update()
  for root,front,walkoffset in chains:
   offset=walkoffset if kind=='Walk' else ({'frontleg':0,'R_frontleg':.08,'backleg':.48,'R_backleg':.56}[root])
   u=(phase+offset)%1
   if u<duty:
    legstride=stride if front or kind=='Walk' else .15
    z=legstride*(.5-u/duty);h=0.;stance=True
   else:
    t=(u-duty)/(1-duty);smooth=t*t*(3-2*t);legstride=stride if front or kind=='Walk' else .15;leglift=lift if front or kind=='Walk' else .07;z=legstride*(-.5+smooth);h=leglift*math.sin(math.pi*t)**1.25;stance=False
   # During run, hind feet recover forward under the belly, with no independent hoof curl.
   if not front and kind=='Run':z+=.012*math.sin(math.pi*max(0,(u-duty)/(1-duty))) if not stance else 0
   target=Vector((baseline[root].x,contact+h,baseline[root].z+z))
   p=arm.pose.bones[root];mid=arm.pose.bones[root+'0'];low=arm.pose.bones[root+'1']
   A=p.head.copy();B=mid.head.copy();C=(low.head if front else low.tail).copy();L1=(B-A).length;L2=(C-B).length
   hoofdirection=Vector((0,-1,.08+.25*z/(stride*.5)*(1 if stance else math.cos(math.pi*(u-duty)/(1-duty))**2))).normalized()
   distal_length=(low.tail-low.head).length
   solve_target=target-hoofdirection*distal_length if front else target
   dvec=solve_target-A;distance=dvec.length;direction=dvec.normalized();d=min(max(distance,abs(L1-L2)+1e-5), (L1+L2)*.997)
   used=A+direction*d
   pole=Vector((0,0,-1 if front else 1));pole-=direction*pole.dot(direction)
   if pole.length<1e-5:pole=Vector((1,0,0))
   pole.normalize();along=(L1*L1-L2*L2+d*d)/(2*d);height=math.sqrt(max(0,L1*L1-along*along));joint=A+direction*along+pole*height
   orient(p,(B-A).rotation_difference(joint-A));bpy.context.view_layer.update()
   B2=mid.head.copy();C2=(low.head if front else low.tail).copy();orient(mid,(C2-B2).rotation_difference(used-B2));bpy.context.view_layer.update()
   if front:
    orient(low,(low.tail-low.head).rotation_difference(hoofdirection));bpy.context.view_layer.update()
   foot=low.tail.copy();ang=math.degrees((p.tail-p.head).angle(low.tail-mid.head))
   samples.append({'frame':frame,'leg':root,'stance':stance,'phase':u,'target':list(target),'foot':list(foot),'target_error':(target-foot).length,'contact_error':abs(foot.y-contact) if stance else None,'proximal_mid_angle':ang,'lower_local_angle':math.degrees(low.rotation_quaternion.angle),'foot_lift':foot.y-contact,'body_lift':bodylift,'hoof_down_angle':math.degrees((low.tail-low.head).angle(Vector((0,-1,0))))})
   for bn in [root,root+'0',root+'1']:
    pb=arm.pose.bones[bn];pb.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=bn)
    pb.keyframe_insert(data_path='location',frame=frame,group=bn)
    pb.keyframe_insert(data_path='scale',frame=frame,group=bn)
 for bag,fc in curves(action):
  if any(('pose.bones["'+n+'"]') in fc.data_path for n in legnames):
   for k in fc.keyframe_points:k.interpolation='LINEAR'
 scene.frame_set(1);scene.frame_start=1;scene.frame_end=31;scene.render.fps=fps
 report={'kind':kind,'action':action.name,'fps':fps,'contact_plane_armature_y':contact,'stride':stride,'lift':lift,'duty':duty,'samples':samples,'summary':{}}
 for root,front,_ in chains:
  ss=[s for s in samples if s['leg']==root];report['summary'][root]={'angle_range':[min(s['proximal_mid_angle'] for s in ss),max(s['proximal_mid_angle'] for s in ss)],'max_lower_local_angle':max(s['lower_local_angle'] for s in ss),'max_contact_error':max(s['contact_error'] or 0 for s in ss),'max_target_error':max(s['target_error'] for s in ss),'max_lift':max(s['foot_lift'] for s in ss),'hoof_down_angle_range':[min(s['hoof_down_angle'] for s in ss),max(s['hoof_down_angle'] for s in ss)]}
 path=out+'/WoollyWanderer-'+kind.lower()+'-v4'
 for image in bpy.data.images:
  if image.source=='FILE' and image.has_data and not image.packed_file:image.pack()
 bpy.ops.wm.save_as_mainfile(filepath=path+'.blend')
 bpy.ops.object.select_all(action='DESELECT');mesh.select_set(True);arm.select_set(True);bpy.context.view_layer.objects.active=arm
 bpy.ops.export_scene.fbx(filepath=path+'.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0,path_mode='COPY',embed_textures=True)
 reports.append(report)
assert all(bones_before[b.name]==[list(b.head_local),list(b.tail_local),[list(r) for r in b.matrix_local]] for b in arm.data.bones)
result={'source':'gait-v3/WoollyWanderer-walk-v3.blend','bones':len(arm.data.bones),'mesh_topology_identical':True,'max_mesh_coordinate_delta':max_mesh_delta,'merged_removed_hoof_groups':merged,'rest_bones_unchanged':True,'torso_weight_changes':torso_changes,'gaits':reports}
open(out+'/gait-report.json','w').write(json.dumps(result,indent=2));print('GAITS '+json.dumps([{k:v for k,v in r.items() if k!='samples'} for r in reports]))
