"""Inspect and render actual downloaded GLB; source remains unchanged."""
from pathlib import Path
import json,hashlib,io,struct,collections
import numpy as np
from PIL import Image
import mesh_render as mr
ROOT=Path(__file__).resolve().parent
import argparse
parser=argparse.ArgumentParser();parser.add_argument('--source',type=Path);parser.add_argument('--out',type=Path);args=parser.parse_args()
src=(args.source.resolve() if args.source else ROOT/'provider/model.glb')
if args.out:ROOT=args.out.resolve();ROOT.mkdir(parents=True,exist_ok=True)
raw=src.read_bytes()
magic,version,length=struct.unpack_from("<III",raw)
assert magic==0x46546c67 and version==2 and length==len(raw)
d,b=mr.read_glb(src)
assert len(d.get("nodes",[]))==1 and d["nodes"][0].get("mesh")==0
assert np.allclose(np.array(d["nodes"][0].get("matrix",np.eye(4).reshape(-1))).reshape(4,4),np.eye(4))
positions=[];faces=[];normal_lengths=[];offset=0;degenerate=0;uv_range=[]
for mesh in d["meshes"]:
 for p in mesh["primitives"]:
  assert p.get("mode",4)==4
  v=mr.accessor(d,b,p["attributes"]["POSITION"]);n=mr.accessor(d,b,p["attributes"]["NORMAL"])
  uv=mr.accessor(d,b,p["attributes"]["TEXCOORD_0"]);ind=mr.accessor(d,b,p["indices"]).astype(np.int64).reshape(-1,3)
  assert np.isfinite(v).all() and np.isfinite(n).all() and np.isfinite(uv).all()
  assert ind.min()>=0 and ind.max()<len(v)
  area=np.linalg.norm(np.cross(v[ind[:,1]]-v[ind[:,0]],v[ind[:,2]]-v[ind[:,0]]),axis=1)*.5
  degenerate+=int((area<=1e-12).sum())
  normal_lengths.extend(np.linalg.norm(n,axis=1).tolist());uv_range.append([uv.min(0).tolist(),uv.max(0).tolist()])
  positions.append(v);faces.append(ind+offset);offset+=len(v)
v=np.concatenate(positions);f=np.concatenate(faces)
unique,wi=np.unique(np.round(v,6),axis=0,return_inverse=True)
wf=wi[f];edge_counts=collections.Counter();parent=np.arange(len(unique))
def find(a):
 while parent[a]!=a:parent[a]=parent[parent[a]];a=parent[a]
 return a
for tri in wf:
 for a,c in zip(tri,np.roll(tri,-1)):
  edge_counts[tuple(sorted((int(a),int(c))))]+=1
  ra,rb=find(int(a)),find(int(c))
  if ra!=rb:parent[ra]=rb
groups=collections.Counter(find(int(a)) for a in wf[:,0])
images=[]
for i,img in enumerate(d.get("images",[])):
 view=d["bufferViews"][img["bufferView"]];start=view.get("byteOffset",0);data=b[start:start+view["byteLength"]]
 size=Image.open(io.BytesIO(data)).size;ext="jpg" if img.get("mimeType")=="image/jpeg" else "png"
 out=ROOT/f"embedded-base-color-{i}.{ext}";out.write_bytes(data)
 images.append({"file":out.name,"size":list(size),"sha256":hashlib.sha256(data).hexdigest()})
report={"source":src.name,"sha256":hashlib.sha256(raw).hexdigest(),"triangles":len(f),"uv_split_vertices":len(v),"welded_vertices_rounded_6_decimals":len(unique),"bounds_model_units":[v.min(0).tolist(),v.max(0).tolist()],"dimensions_model_units":np.ptp(v,axis=0).tolist(),"primitive_count":len(faces),"material_count":len(d.get("materials",[])),"degenerate_triangles_area_le_1e-12":degenerate,"welded_boundary_edges":sum(x==1 for x in edge_counts.values()),"welded_nonmanifold_edges":sum(x>2 for x in edge_counts.values()),"connected_components":len(groups),"largest_component_triangle_counts":sorted(groups.values(),reverse=True)[:20],"normal_length_range":[min(normal_lengths),max(normal_lengths)],"uv_ranges":uv_range,"images":images,"skins":len(d.get("skins",[])),"animations":len(d.get("animations",[])),"scope":"Source structure and local rendering only; no Unity/rig/animation/gameplay checks."}
(ROOT/"inspection.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
center=(0,float((v[:,1].min()+v[:,1].max())/2));height=float(max(np.ptp(v[:,0]),np.ptp(v[:,1]),np.ptp(v[:,2]))*1.12)
renders=[]
for name,yaw in [("front",0),("left",90),("back",180),("threequarter",35)]:
 renders.append({"file":f"actual-{name}.png",**mr.render(src,ROOT/f"actual-{name}.png",size=768,yaw=yaw,center=center,height=height,lit=True)})
(ROOT/"source-renders.json").write_text(json.dumps(renders,indent=2)+"\n",encoding="utf-8")
print(json.dumps(report),flush=True)
