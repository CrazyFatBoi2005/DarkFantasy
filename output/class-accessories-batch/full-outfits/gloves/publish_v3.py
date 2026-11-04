import json,pathlib,math,shutil
r=pathlib.Path('output/class-accessories-batch/full-outfits/gloves');p=r/'v3';b=json.load(open(r.parent/'body.json'));bn={a['name']:a['position'] for a in b['bones']};manifest=json.load(open(p/'manifest.json'));checks=[]
def sub(a,b):return [x-y for x,y in zip(a,b)]
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def cross(a,b):return [a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]
for e in manifest:
 d=json.load(open(e['json']));v=d['vertices'];t=[d['triangles'][i:i+3] for i in range(0,len(d['triangles']),3)];side='Left' if d['id'].endswith('L') else 'Right';h=bn['mixamorig:'+side+'Hand'];a=sub(bn['mixamorig:'+side+'HandMiddle1'],h);length=math.sqrt(dot(a,a));a=[x/length for x in a];score=0
 for f in t[:e['retained_source_triangles']]:
  q=[v[i] for i in f];c=[sum(row[k] for row in q)/3 for k in range(3)];ch=sub(c,h);rad=sub(ch,[x*dot(ch,a) for x in a]);score+=dot(cross(sub(q[1],q[0]),sub(q[2],q[0])),rad)
 if score<0:
  for f in t[:e['retained_source_triangles']]:f[1],f[2]=f[2],f[1]
 d['triangles']=[i for f in t for i in f];d['notes']='Local distal palm/finger/webbing repair over native hand, 4.5mm shell; original Meshy cuff/proximal palm retained. Patch UV uses per-face source color samples to avoid atlas-seam streaks; fine finger texture details simplified. Explicit weights index body.json bones. Static front/back checks; animation validation required.'
 pathlib.Path(e['json']).write_text(json.dumps(d));shutil.copy2(d['texture'],r/pathlib.Path(d['texture']).name);d['texture']=str((r/pathlib.Path(d['texture']).name).resolve());(r/(d['id']+'.json')).write_text(json.dumps(d));e['json']=str((r/(d['id']+'.json')).resolve());e['texture']=d['texture'];checks.append({'id':d['id'],'triangles':len(t),'vertices':len(v),'finite':all(math.isfinite(x) for row in v for x in row),'weights_valid':all(abs(sum(w for bi,w in ws)-1)<.001 and all(0<=bi<len(b['bones']) for bi,w in ws) for ws in d['weights']),'source_winding_corrected':score<0})
(r/'manifest.json').write_text(json.dumps(manifest,indent=2));(p/'validation.json').write_text(json.dumps(checks,indent=2));print(json.dumps(checks))
