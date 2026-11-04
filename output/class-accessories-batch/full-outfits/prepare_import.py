from pathlib import Path
import json
root=Path(__file__).parent;out=root/'import';out.mkdir(exist_ok=True)
for folder in ['belts','upper','gloves','boots','strongman-boots']:
 for p in (root/folder).glob('*.json'):
  d=json.loads(p.read_text())
  if not isinstance(d,dict) or not all(k in d for k in ['id','vertices','triangles','uv','texture','bone','slot']):continue
  d['id']=d['id'].replace('_Left','_L').replace('_Right','_R')
  d['vertices']=[dict(zip(('x','y','z'),v)) if isinstance(v,list) else v for v in d['vertices']]
  d['uv']=[dict(zip(('x','y'),v)) if isinstance(v,list) else v for v in d['uv']]
  if 'weights' in d:
   d['weights']=[{**{'boneIndex'+str(i):int(ws[i][0]) if i<len(ws) else 0 for i in range(4)},**{'weight'+str(i):float(ws[i][1]) if i<len(ws) else 0 for i in range(4)}} for ws in d['weights']]
  (out/(d['id']+'.json')).write_text(json.dumps(d))
print('Prepared',len(list(out.glob('*.json'))),'parts')
