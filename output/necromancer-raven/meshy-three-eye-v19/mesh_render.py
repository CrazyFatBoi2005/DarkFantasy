"""Render the actual GLB locally for face-texture authoring and review."""
import argparse,io,json,struct
from pathlib import Path
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parent
SOURCE=ROOT.parent/"meshy-black-v01"/"frank-black-v01.glb"
def read_glb(path):
    raw=Path(path).read_bytes()
    assert struct.unpack_from("<I",raw)[0]==0x46546c67
    chunks={}; offset=12
    while offset<len(raw):
        n,kind=struct.unpack_from("<II",raw,offset)
        chunks[kind]=raw[offset+8:offset+8+n];offset+=8+n
    return json.loads(chunks[0x4e4f534a]),chunks[0x004e4942]
def accessor(doc,binary,index):
    a=doc["accessors"][index];v=doc["bufferViews"][a["bufferView"]]
    types={5121:"u1",5123:"<u2",5125:"<u4",5126:"<f4"}
    widths={"SCALAR":1,"VEC2":2,"VEC3":3,"VEC4":4}
    dt=np.dtype(types[a["componentType"]]);w=widths[a["type"]]
    return np.ndarray((a["count"],w),dtype=dt,buffer=binary,
        offset=v.get("byteOffset",0)+a.get("byteOffset",0),
        strides=(v.get("byteStride",w*dt.itemsize),dt.itemsize)).copy()
def textures(doc,binary):
    result=[]
    for img in doc["images"]:
        if "bufferView" in img:
            v=doc["bufferViews"][img["bufferView"]];o=v.get("byteOffset",0)
            result.append(np.asarray(Image.open(io.BytesIO(binary[o:o+v["byteLength"]])).convert("RGB")))
        else:
            raise ValueError("External image not handled")
    return result
def render(path,out,size=1024,yaw=0,center=(0,0),height=1.12,lit=False,depthfile=None,canvas_height=None):
    doc,binary=read_glb(path);images=textures(doc,binary)
    canvas_height=canvas_height or size
    dst=np.full((canvas_height,size,3),77,dtype=np.uint8);zbuffer=np.full((canvas_height,size),-1e9,dtype=float)
    a=np.radians(yaw);right=np.array([np.cos(a),0,-np.sin(a)]);depth=np.array([np.sin(a),0,np.cos(a)])
    for mesh in doc["meshes"]:
      for primitive in mesh["primitives"]:
        pos=accessor(doc,binary,primitive["attributes"]["POSITION"])
        mat=doc["materials"][primitive.get("material",0)]
        ti=mat["pbrMetallicRoughness"]["baseColorTexture"]
        uv=accessor(doc,binary,primitive["attributes"]["TEXCOORD_"+str(ti.get("texCoord",0))])
        tex=images[doc["textures"][ti["index"]]["source"]];th,tw=tex.shape[:2]
        ind=accessor(doc,binary,primitive["indices"]).reshape(-1,3)
        norm=accessor(doc,binary,primitive["attributes"]["NORMAL"])
        xy=np.stack(((pos@right-center[0])/height*size+size/2,(center[1]-pos[:,1])/height*size+canvas_height/2),axis=-1)
        zs=pos@depth
        for ids in ind:
            tri=xy[ids]
            x0=max(0,int(np.floor(tri[:,0].min())));x1=min(size-1,int(np.ceil(tri[:,0].max())))
            y0=max(0,int(np.floor(tri[:,1].min())));y1=min(canvas_height-1,int(np.ceil(tri[:,1].max())))
            if x1<x0 or y1<y0:continue
            x,y=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5)
            p0,p1,p2=tri
            det=(p1[1]-p2[1])*(p0[0]-p2[0])+(p2[0]-p1[0])*(p0[1]-p2[1])
            if abs(det)<1e-9:continue
            w0=((p1[1]-p2[1])*(x-p2[0])+(p2[0]-p1[0])*(y-p2[1]))/det
            w1=((p2[1]-p0[1])*(x-p2[0])+(p0[0]-p2[0])*(y-p2[1]))/det
            w2=1-w0-w1
            z=w0*zs[ids[0]]+w1*zs[ids[1]]+w2*zs[ids[2]]
            target=zbuffer[y0:y1+1,x0:x1+1]
            mask=(w0>=-1e-6)&(w1>=-1e-6)&(w2>=-1e-6)&(z>target)
            if not mask.any():continue
            u=w0*uv[ids[0],0]+w1*uv[ids[1],0]+w2*uv[ids[2],0]
            v=w0*uv[ids[0],1]+w1*uv[ids[1],1]+w2*uv[ids[2],1]
            color=tex[np.clip((v*th).astype(int),0,th-1),np.clip((u*tw).astype(int),0,tw-1)].astype(float)
            if lit:
                n=(w0[...,None]*norm[ids[0]]+w1[...,None]*norm[ids[1]]+w2[...,None]*norm[ids[2]])
                n/=np.maximum(np.linalg.norm(n,axis=-1,keepdims=True),1e-6)
                light=np.array([.35,.55,.76]);light/=np.linalg.norm(light)
                shade=.55+.45*np.maximum(0,n@light)
                color*=shade[...,None]
            dst[y0:y1+1,x0:x1+1][mask]=np.clip(color[mask],0,255).astype(np.uint8)
            target[mask]=z[mask]
    Image.fromarray(dst).save(out)
    if depthfile is not None: np.save(depthfile,zbuffer)
    return {"size":size,"yaw":yaw,"center":list(center),"height":height,"lighting":"diffuse" if lit else "unlit"}
if __name__=="__main__":
    ROOT.mkdir(exist_ok=True)
    doc,binary=read_glb(SOURCE)
    p=doc["meshes"][0]["primitives"][0]
    pos=accessor(doc,binary,p["attributes"]["POSITION"])
    hi=pos[pos[:,1]>.26]
    print(json.dumps({"upper_bounds":[hi.min(0).tolist(),hi.max(0).tolist()]}))
    render(SOURCE,ROOT/"source-front-plus-z.png",size=768,yaw=0)
    render(SOURCE,ROOT/"source-front-minus-z.png",size=768,yaw=180)
