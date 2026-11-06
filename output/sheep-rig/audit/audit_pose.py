import bpy,json,os,math
from mathutils import Vector
out='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/audit'
report={'file':bpy.data.filepath,'blender':bpy.app.version_string,'scene_frame':bpy.context.scene.frame_current,'scene_range':[bpy.context.scene.frame_start,bpy.context.scene.frame_end],'armatures':[],'meshes':[],'actions':[]}
for o in bpy.data.objects:
 if o.type=='ARMATURE':
  bones=[]
  for b in o.data.bones:
   p=o.pose.bones.get(b.name)
   bones.append({'name':b.name,'parent':b.parent.name if b.parent else None,'deform':b.use_deform,'length':b.length,'head':list(b.head_local),'tail':list(b.tail_local),'pose_location':list(p.location),'pose_rotation_mode':p.rotation_mode,'pose_rotation_euler':list(p.rotation_euler),'pose_rotation_quaternion':list(p.rotation_quaternion),'pose_scale':list(p.scale),'constraints':[{'type':c.type,'name':c.name,'influence':c.influence} for c in p.constraints]})
  ad=o.animation_data
  report['armatures'].append({'name':o.name,'location':list(o.location),'rotation':list(o.rotation_euler),'scale':list(o.scale),'pose_position':o.data.pose_position,'bones':bones,'active_action':ad.action.name if ad and ad.action else None,'nla':[{'name':t.name,'mute':t.mute,'strips':[{'action':s.action.name if s.action else None,'frames':[s.frame_start,s.frame_end],'influence':s.influence} for s in t.strips]} for t in ad.nla_tracks] if ad else []})
 if o.type=='MESH':
  arm=o.find_armature(); names=set(arm.data.bones.keys()) if arm else set();weight_by_group={g.name:{'vertices':0,'sum':0.,'max':0.} for g in o.vertex_groups};unweighted=0;badnormal=0;totals=[]
  for v in o.data.vertices:
   total=0
   for g in v.groups:
    name=o.vertex_groups[g.group].name
    d=weight_by_group[name];d['vertices']+=int(g.weight>1e-6);d['sum']+=g.weight;d['max']=max(d['max'],g.weight)
    if name in names and arm.data.bones[name].use_deform:total+=g.weight
   totals.append(total)
   if total<1e-6:unweighted+=1
   elif abs(total-1)>.01:badnormal+=1
  report['meshes'].append({'name':o.name,'vertices':len(o.data.vertices),'polygons':len(o.data.polygons),'triangles':sum(len(p.vertices)-2 for p in o.data.polygons),'scale':list(o.scale),'rotation':list(o.rotation_euler),'armature':arm.name if arm else None,'modifiers':[{'name':m.name,'type':m.type,'viewport':m.show_viewport,'render':m.show_render,'target':m.object.name if m.type=='ARMATURE' and m.object else None} for m in o.modifiers],'unweighted':unweighted,'not_normalized':badnormal,'weight_range':[min(totals,default=0),max(totals,default=0)],'groups':weight_by_group,'orphan_groups':[g.name for g in o.vertex_groups if g.name not in names]})
for a in bpy.data.actions:
 report['actions'].append({'name':a.name,'frame_range':list(a.frame_range),'slots':[s.identifier for s in a.slots] if hasattr(a,'slots') else [],'users':a.users})
scene=bpy.context.scene
for o in bpy.data.objects:
 if o.type=='ARMATURE':o.data.pose_position='POSE'
frames=sorted(set([scene.frame_current,scene.frame_start,scene.frame_end]+[int(a.frame_range[i]) for a in bpy.data.actions for i in (0,1)]))
if bpy.data.actions:frames=list(range(int(min(a.frame_range[0] for a in bpy.data.actions)),int(max(a.frame_range[1] for a in bpy.data.actions))+1))
else:frames=sorted(set(frames+list(range(scene.frame_start,scene.frame_end+1,max(1,(scene.frame_end-scene.frame_start)//40)))))
measurements=[]
for f in frames:
 scene.frame_set(f);deps=bpy.context.evaluated_depsgraph_get()
 for o in bpy.data.objects:
  if o.type!='MESH':continue
  e=o.evaluated_get(deps);m=e.to_mesh();verts=[e.matrix_world@v.co for v in m.vertices];e.to_mesh_clear()
  if not verts:continue
  mn=[min(v[i] for v in verts) for i in range(3)];mx=[max(v[i] for v in verts) for i in range(3)];size=[mx[i]-mn[i] for i in range(3)]
  measurements.append({'frame':f,'mesh':o.name,'min':mn,'max':mx,'size':size,'finite':all(math.isfinite(c) for v in verts for c in v)})
report['deformation_samples']=measurements
with open(out+'/corrected-rig-pose-audit.json','w') as f:json.dump(report,f,indent=2)
print('AUDIT_SUMMARY '+json.dumps({k:report[k] for k in ['scene_frame','scene_range','actions','meshes']}))
print('ARMATURES '+json.dumps([{k:v for k,v in a.items() if k!='bones'}|{'bone_count':len(a['bones'])} for a in report['armatures']]))
print('BOUNDS '+json.dumps(measurements[::max(1,len(measurements)//4)]))
