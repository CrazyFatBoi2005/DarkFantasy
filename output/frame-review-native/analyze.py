import csv,math
from pathlib import Path
root=Path(__file__).parent
edges=[('Hips','Spine'),('Spine','Chest'),('Chest','Head'),('Chest','LeftUpperArm'),('LeftUpperArm','LeftLowerArm'),('LeftLowerArm','LeftHand'),('Chest','RightUpperArm'),('RightUpperArm','RightLowerArm'),('RightLowerArm','RightHand'),('Hips','LeftUpperLeg'),('LeftUpperLeg','LeftLowerLeg'),('LeftLowerLeg','LeftFoot'),('Hips','RightUpperLeg'),('RightUpperLeg','RightLowerLeg'),('RightLowerLeg','RightFoot')]
reports=[]
def angle(a,b):
 qa=[float(a[k]) for k in ['qx','qy','qz','qw']];qb=[float(b[k]) for k in ['qx','qy','qz','qw']];dot=abs(sum(x*y for x,y in zip(qa,qb)))/math.sqrt(sum(x*x for x in qa)*sum(x*x for x in qb));return math.degrees(2*math.acos(min(1,dot)))
for name in ['Walking','Running']:
 rows=list(csv.DictReader((root/'probe'/f'{name}-frames.csv').open()));frames={}
 for x in rows:frames.setdefault(int(x['frame']),{})[x['bone']]=x
 jumps=[]
 for f in sorted(frames)[1:]:
  for b,x in frames[f].items():
   a=angle(frames[f-1][b],x)
   if a>45:jumps.append((f,b,round(a,3)))
 reports.append(f'{name}: >45deg adjacent local-rotation jumps: {jumps}')
 indices=[round(i*(max(frames)-1)/11) for i in range(12)]
 svg=['<svg xmlns="http://www.w3.org/2000/svg" width="1440" height="700" viewBox="0 0 1440 700">','<rect width="1440" height="700" fill="#111820"/>',f'<text x="20" y="28" fill="white" font-family="sans-serif" font-size="20">{name}: actual 60Hz humanoid pose frames — side projection</text>']
 for i,f in enumerate(indices):
  ox=(i%6)*240;oy=(i//6)*320+50
  svg.append(f'<text x="{ox+12}" y="{oy+20}" fill="white" font-family="sans-serif" font-size="14">frame {f} / {float(frames[f]["Hips"]["time"]):.3f}s</text>')
  for a,b in edges:
   p,q=frames[f][a],frames[f][b];x1=ox+120+float(p['z'])*160;x2=ox+120+float(q['z'])*160;y1=oy+285-float(p['y'])*150;y2=oy+285-float(q['y'])*150
   color='#f3ab65' if 'Arm' in a or 'Arm' in b or 'Hand' in b else '#7cbde3'
   svg.append(f'<line x1="{x1:.2f}" y1="{y1:.2f}" x2="{x2:.2f}" y2="{y2:.2f}" stroke="{color}" stroke-width="3"/>')
 svg.append('</svg>');(root/f'{name.lower()}-contact-sheet.svg').write_text('\n'.join(svg))
 # Hybrid wrist continuity, old local filter baseline.
 path=root/'probe'/f'{name}-hybrid.csv'
 if path.exists():
  h={}
  for x in csv.DictReader(path.open()):h.setdefault(int(x['frame']),{})[x['bone']]=x
  for bone in ['LeftHand','RightHand']:
   ds=[]
   for f in sorted(h)[1:]:ds.append(math.sqrt(sum((float(h[f][bone][k])-float(h[f-1][bone][k]))**2 for k in ['x','y','z'])))
   reports.append(f'{name} old hybrid {bone} maximum adjacent world displacement={max(ds):.5f}m')
(root/'analysis.txt').write_text('\n'.join(reports)+'\n');print('\n'.join(reports))
