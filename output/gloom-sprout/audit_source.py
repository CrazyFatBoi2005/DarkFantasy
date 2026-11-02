import bpy,json,os,sys
from pathlib import Path
src=Path('/Users/1nternetdirector/Downloads/Meshy_AI_Gloom_Sprout_biped')
reports=[]
for f in sorted(src.glob('*.fbx')):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.fbx(filepath=str(f))
 rigs=[o for o in bpy.data.objects if o.type=='ARMATURE'];meshes=[o for o in bpy.data.objects if o.type=='MESH']
 rec={'file':f.name,'meshes':[],'rigs':[],'actions':[]}
 for m in meshes:
  m.data.calc_loop_triangles()
  points=[m.matrix_world@v.co for v in m.data.vertices]
  rec['meshes'].append({'name':m.name,'vertices':len(m.data.vertices),'triangles':len(m.data.loop_triangles),'min':[min(v[i] for v in points) for i in range(3)],'max':[max(v[i] for v in points) for i in range(3)],'groups':[g.name for g in m.vertex_groups],'unweighted':sum(not v.groups for v in m.data.vertices),'materials':[x.name if x else None for x in m.data.materials]})
 for r in rigs:
  rec['rigs'].append({'name':r.name,'bones':[{ 'name':b.name,'parent':b.parent.name if b.parent else None,'head':list(r.matrix_world@b.head_local),'tail':list(r.matrix_world@b.tail_local)} for b in r.data.bones]})
 for a in bpy.data.actions:rec['actions'].append({'name':a.name,'frame_range':list(a.frame_range),'fps':bpy.context.scene.render.fps})
 reports.append(rec)
 print('AUDIT',f.name,[(m['vertices'],m['triangles']) for m in rec['meshes']],rec['actions'],flush=True)
Path('output/gloom-sprout/audit.json').write_text(json.dumps(reports,indent=2))
