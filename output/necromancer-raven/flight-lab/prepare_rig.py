"""Local generic raven rig; preserves Meshy geometry, UVs and embedded texture."""
from pathlib import Path
import json,struct,math,hashlib,sys,copy
import numpy as np
ROOT=Path(__file__).resolve().parents[3]
OUT=Path(__file__).resolve().parent
SRC=ROOT/"output/necromancer-raven/meshy-v01/Raven-Meshy.glb"
ASSET=ROOT/"Assets/Game/Art/Models/NecromancerRaven"
ASSET.mkdir(parents=True,exist_ok=True)
raw=SRC.read_bytes();ln=struct.unpack_from("<I",raw,12)[0];g=json.loads(raw[20:20+ln])
off=20+ln;binary=bytearray(raw[off+8:off+8+struct.unpack_from("<I",raw,off)[0]])
p=g["meshes"][0]["primitives"][0]
def acc(i):
 a=g["accessors"][i];v=g["bufferViews"][a["bufferView"]]
 dt=np.dtype({5126:"<f4",5125:"<u4",5123:"<u2",5121:"u1"}[a["componentType"]])
 w={"SCALAR":1,"VEC2":2,"VEC3":3,"VEC4":4,"MAT4":16}[a["type"]]
 return np.ndarray((a["count"],w),dtype=dt,buffer=binary,offset=v.get("byteOffset",0)+a.get("byteOffset",0),strides=(v.get("byteStride",w*dt.itemsize),dt.itemsize)).copy()
positions=acc(p["attributes"]["POSITION"]);normals=acc(p["attributes"]["NORMAL"])
names=[];parents=[];rest=[]
def bone(n,par,pos):
 names.append(n);parents.append(names.index(par) if par else -1);rest.append(pos)
bone("RavenRoot",None,(0,0,0));bone("Body","RavenRoot",(0,.015,0))
bone("Neck","Body",(0,.195,.045));bone("Head","Neck",(0,.285,.09))
bone("Jaw","Head",(0,.265,.205));bone("Tail","Body",(0,-.12,-.13))
for side,s in [("L",1),("R",-1)]:
 bone("Wing_"+side+"_Upper","Body",(s*.145,.115,-.015))
 bone("Wing_"+side+"_Fore","Wing_"+side+"_Upper",(s*.405,.11,-.045))
 bone("Wing_"+side+"_Tip","Wing_"+side+"_Fore",(s*.665,.095,-.065))
 bone("Hip_"+side,"RavenRoot",(s*.055,-.19,-.02))
 bone("Ankle_"+side,"Hip_"+side,(s*.055,-.31,-.005))
 bone("Foot_"+side,"Ankle_"+side,(s*.055,-.385,.02))
rest=np.asarray(rest,float);ids={n:i for i,n in enumerate(names)}
def smooth(a,b,x):
 t=float(np.clip((x-a)/(b-a),0,1));return t*t*(3-2*t)
def mix(a,b,t):
 r={k:v*(1-t) for k,v in a.items()}
 for k,v in b.items():r[k]=r.get(k,0)+v*t
 return {k:v for k,v in r.items() if v>1e-8}
def envelope(v):
 x,y,z=map(float,v);ax=abs(x);s="L" if x>=0 else "R"
 body={"Body":1.}
 if y>.19 and ax<.205:
  body=mix({"Neck":1.},{"Head":1.},smooth(.20,.29,y))
  if z>.215 and y<.30:body=mix(body,{"Jaw":1.},smooth(.22,.31,z)*.65)
 elif z<-.13 and y<.035 and ax<.19:
  body=mix(body,{"Tail":1.},smooth(.11,.26,-z))
 elif y<-.21 and ax<.17 and z>-.14:
  leg=mix({"Hip_"+s:1.},{"Ankle_"+s:1.},smooth(.23,.33,-y))
  body=mix(leg,{"Foot_"+s:1.},smooth(.33,.382,-y))
 wing=smooth(.155,.285,ax)
 if wing>0 and y>-.22:
  ws=mix({"Wing_"+s+"_Upper":1.},{"Wing_"+s+"_Fore":1.},smooth(.33,.49,ax))
  ws=mix(ws,{"Wing_"+s+"_Tip":1.},smooth(.59,.76,ax))
  body=mix(body,ws,wing)
 return body
joints=np.zeros((len(positions),4),"<u2");weights=np.zeros((len(positions),4),"<f4")
for i,v in enumerate(positions):
 w=sorted(envelope(v).items(),key=lambda x:-x[1])[:4];total=sum(x[1] for x in w)
 for k,(n,value) in enumerate(w):joints[i,k]=ids[n];weights[i,k]=value/total
assert np.allclose(weights.sum(1),1) and np.isfinite(weights).all()
def folded_points(points):
 out=points.astype(float).copy()
 for i,v in enumerate(points):
  x,y,z=map(float,v);a=abs(x);w=smooth(.155,.285,a) if y>-.22 else 0.
  if w==0:continue
  u=float(np.clip((a-.145)/.8,0,1));sign=1 if x>=0 else -1
  target=np.array([sign*(.15+.065*math.sin(math.pi*u)+.12*(z-.03)),.13-.43*u+(y-.12)*.55,-.025-.23*u+(z-.03)*.3])
  out[i]=v*(1-w)+target*w
 return out
fold_positions=folded_points(positions)
def normal_field(points):
 faces=acc(p["indices"]).astype(int).reshape(-1,3);out=np.zeros_like(points,dtype=float)
 fn=np.cross(points[faces[:,1]]-points[faces[:,0]],points[faces[:,2]]-points[faces[:,0]])
 for k in range(3):np.add.at(out,faces[:,k],fn)
 lens=np.linalg.norm(out,axis=1,keepdims=True)
 return np.where(lens>1e-10,out/np.maximum(lens,1e-10),normals)
fold_normals=normal_field(fold_positions)
def fold_amount(kind,t):
 return 1. if kind=="Perch" else 1-smooth(0,.625,t) if kind=="Takeoff" else 0. if kind=="Flight" else smooth(.125,1.,t)

def qmul(a,b):
 x,y,z,w=a;X,Y,Z,W=b
 return np.array([w*X+x*W+y*Z-z*Y,w*Y-x*Z+y*W+z*X,w*Z+x*Y-y*X+z*W,w*W-x*X-y*Y-z*Z])
def axis(a,deg):
 r=math.radians(deg)/2;v=np.zeros(4);v[a]=math.sin(r);v[3]=math.cos(r);return v
def euler(x=0,y=0,z=0):return qmul(axis(0,x),qmul(axis(1,y),axis(2,z)))
def mat(q):
 x,y,z,w=q
 return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def matrix_q(m):
 t=np.trace(m)
 if t>0:
  z=math.sqrt(t+1)*2;q=np.array([(m[2,1]-m[1,2])/z,(m[0,2]-m[2,0])/z,(m[1,0]-m[0,1])/z,.25*z])
 else:
  i=int(np.argmax(np.diag(m)));j=(i+1)%3;k=(i+2)%3;z=math.sqrt(1+m[i,i]-m[j,j]-m[k,k])*2
  q=np.zeros(4);q[i]=.25*z;q[j]=(m[j,i]+m[i,j])/z;q[k]=(m[k,i]+m[i,k])/z;q[3]=(m[k,j]-m[j,k])/z
 return q/np.linalg.norm(q)
def nlerp(a,b,t):
 if np.dot(a,b)<0:b=-b
 q=a*(1-t)+b*t;return q/max(1e-12,np.linalg.norm(q))
def wing_frame(direction):
 x=np.asarray(direction,float);x/=np.linalg.norm(x);y=np.array([1.,0,0]);y-=x*np.dot(y,x);y/=np.linalg.norm(y);z=np.cross(x,y)
 return np.column_stack([x,y,z])
fold_world=[wing_frame([.075,-.075,-.235]),wing_frame([-.06,-.08,.24]),wing_frame([.01,-.20,-.23])]
fold_local=[fold_world[0],fold_world[0].T@fold_world[1],fold_world[1].T@fold_world[2]]

def pose(kind,t):
 rot=np.tile([0.,0.,0.,1.],(len(names),1));delta=np.zeros((len(names),3))
 # One second per beat gives eight readable poses. Phase continues at every clip seam.
 fold=fold_amount(kind,t)
 if kind=="Perch":phase=0.;tuck=0.;air=0.
 elif kind=="Takeoff":phase=t-.75;tuck=smooth(.125,.75,t);air=smooth(0,.75,t)
 elif kind=="Flight":phase=t;tuck=1.;air=1.
 else:phase=3.75+t;tuck=1-smooth(0,.875,t);air=1-smooth(0,1,t)
 wave=math.sin(phase*2*math.pi)
 lag=math.sin(phase*2*math.pi-.45);tip=math.sin(phase*2*math.pi-.8)
 pitch=32*air
 for side,s in [("L",1),("R",-1)]:
  flight=[euler(0,s*5,s*(-3+34*wave)),euler(0,s*(4+6*lag),s*(5+10*lag)),euler(0,s*(-4-5*tip),s*(-6+8*tip))]
  for k,part in enumerate(["Upper","Fore","Tip"]):
   fq=np.array([0.,0.,0.,1.])
   rot[ids["Wing_"+side+"_"+part]]=nlerp(flight[k],fq,fold)
  rot[ids["Hip_"+side]]=euler(58*tuck)
  rot[ids["Ankle_"+side]]=euler(-35*tuck)
  rot[ids["Foot_"+side]]=euler(-20*tuck)
 rot[ids["Body"]]=euler(pitch)
 rot[ids["Neck"]]=euler(-pitch*.65)
 rot[ids["Head"]]=euler(-pitch*.2,3*math.sin(t*math.pi) if kind=="Perch" else 0,0)
 rot[ids["Tail"]]=euler(5-13*air+2*wave*air)
 delta[ids["Body"],1]=(.002*math.sin(math.pi*t) if kind=="Perch" else .008*wave*air)
 return rot,delta
def globals_at(kind,t):
 rot,delta=pose(kind,t);world=[]
 for i,parent in enumerate(parents):
  m=np.eye(4);m[:3,:3]=mat(rot[i]);m[:3,3]=rest[i]-(rest[parent] if parent>=0 else 0)+delta[i]
  world.append(world[parent]@m if parent>=0 else m)
 return np.asarray(world)
def skin_at(kind,t):
 world=globals_at(kind,t);mats=world.copy()
 for i in range(len(names)):mats[i,:3,3]-=mats[i,:3,:3]@rest[i]
 fold=fold_amount(kind,t);local_positions=positions*(1-fold)+fold_positions*fold;local_normals=normals*(1-fold)+fold_normals*fold
 hp=np.column_stack([local_positions,np.ones(len(positions))]);out=np.zeros_like(positions,dtype=float);ns=np.zeros_like(normals,dtype=float)
 for k in range(4):
  m=mats[joints[:,k]];w=weights[:,k,None]
  out+=np.einsum("nij,nj->ni",m[:,:3],hp)*w
  ns+=np.einsum("nij,nj->ni",m[:,:3,:3],local_normals)*w
 ns/=np.maximum(np.linalg.norm(ns,axis=1,keepdims=True),1e-10)
 return out,ns
def add(data,kind,ctype):
 data=np.asarray(data);binary.extend(b"\0"*((-len(binary))%4));start=len(binary);binary.extend(data.tobytes())
 vi=len(g["bufferViews"]);g["bufferViews"].append({"buffer":0,"byteOffset":start,"byteLength":data.nbytes})
 ai=len(g["accessors"]);a={"bufferView":vi,"componentType":ctype,"count":len(data),"type":kind}
 if kind=="SCALAR" and ctype==5126:a.update(min=[float(data.min())],max=[float(data.max())])
 g["accessors"].append(a);return ai
p["attributes"]["JOINTS_0"]=add(joints,"VEC4",5123);p["attributes"]["WEIGHTS_0"]=add(weights,"VEC4",5126)
p["targets"]=[{"POSITION":add(np.asarray(fold_positions-positions,"<f4"),"VEC3",5126),"NORMAL":add(np.asarray(fold_normals-normals,"<f4"),"VEC3",5126)}]
g["meshes"][0]["extras"]={"targetNames":["FoldedWings"]};g["meshes"][0]["weights"]=[0.]
nodes=[{"name":"RavenVisual","mesh":0,"skin":0,"weights":[0.]}]
for i,n in enumerate(names):
 par=parents[i];local=rest[i]-(rest[par] if par>=0 else 0)
 nodes.append({"name":n,"translation":local.tolist()})
for i,par in enumerate(parents):
 if par>=0:nodes[par+1].setdefault("children",[]).append(i+1)
g["nodes"]=nodes;g["scenes"]=[{"nodes":[0,1]}];g["scene"]=0
ib=[]
for r in rest:
 m=np.eye(4);m[:3,3]=-r;ib.append(m.flatten(order="F"))
g["skins"]=[{"name":"Raven_GenericRig","joints":list(range(1,len(names)+1)),"skeleton":1,"inverseBindMatrices":add(np.asarray(ib,"<f4"),"MAT4",5126)}]
g["animations"]=[]
for kind,duration in [("Perch",2.),("Takeoff",.75),("Flight",1.),("Land",1.)]:
 times=np.arange(round(duration*8)+1,dtype=np.float32)/8
 allposes=[pose(kind,float(t)) for t in times];samplers=[];channels=[];ti=add(times.reshape(-1,1), "SCALAR",5126)
 for i in range(len(names)):
  qs=np.asarray([v[0][i] for v in allposes],"<f4")
  for k in range(1,len(qs)):
   if np.dot(qs[k],qs[k-1])<0:qs[k]*=-1
  si=len(samplers);samplers.append({"input":ti,"output":add(qs,"VEC4",5126),"interpolation":"STEP"});channels.append({"sampler":si,"target":{"node":i+1,"path":"rotation"}})
  trans=np.asarray([(rest[i]-(rest[parents[i]] if parents[i]>=0 else 0))+v[1][i] for v in allposes],"<f4")
  # Constant rest translations reset the bob when switching to a stationary clip.
  si=len(samplers);samplers.append({"input":ti,"output":add(trans,"VEC3",5126),"interpolation":"STEP"});channels.append({"sampler":si,"target":{"node":i+1,"path":"translation"}})
 si=len(samplers);folds=np.asarray([fold_amount(kind,float(t)) for t in times],"<f4").reshape(-1,1)
 samplers.append({"input":ti,"output":add(folds,"SCALAR",5126),"interpolation":"STEP"});channels.append({"sampler":si,"target":{"node":0,"path":"weights"}})
 g["animations"].append({"name":"Raven_"+kind+"_8fps","samplers":samplers,"channels":channels,"extras":{"pose_fps":8,"loop":kind in ["Perch","Flight"]}})
g["buffers"][0]["byteLength"]=len(binary)
def save_glb(path,doc,data):
 js=json.dumps(doc,separators=(",",":")).encode();js+=b" "*((-len(js))%4);data=bytes(data)+b"\0"*((-len(data))%4)
 path.write_bytes(struct.pack("<III",0x46546c67,2,12+8+len(js)+8+len(data))+struct.pack("<II",len(js),0x4e4f534a)+js+struct.pack("<II",len(data),0x004e4942)+data)
save_glb(ASSET/"Raven_FlightRig.glb",g,binary)
(OUT/"rig-definition.json").write_text(json.dumps({"names":names,"parents":parents,"rest":rest.tolist()},indent=2))
samples={}
for kind,t in [("Perch",0),("Takeoff",.375),("Flight",.125),("Flight",.375),("Land",.625)]:
 v,n=skin_at(kind,t)
 assert np.isfinite(v).all()
 samples[f"{kind}-{t}"]={"minimum":v.min(0).tolist(),"maximum":v.max(0).tolist(),"wing_minimum_y":float(v[abs(positions[:,0])>.25,1].min()),"foot_minimum_y":float(v[positions[:,1]<-.33,1].min())}
 # Actual deformed mesh previews retain all UV/texture and triangle streams.
 doc=copy.deepcopy(g);buf=bytearray(binary)
 for ai,values in [(p["attributes"]["POSITION"],v),(p["attributes"]["NORMAL"],n)]:
  a=doc["accessors"][ai];view=doc["bufferViews"][a["bufferView"]];start=view.get("byteOffset",0)+a.get("byteOffset",0)
  values=np.asarray(values,"<f4")
  for j,row in enumerate(values):struct.pack_into("<fff",buf,start+j*view.get("byteStride",12),*row)
  a["min"]=values.min(0).tolist();a["max"]=values.max(0).tolist()
 doc["nodes"]=[{"mesh":0}];doc.pop("skins",None);doc.pop("animations",None);doc["scenes"]=[{"nodes":[0]}]
 save_glb(OUT/f"qa-{kind.lower()}-{t}.glb",doc,buf)
perch,_=skin_at("Perch",0)
report={"source_sha256":hashlib.sha256(raw).hexdigest(),"rig_sha256":hashlib.sha256((ASSET/"Raven_FlightRig.glb").read_bytes()).hexdigest(),"bone_count":len(names),"vertices":len(positions),"triangles":int(g["accessors"][p["indices"]]["count"]//3),"weights_sum_error":float(abs(weights.sum(1)-1).max()),"clip_fps":8,"clips":[a["name"] for a in g["animations"]],"perch_minimum_y":float(perch[:,1].min()),"rest_height":float(np.ptp(positions[:,1])),"source_geometry_uv_texture_preserved":True,"samples":samples}
(OUT/"rig-report.json").write_text(json.dumps(report,indent=2)+"\n")
print(json.dumps(report),flush=True)
