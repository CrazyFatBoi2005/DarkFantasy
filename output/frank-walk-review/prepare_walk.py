"""Add a local diagnostic rig and a looping IK walk; keep Meshy surface streams intact."""
from pathlib import Path
import copy, hashlib, json, math, struct
import numpy as np
from cloth_clearance import build_samples,clearance,correction

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(__file__).resolve().parent
ASSET = ROOT / 'Assets/Game/Art/Models/FrankWalkReview'
SOURCE = ROOT / 'Assets/Game/Art/Models/FrankReview/Frank.glb'
ANIMATION_FPS = 8
HEIGHT, DURATION, SPEED, STANCE, LIFT = 2.2, 9 / ANIMATION_FPS, .9, .60, .12
raw = SOURCE.read_bytes()
n = struct.unpack_from('<I', raw, 12)[0]
g = json.loads(raw[20:20+n])
base = 20+n
binary = bytearray(raw[base+8:base+8+struct.unpack_from('<I', raw, base)[0]])
primitive = g['meshes'][0]['primitives'][0]

def read_accessor(i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]
    dtype = {5126:'<f4', 5125:'<u4', 5123:'<u2'}[a['componentType']]
    width = {'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']]
    return np.frombuffer(binary, dtype=dtype, count=a['count']*width,
        offset=v.get('byteOffset',0)+a.get('byteOffset',0)).reshape(-1,width).copy()

positions = read_accessor(primitive['attributes']['POSITION'])
indices = read_accessor(primitive['indices']).reshape(-1,3)
minimum, maximum = positions.min(0), positions.max(0)
origin = np.array([(minimum[0]+maximum[0])/2, minimum[1], (minimum[2]+maximum[2])/2])
scale = HEIGHT/(maximum[1]-minimum[1])
points = (positions-origin)*scale
# Below the waist the coat is disconnected from the legs. Follow that topology,
# rather than assigning nearby apron vertices to a moving knee.
unique, weld = np.unique(np.round(points,5),axis=0,return_inverse=True)
components = list(range(len(unique)))
def find(v):
    while components[v]!=v:
        components[v]=components[components[v]];v=components[v]
    return v
for tri in weld[indices]:
    for a,b in [(tri[0],tri[1]),(tri[1],tri[2]),(tri[2],tri[0])]:
        if unique[a,1]<.98 and unique[b,1]<.98:components[find(a)]=find(b)
labels=np.array([find(v) for v in weld]);coat_mask=np.zeros(len(points),dtype=bool)
for label in np.unique(labels[points[:,1]<.98]):
    mask=(labels==label)&(points[:,1]<.98);part=points[mask]
    if part[:,1].min()>.5 and np.ptp(part[:,0])>.8:coat_mask|=mask
names, parents, rest = [], [], []

def bone(name, parent, position):
    names.append(name); parents.append(names.index(parent) if parent else -1); rest.append(position)

bone('Hips',None,(0,1.06,-.015))
bone('Spine','Hips',(0,1.25,-.025))
bone('Chest','Spine',(0,1.50,-.025))
bone('Neck','Chest',(0,1.71,-.01))
bone('Head','Neck',(0,1.84,-.015))
for side,sign in [('Left',-1),('Right',1)]:
    bone(side+'UpperArm','Chest',(sign*.415,1.54,0))
    bone(side+'LowerArm',side+'UpperArm',(sign*.595,1.27,.005))
    bone(side+'Hand',side+'LowerArm',(sign*.718,1.075,.012))
    bone(side+'UpperLeg','Hips',(sign*.23,1.00,-.005))
    bone(side+'LowerLeg',side+'UpperLeg',(sign*.245,.55,.025))
    bone(side+'Foot',side+'LowerLeg',(sign*.25,.14,-.015))
    bone(side+'Toes',side+'Foot',(sign*.25,.075,.18))
for name,p in [('CoatFront',(0,1.02,.22)),('CoatBack',(0,1.02,-.22)),('CoatLeft',(-.36,1.02,0)),('CoatRight',(.36,1.02,0))]:
    bone(name,'Hips',p)
rest=np.array(rest,dtype=float)
idx={n:i for i,n in enumerate(names)}

def smooth(a,b,x):
    v=np.clip((x-a)/(b-a),0,1); return v*v*(3-2*v)
def mix(a,b,t):
    out={k:v*(1-t) for k,v in a.items()}
    for k,v in b.items():out[k]=out.get(k,0)+v*t
    return out
def segment_distance(p,a,b):
    d=b-a;t=np.clip(np.dot(p-a,d)/np.dot(d,d),0,1);return np.linalg.norm(p-a-t*d)
def limb_weights(p,side,kind):
    seq=[side+k for k in (('UpperArm','LowerArm','Hand') if kind=='arm' else ('UpperLeg','LowerLeg','Foot'))]
    ds=[]
    for k,name in enumerate(seq):
        a=rest[idx[name]]
        if k<2:b=rest[idx[seq[k+1]]]
        else:b=a+np.array([0,-.09,.02] if kind=='arm' else [0,-.05,.19])
        ds.append(segment_distance(p,a,b))
    # Two adjacent envelopes keep the original coarse joints readable.
    order=np.argsort(ds)[:2];w=1/(np.array(ds)[order]+.015)**6;w/=w.sum()
    return {seq[k]:float(v) for k,v in zip(order,w)}

def weights_at(p,is_coat=False):
    x,y,z=p; ax=abs(x);side='Left' if x<0 else 'Right'
    if y>=1.93 or (y>=1.785 and ax<.25):return {'Head':1.}
    if y>=1.70 and ax<.20:
        return mix({'Neck':1.},{'Head':1.},float(smooth(1.70,1.785,y)))
    torso=mix({'Hips':1.},{'Spine':1.},float(smooth(1.13,1.36,y)))
    torso=mix(torso,{'Chest':1.},float(smooth(1.35,1.57,y)))
    if y>.80 and y<1.69:
        threshold=float(np.interp(y,[.8,1.12,1.4,1.62,1.69],[.51,.48,.40,.38,.35]))
        a=float(smooth(threshold,threshold+.075,ax))
        if a>0:return mix(torso,limb_weights(p,side,'arm'),a)
    if y<.95:
        if is_coat:
            panel=mix({'CoatBack':1.},{'CoatFront':1.},float(smooth(-.16,.16,z)))
            return mix(panel,{'Hips':1.},float(smooth(.66,1.03,y)))
        if y>.86 and ax<.48 and abs(z)>.15:return {'Hips':1.}
        leg=mix({side+'LowerLeg':1.},{side+'UpperLeg':1.},float(smooth(.44,.64,y)))
        leg=mix({side+'Foot':1.},leg,float(smooth(.10,.33,y)))
        pelvis_weight=max(float(smooth(.72,.95,y)),float(smooth(.64,.85,y)*(1-smooth(.04,.14,ax))))
        return mix(leg,{'Hips':1.},pelvis_weight)
    return torso

joints=np.zeros((len(points),4),dtype='<u2');weights=np.zeros((len(points),4),dtype='<f4')
for i,p in enumerate(points):
    w=sorted(weights_at(p,bool(coat_mask[i])).items(),key=lambda kv:-kv[1])[:4];total=sum(v for k,v in w)
    for k,(name,value) in enumerate(w):joints[i,k]=idx[name];weights[i,k]=value/total

def norm(v):return v/max(np.linalg.norm(v),1e-12)
def qmul(a,b):
    x,y,z,w=a; X,Y,Z,W=b
    return np.array([w*X+x*W+y*Z-z*Y,w*Y-x*Z+y*W+z*X,w*Z+x*Y-y*X+z*W,w*W-x*X-y*Y-z*Z])
def inv(q):return q*np.array([-1,-1,-1,1])
def from_to(a,b):
    a,b=norm(a),norm(b);d=np.clip(np.dot(a,b),-1,1)
    if d < -.99999:
        axis=norm(np.cross(a,[1,0,0] if abs(a[0])<.9 else [0,1,0]));return np.r_[axis,0.]
    return norm(np.r_[np.cross(a,b),1+d])
def rotate(q,v):return qmul(qmul(q,np.r_[v,0.]),inv(q))[:3]
def euler_x(a):return np.array([math.sin(a/2),0,0,math.cos(a/2)])
def ik(a,b,c,target,pole):
    upper,lower=np.linalg.norm(b-a),np.linalg.norm(c-b)
    direction=norm(target-a);d=np.clip(np.linalg.norm(target-a),abs(upper-lower)+1e-5,upper+lower-1e-5)
    projection=np.clip((upper*upper+d*d-lower*lower)/(2*d),-upper,upper)
    axis=norm((pole-a)-direction*np.dot(pole-a,direction))
    knee=a+direction*projection+axis*math.sqrt(max(0,upper*upper-projection*projection))
    end=a+direction*d
    return from_to(b-a,knee-a),from_to(c-b,end-knee),knee,end

def skin_pose(qs,pelvis,with_linear=False):
    world_rot=np.zeros_like(qs);world_pos=np.zeros_like(rest)
    for j,parent in enumerate(parents):
        if parent<0:world_rot[j]=qs[j];world_pos[j]=rest[j]+pelvis
        else:world_rot[j]=qmul(world_rot[parent],qs[j]);world_pos[j]=world_pos[parent]+rotate(world_rot[parent],rest[j]-rest[parent])
    deformed=np.zeros_like(points);linear=np.zeros((len(points),3,3)) if with_linear else None
    for j in range(len(names)):
        mask=np.any(joints==j,axis=1);v=points[mask]-rest[j];q=world_rot[j]
        v_rot=v+2*np.cross(q[:3],np.cross(q[:3],v)+q[3]*v)
        w=np.sum(np.where(joints[mask]==j,weights[mask],0),axis=1)
        deformed[mask]+=(v_rot+world_pos[j])*w[:,None]
        if with_linear:linear[mask]+=np.stack([rotate(q,e) for e in np.eye(3)],axis=1)[None,:,:]*w[:,None,None]
    return (deformed,linear) if with_linear else deformed

collision_samples=build_samples(points,indices,joints,weights,names)
cloth_frames=[]
corrective_positions=[]
cloth_groups=np.unique(weld[coat_mask]);cloth_group_mask=np.zeros(len(unique),bool);cloth_group_mask[cloth_groups]=True
mesh_edges=np.concatenate([weld[indices[:,[0,1]]],weld[indices[:,[1,2]]],weld[indices[:,[2,0]]]])
mesh_edges=np.unique(np.sort(mesh_edges,axis=1),axis=0)
cloth_edges=mesh_edges[np.all(cloth_group_mask[mesh_edges],axis=1)]
cloth_edge_lengths=np.linalg.norm(unique[cloth_edges[:,0]]-unique[cloth_edges[:,1]],axis=1)
frames=10;times=np.arange(frames)/ANIMATION_FPS
rotations=np.zeros((frames,len(names),4));translations=np.zeros((frames,3));posed_frames=[]
fore=SPEED*DURATION*STANCE/2
for f,t in enumerate(times):
    phase=t/DURATION
    qs=np.tile([0.,0.,0.,1.],(len(names),1))
    pelvis=np.array([0,-.075+.009*math.cos(phase*math.tau*2),0])
    translations[f]=(rest[0]+pelvis)/scale+origin
    peak_lift=0.
    for side,sign,offset in [('Left',-1,0),('Right',1,.5)]:
        u=(phase+offset)%1
        if u<=STANCE:
            z=fore-SPEED*DURATION*u;lift=0.
            plant=u/STANCE
            pitch=float(np.interp(plant,[0,.18,.78,1],[-6,0,0,12]))
        else:
            swing=(u-STANCE)/(1-STANCE);z=-fore+2*fore*smooth(0,1,swing);lift=LIFT*math.sin(math.pi*swing)**1.35
            pitch=float(np.interp(swing,[0,.55,1],[12,-9,-6]))
        foot_rotation=euler_x(math.radians(pitch))
        peak_lift=max(peak_lift,lift)
        foot_id=idx[side+'Foot'];sole=(weights[:,0]>.999)&(joints[:,0]==foot_id)
        relative=points[sole]-rest[foot_id];q=foot_rotation
        rotated=relative+2*np.cross(q[:3],np.cross(q[:3],relative)+q[3]*relative)
        roll_lift=max(0.,-float((rotated[:,1]+rest[foot_id,1]).min()))
        a,b,c=[rest[idx[side+s]]+pelvis for s in ['UpperLeg','LowerLeg','Foot']]
        foot=rest[foot_id]+np.array([0,lift+roll_lift,z])
        upper,lower,_,_=ik(a,b,c,foot,a+np.array([0,0,1]))
        qs[idx[side+'UpperLeg']]=upper;qs[idx[side+'LowerLeg']]=qmul(inv(upper),lower)
        qs[foot_id]=qmul(inv(lower),foot_rotation)
        a,b,c=[rest[idx[side+s]]+pelvis for s in ['UpperArm','LowerArm','Hand']]
        hand=np.array([sign*.59,.985, -.10*z/fore])+pelvis
        upper,lower,_,_=ik(a,b,c,hand,np.array([sign*.9,1.22,.20])+pelvis)
        qs[idx[side+'UpperArm']]=upper;qs[idx[side+'LowerArm']]=qmul(inv(upper),lower)
    for name,magnitude,shift in [('CoatLeft',3,0),('CoatRight',3,math.pi)]:
        qs[idx[name]]=euler_x(math.radians(magnitude)*math.sin(phase*math.tau+shift))
    qs[idx['CoatFront']]=euler_x(math.radians(-8-6*peak_lift/LIFT));qs[idx['CoatBack']]=euler_x(math.radians(5))
    base_pose,linear=skin_pose(qs,pelvis,True);deformed=base_pose.copy()
    for iteration in range(6):
        push=correction(deformed,collision_samples,.027)
        if push.max()<1e-6:break
        for side in range(2):
            grouped=np.zeros(len(unique));np.maximum.at(grouped,weld,push[side])
            # Bound the cloth displacement gradient so clearance cannot create
            # spikes between neighbouring low-poly vertices.
            for smooth_pass in range(32):
                old=grouped.copy()
                np.maximum.at(grouped,cloth_edges[:,0],old[cloth_edges[:,1]]-.45*cloth_edge_lengths)
                np.maximum.at(grouped,cloth_edges[:,1],old[cloth_edges[:,0]]-.45*cloth_edge_lengths)
                if np.max(grouped-old)<1e-7:break
            push[side]=grouped[weld]*coat_mask
        deformed[:,2]+=(push[0]-push[1])*1.015
    front_gap=clearance(deformed,collision_samples,1);back_gap=clearance(deformed,collision_samples,-1)
    if min(front_gap,back_gap)<.0249:raise RuntimeError(f'Cloth collision in pose {f}: {front_gap}, {back_gap}')
    delta=np.linalg.solve(linear,(deformed-base_pose)[...,None])[...,0]
    corrective_positions.append(delta)
    cloth_frames.append({'frame':f,'front_gap':front_gap,'back_gap':back_gap,'corrective_max_metres':float(np.linalg.norm(delta,axis=1).max())})
    # Quaternion signs are equivalent spatially, but interpolation must take the short arc.
    if f:
        for j in range(len(names)):
            if np.dot(rotations[f-1,j],qs[j])<0:qs[j]*=-1
    rotations[f]=qs
    posed_frames.append(deformed)

def add(data,kind,component=5126,target=None):
    global binary
    while len(binary)%4:binary.append(0)
    value=np.array(data,dtype={5126:'<f4',5123:'<u2'}[component]);offset=len(binary);payload=value.tobytes();binary.extend(payload)
    view={'buffer':0,'byteOffset':offset,'byteLength':len(payload)}
    if target:view['target']=target
    vi=len(g['bufferViews']);g['bufferViews'].append(view)
    item={'bufferView':vi,'componentType':component,'count':len(value),'type':kind}
    if kind=='SCALAR':item.update(min=[float(value.min())],max=[float(value.max())])
    ai=len(g['accessors']);g['accessors'].append(item);return ai

primitive['attributes']['JOINTS_0']=add(joints,'VEC4',5123,34962)
primitive['attributes']['WEIGHTS_0']=add(weights,'VEC4',5126,34962)
primitive['targets']=[{'POSITION':add(delta/scale,'VEC3')} for delta in corrective_positions[:-1]]
g['meshes'][0]['weights']=[0.]*(frames-1)
g['meshes'][0].setdefault('extras',{})['targetNames']=[f'Cloth_Step_{i:02d}' for i in range(frames-1)]
g['nodes']=[{'name':'Frank_Surface','mesh':0,'skin':0},{'name':'Frank_Walk_Rig','children':[0,2]}]
for j,name in enumerate(names):
    local=(rest[j]-rest[parents[j]])/scale if parents[j]>=0 else rest[j]/scale+origin
    node={'name':name,'translation':local.tolist(),'rotation':[0,0,0,1]}
    children=[k+2 for k,p in enumerate(parents) if p==j]
    if children:node['children']=children
    g['nodes'].append(node)
ibm=np.tile(np.eye(4),(len(names),1,1))
ibm[:,:3,3]=-(rest/scale+origin)
g['skins']=[{'name':'Frank_Diagnostic_Skin','joints':list(range(2,len(names)+2)),'skeleton':2,'inverseBindMatrices':add(ibm.transpose(0,2,1).reshape(-1,16),'MAT4')}]
time_accessor=add(times.reshape(-1,1),'SCALAR')
samplers=[];channels=[]
for j in range(len(names)):
    ai=add(rotations[:,j],'VEC4');si=len(samplers)
    samplers.append({'input':time_accessor,'output':ai,'interpolation':'STEP'})
    channels.append({'sampler':si,'target':{'node':j+2,'path':'rotation'}})
samplers.append({'input':time_accessor,'output':add(translations,'VEC3'),'interpolation':'STEP'})
channels.append({'sampler':len(samplers)-1,'target':{'node':2,'path':'translation'}})
morph_weights=np.zeros((frames,frames-1),dtype='<f4')
for i in range(frames):morph_weights[i,i%(frames-1)]=1.
samplers.append({'input':time_accessor,'output':add(morph_weights.reshape(-1,1),'SCALAR'),'interpolation':'STEP'})
channels.append({'sampler':len(samplers)-1,'target':{'node':0,'path':'weights'}})
g['animations']=[{'name':'Frank_Test_Walk','samplers':samplers,'channels':channels}]
g['scenes']=[{'name':'Frank_Walk_Review','nodes':[1]}];g['scene']=0
g['asset']['generator']='DarkFantasy local diagnostic rig; unchanged Meshy geometry, UVs and albedo'
while len(binary)%4:binary.append(0)
g['buffers']=[{'byteLength':len(binary)}]
js=json.dumps(g,separators=(',',':')).encode();js+=b' '*((-len(js))%4)
result=struct.pack('<III',0x46546c67,2,12+8+len(js)+8+len(binary))+struct.pack('<II',len(js),0x4e4f534a)+js+struct.pack('<II',len(binary),0x004e4942)+binary
ASSET.mkdir(parents=True,exist_ok=True)
target=ASSET/'Frank_Test_Walk.glb';target.write_bytes(result)
(OUT/target.name).write_bytes(result)
edge=np.concatenate([indices[:,[0,1]],indices[:,[1,2]],indices[:,[2,0]]]);edge=np.unique(np.sort(edge,axis=1),axis=0)
rest_lengths=np.linalg.norm(points[edge[:,0]]-points[edge[:,1]],axis=1);valid=rest_lengths>1e-5
ratios=[]
for frame in posed_frames:
    ratios.append(np.linalg.norm(frame[edge[valid,0]]-frame[edge[valid,1]],axis=1)/rest_lengths[valid])
report={'source':str(SOURCE.relative_to(ROOT)), 'source_sha256':hashlib.sha256(raw).hexdigest(), 'output':str(target.relative_to(ROOT)),
 'triangles':len(indices),'vertices':len(points),'bones':len(names),'preview_height':HEIGHT,'walk_seconds':DURATION,'nominal_speed':SPEED,'animation_fps':ANIMATION_FPS,'interpolation':'STEP',
 'source_surface_streams_unchanged':True,'albedo_unchanged':True,'paid_requests':0,
 'finite':bool(np.isfinite(posed_frames).all()),'weight_sum_error':float(abs(weights.sum(1)-1).max()),'unweighted_vertices':int(np.sum(weights.sum(1)<.99)),
 'loop_max_delta_metres':float(np.linalg.norm(posed_frames[0]-posed_frames[-1],axis=1).max()),
 'edge_stretch_percentiles':np.percentile(ratios,[50,95,99,99.9,100]).tolist(),
 'lowest_sampled_vertex_y':float(np.min(np.array(posed_frames)[:,:,1])),
 'cloth_clearance':cloth_frames,
 'limitations':['Diagnostic local skin and procedural IK walk; not a final authored animation or Meshy auto-rig','Source seven boundary/nonmanifold edges were preserved','Unity import, live Play Mode, visual deformation and console verification still required']}
(OUT/'rig-report.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
