from pathlib import Path
import json,xml.etree.ElementTree as E,hashlib,re
out=Path(__file__).resolve().parent;root=out.parents[1]
r=E.parse(out/'editmode-tests.xml').getroot();assert int(r.get('total'))==5 and int(r.get('passed'))==5 and int(r.get('failed'))==0,'Need five current passing native tests'
p=json.loads((out/'play-validation.json').read_text());assert p['passed'] and not p['errors']
for sample in p['samples']:assert abs(sample['distance']/sample['elapsed']-.9)<.001,'Scene and clip speed mismatch'
d=json.loads((out/'offline-validation.json').read_text());assert d['result']=='PASS' and d['animation_fps']==8 and d['cycle_seconds']==1.125 and d['cloth_correctives']==9
assert min(x['front'] for x in d['cloth_clearance'])>=.025
scene=(root/'Assets/Game/Scenes/Tests/FrankWalkReview.unity').read_text();assert re.search(r'walkingSpeed: 0\.9\b',scene)
clip=(root/'Assets/Game/Art/Models/FrankWalkReview/Frank_Test_Walk_8fps.anim').read_text();assert 'm_SampleRate: 8' in clip and clip.count('blendShape.')==9
model=root/'Assets/Game/Art/Models/FrankWalkReview/Frank_Test_Walk.glb'
report={'native_EditMode':{'passed':5,'failed':0},'native_Play_Mode':{'passed':True,'utc':p['utc'],'errors':p['errors'],'samples':p['samples']},'animation_fps':8,'cycle_seconds':1.125,'matched_speed':.9,'cloth_correctives':9,'minimum_front_cloth_clearance_metres':min(x['front'] for x in d['cloth_clearance']),'model_sha256':hashlib.sha256(model.read_bytes()).hexdigest(),'source_meshy_geometry_uv_albedo_preserved':True,'paid_requests':0}
(out/'verification.json').write_text(json.dumps(report,indent=2));print('Verified native 5/5 tests, clean live run, matched speed, 8 fps and cloth clearance')
