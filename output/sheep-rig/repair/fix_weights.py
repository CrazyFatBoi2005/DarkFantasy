import bpy,json,math,os
from mathutils import Vector
out='/Users/1nternetdirector/Unity/DarkFantasy/output/sheep-rig/repair'
o=bpy.data.objects['char1'];a=o.find_armature();valid={b.name for b in a.data.bones if b.use_deform}
source_bones={b.name:{'head':list(b.head_local),'tail':list(b.tail_local),'matrix':[list(r) for r in b.matrix_local]} for b in a.data.bones}
source_scale=list(a.scale);orig_action=a.animation_data.action;original_action_name=orig_action.name
rest=[o.matrix_world@v.co for v in o.data.vertices];edges=[tuple(e.vertices) for e in o.data.edges];lengths=[(rest[x]-rest[y]).length for x,y in edges];neighbors=[set() for _ in rest]
for x,y in edges:neighbors[x].add(y);neighbors[y].add(x)
def weights(i):return {o.vertex_groups[g.group].name:g.weight for g in o.data.vertices[i].groups if o.vertex_groups[g.group].name in valid and g.weight>1e-8}
def normal(d):
 s=sum(d.values());return {k:v/s for k,v in d.items()} if s>1e-8 else {}
original=[weights(i) for i in range(len(rest))]
def measure():
 a.data.pose_position='POSE';samples=[];worst=[]
 for f in range(1,32):
  bpy.context.scene.frame_set(f);bpy.context.view_layer.update();d=bpy.context.evaluated_depsgraph_get();ev=o.evaluated_get(d);m=ev.to_mesh();p=[ev.matrix_world@v.co for v in m.vertices];ev.to_mesh_clear();frame_worst=0
  for i,(x,y) in enumerate(edges):
   if lengths[i]<1e-8:continue
   l=(p[x]-p[y]).length;ratio=l/lengths[i];frame_worst=max(frame_worst,ratio);worst.append({'ratio':ratio,'frame':f,'vertices':[x,y],'rest':lengths[i],'posed':l})
  samples.append({'frame':f,'max_edge_ratio':frame_worst,'finite':all(math.isfinite(c) for v in p for c in v),'bounds_size':[max(v[i] for v in p)-min(v[i] for v in p) for i in range(3)]})
 worst.sort(key=lambda x:x['ratio'],reverse=True)
 return {'samples':samples,'worst_edges':worst[:30]}
before=measure();repairs=[]
for i,w in enumerate(original):
 if w:continue
 candidates=[j for j in neighbors[i] if original[j]]
 if not candidates:raise RuntimeError('No valid connected neighbours for vertex '+str(i))
 blend={};den=0
 for j in candidates:
  factor=1/max((rest[j]-rest[i]).length,1e-8);den+=factor
  for n,v in normal(original[j]).items():blend[n]=blend.get(n,0)+factor*v
 repaired=normal(blend)
 for n,wgt in repaired.items():o.vertex_groups[n].add([i],wgt,'REPLACE')
 repairs.append({'vertex':i,'connected_donors':candidates,'new_weights':repaired})
orphans=[g.name for g in o.vertex_groups if g.name not in valid]
for name in orphans:o.vertex_groups.remove(o.vertex_groups[name])
normalized=0
for i in range(len(rest)):
 w=weights(i);total=sum(w.values())
 if abs(total-1)>1e-5:
  for n,v in normal(w).items():o.vertex_groups[n].add([i],v,'REPLACE')
  normalized+=1
bpy.context.view_layer.update();after=measure()
result={'source':bpy.data.filepath,'repaired_vertices':repairs,'removed_orphan_groups':orphans,'normalized_vertices':normalized,'remaining_unweighted':sum(not weights(i) for i in range(len(rest))),'remaining_not_normalized':sum(abs(sum(weights(i).values())-1)>.001 for i in range(len(rest))),'before':before,'after':after,'bone_placements_unchanged':all(source_bones[b.name]['head']==list(b.head_local) and source_bones[b.name]['tail']==list(b.tail_local) and source_bones[b.name]['matrix']==[list(r) for r in b.matrix_local] for b in a.data.bones),'armature_scale_unchanged':list(a.scale)==source_scale,'action_unchanged':a.animation_data.action==orig_action,'action':original_action_name}
scene=bpy.context.scene;scene.frame_start=1;scene.frame_end=31;scene.frame_set(1);a.data.pose_position='POSE'
for image in bpy.data.images:
 if image.source=='FILE' and image.has_data and not image.packed_file:image.pack()
bpy.ops.wm.save_as_mainfile(filepath=out+'/WoollyWanderer-leg-fixed.blend')
bpy.ops.object.select_all(action='DESELECT');o.select_set(True);a.select_set(True);bpy.context.view_layer.objects.active=a
bpy.ops.export_scene.fbx(filepath=out+'/WoollyWanderer-leg-fixed.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0.0,path_mode='COPY',embed_textures=True)
open(out+'/repair-report.json','w').write(json.dumps(result,indent=2))
print('REPAIR_RESULT '+json.dumps({k:v for k,v in result.items() if k not in ['before','after']}));print('BEFORE_MAX',before['worst_edges'][0]);print('AFTER_MAX',after['worst_edges'][0])
