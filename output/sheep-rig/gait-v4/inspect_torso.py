import bpy,json
m=bpy.data.objects['char1'];a=m.find_armature();conv=a.matrix_world.inverted()@m.matrix_world
rows=[]
for v in m.data.vertices:
 p=conv@v.co
 if p.y<.50 or not (-.35<p.z<.27):continue
 ws={m.vertex_groups[g.group].name:g.weight for g in v.groups};leg=sum(w for n,w in ws.items() if 'leg' in n)
 if leg>.03:rows.append({'v':v.index,'p':list(p),'limb_weight':leg,'weights':ws})
rows.sort(key=lambda x:-x['limb_weight']);print('TORSO',json.dumps({'count':len(rows),'examples':rows[:10]}))
