"""Independently read and skin the saved GLB, without importing the rig producer."""
from pathlib import Path
import hashlib,json,struct
import numpy as np
from cloth_clearance import build_samples,clearance
ROOT=Path(__file__).resolve().parents[2];OUT=Path(__file__).resolve().parent
def load(path):
    b=path.read_bytes();assert struct.unpack_from('<III',b,0)==(0x46546c67,2,len(b))
    length=struct.unpack_from('<I',b,12)[0];doc=json.loads(b[20:20+length]);i=20+length
    size,tag=struct.unpack_from('<II',b,i);assert tag==0x004e4942
    binary=b[i+8:i+8+size];assert len(binary)==doc['buffers'][0]['byteLength']
    return doc,binary
def accessor(doc,binary,i):
    a=doc['accessors'][i];v=doc['bufferViews'][a['bufferView']]
    dt=np.dtype({5121:'u1',5123:'<u2',5125:'<u4',5126:'<f4'}[a['componentType']]);width={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']]
    offset=v.get('byteOffset',0)+a.get('byteOffset',0);stride=v.get('byteStride',width*dt.itemsize)
    assert offset+(a['count']-1)*stride+width*dt.itemsize<=len(binary)
    return np.ndarray((a['count'],width),dt,buffer=binary,offset=offset,strides=(stride,dt.itemsize)).copy()
def matrix(translation,rotation):
    x,y,z,w=rotation;out=np.eye(4)
    out[:3,:3]=[[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]]
    out[:3,3]=translation;return out
g,b=load(ROOT/'Assets/Game/Art/Models/FrankWalkReview/Frank_Test_Walk.glb');original,source_binary=load(ROOT/'Assets/Game/Art/Models/FrankReview/Frank.glb')
p=g['meshes'][0]['primitives'][0];s=original['meshes'][0]['primitives'][0]
preserved=[]
for name,i in s['attributes'].items():
    assert np.array_equal(accessor(g,b,p['attributes'][name]),accessor(original,source_binary,i)),name
    preserved.append(name)
assert np.array_equal(accessor(g,b,p['indices']),accessor(original,source_binary,s['indices']))
for image in original['images']:
    view=original['bufferViews'][image['bufferView']];a=view.get('byteOffset',0);assert b[a:a+view['byteLength']]==source_binary[a:a+view['byteLength']]
vertices=accessor(g,b,p['attributes']['POSITION']);origin=np.array([(vertices[:,0].min()+vertices[:,0].max())/2,vertices[:,1].min(),(vertices[:,2].min()+vertices[:,2].max())/2]);scale=2.2/np.ptp(vertices[:,1])
weights=accessor(g,b,p['attributes']['WEIGHTS_0']);joints=accessor(g,b,p['attributes']['JOINTS_0']);skin=g['skins'][0]
assert weights.shape==joints.shape and weights.shape==(len(vertices),4)
assert np.isfinite(weights).all() and (weights>=0).all() and abs(weights.sum(1)-1).max()<1e-5
assert joints.max()<len(skin['joints'])
ibm=accessor(g,b,skin['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1)
animation=g['animations'][0];parents={}
for i,n in enumerate(g['nodes']):
    for child in n.get('children',[]):assert child not in parents;parents[child]=i
channels=[]
morph_targets=np.array([accessor(g,b,t['POSITION']) for t in p.get('targets',[])])
for channel in animation['channels']:
    sampler=animation['samplers'][channel['sampler']];times=accessor(g,b,sampler['input'])[:,0];values=accessor(g,b,sampler['output'])
    if channel['target']['path']=='weights':values=values.reshape(len(times),len(morph_targets))
    assert (np.diff(times)>0).all() and np.isfinite(values).all()
    assert np.allclose(np.diff(times),1/8) and sampler['interpolation']=='STEP'
    channels.append((channel['target'],times,values))
poses=[]
for frame in range(len(channels[0][1])):
    translations=[np.array(n.get('translation',[0,0,0]),float) for n in g['nodes']];rotations=[np.array(n.get('rotation',[0,0,0,1]),float) for n in g['nodes']]
    morph=np.zeros(len(morph_targets))
    for target,times,values in channels:
        if target['path']=='weights':morph=values[frame]
        else:(rotations if target['path']=='rotation' else translations)[target['node']]=values[frame]
    world={}
    def resolve(i):
        if i not in world:world[i]=(resolve(parents[i]) if i in parents else np.eye(4))@matrix(translations[i],rotations[i])
        return world[i]
    transforms=np.array([resolve(i)@bind for i,bind in zip(skin['joints'],ibm)])
    posed_vertices=vertices+np.einsum('m,mnj->nj',morph,morph_targets) if len(morph_targets) else vertices
    v4=np.column_stack([posed_vertices,np.ones(len(vertices))]);result=np.zeros((len(vertices),4))
    for k in range(4):result+=np.einsum('nij,nj->ni',transforms[joints[:,k]],v4)*weights[:,k,None]
    poses.append((result[:,:3]-origin)*scale)
poses=np.array(poses);assert np.isfinite(poses).all()
triangles=accessor(g,b,p['indices']).reshape(-1,3)
bone_names=[g['nodes'][i]['name'] for i in skin['joints']]
samples=build_samples((vertices-origin)*scale,triangles,joints,weights,bone_names)
cloth_gaps=[{'frame':i,'front':clearance(pose,samples,1),'back':clearance(pose,samples,-1)} for i,pose in enumerate(poses)]
assert min(min(v['front'],v['back']) for v in cloth_gaps)>=.0249,cloth_gaps
loop_delta=float(np.linalg.norm(poses[0]-poses[-1],axis=1).max());assert loop_delta<1e-5
ground=float(poses[:,:,1].min());assert ground>-.001
head=next(j for j,i in enumerate(skin['joints']) if g['nodes'][i]['name']=='Head')
mask=(joints[:,0]==head)&(weights[:,0]>.9999)
assert mask.sum()>700
head_shape_error=float(abs(np.linalg.norm(poses[:,mask,:]-poses[:,mask,:].mean(1)[:,None,:],axis=2)-np.linalg.norm(poses[0,mask,:]-poses[0,mask,:].mean(0),axis=1)[None,:]).max());assert head_shape_error<1e-5
np.savez_compressed(OUT/'validated-poses.npz',poses=poses)
report={'result':'PASS','kind':'offline saved-GLB validation, not Unity','source_streams_equal':preserved+['indices','embedded image bytes'],'vertices':len(vertices),'triangles':len(accessor(g,b,p['indices']))//3,'bones':len(skin['joints']),'cloth_correctives':len(morph_targets),'animation_keyframes':len(poses),'animation_fps':8,'cycle_seconds':float(channels[0][1][-1]),'interpolation':'STEP','cloth_clearance':cloth_gaps,'loop_error_metres':loop_delta,'minimum_vertex_y':ground,'rigid_head_vertices':int(mask.sum()),'head_shape_error_metres':head_shape_error,'native_Unity_tests':'See separate editmode-tests.xml and play-validation.json; this validator checks saved GLB only'}
(OUT/'offline-validation.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
