import bpy,json,math
from pathlib import Path
from mathutils import Vector
root=Path('/Users/1nternetdirector/Unity/DarkFantasy');out=root/'output/class-accessories-batch/full-outfits/belts'
body=json.loads((out.parent/'body.json').read_text());verts=body['vertices'];tris=body['triangles'];bones=body['bones']
hips=next(b['position'] for b in bones if b['name'].endswith(':Hips'));height=max(v[1] for v in verts)-min(v[1] for v in verts);cy=hips[1]+height*.07

def hull(pts):
 pts=sorted(set(pts))
 def cross(o,a,b):return (a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
 lo=[];hi=[]
 for p in pts:
  while len(lo)>=2 and cross(lo[-2],lo[-1],p)<=0:lo.pop()
  lo.append(p)
 for p in reversed(pts):
  while len(hi)>=2 and cross(hi[-2],hi[-1],p)<=0:hi.pop()
  hi.append(p)
 return lo[:-1]+hi[:-1]
def profile(y):
 pts=[]
 for k in range(0,len(tris),3):
  t=[verts[j] for j in tris[k:k+3]]
  # Waist central geometry only, excluding hands
  if any(abs(v[0])>.24 for v in t):continue
  for a,b in zip(t,t[1:]+t[:1]):
   if (a[1]<=y<b[1]) or (b[1]<=y<a[1]):
    f=(y-a[1])/(b[1]-a[1]);pts.append((a[0]+f*(b[0]-a[0]),a[2]+f*(b[2]-a[2])))
 return hull(pts)
h=profile(cy);center=(sum(p[0] for p in h)/len(h),sum(p[1] for p in h)/len(h))
def radius(h,d):
 best=1e5
 for a,b in zip(h,h[1:]+h[:1]):
  ax,ay=a[0]-center[0],a[1]-center[1];ex,ey=b[0]-a[0],b[1]-a[1]
  det=d[0]*ey-d[1]*ex
  if abs(det)<1e-8:continue
  t=(ax*ey-ay*ex)/det;u=(ax*d[1]-ay*d[0])/det
  if t>0 and 0<=u<=1:best=min(best,t)
 return best if best<1e4 else .14
specs=[('M03','M03/textured/M03_Main.fbx','M03/textured/M03_Main_Albedo_256.png'),('R04','R04/review-v3/R04_Textured.fbx','R04/review-v3/R04_Diffuse256.png')]
for id,src,tex in specs:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(root/'output/class-accessories-batch/meshy'/src));objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
 allp=[o.matrix_world@v.co for o in objects for v in o.data.vertices]
 lo=Vector(tuple(min(v[i] for v in allp) for i in range(3)));hi=Vector(tuple(max(v[i] for v in allp) for i in range(3)));mid=(lo+hi)*.5;size=hi-lo
 # Blender Z up, -Y front -> Unity Y up, +Z front.
 vv=[];uv=[];tt=[]
 for o in objects:
  m=o.data;m.calc_loop_triangles()
  for tri in m.loop_triangles:
   for li,vi in zip(tri.loops,tri.vertices):
    p=o.matrix_world@m.vertices[vi].co;p-=mid
    y=cy+p.z/size.z*(.085 if id=='M03' else .055)
    dx,dz=p.x,-p.y;r=math.hypot(dx,dz);d=(dx/r,dz/r) if r>1e-8 else (0,1)
    # Preserve protruding knots/buckles as a radial thickness beyond elliptical strap.
    rx,rz=size.x*.5,size.y*.5
    outer=1/math.sqrt((d[0]/rx)**2+(d[1]/rz)**2)
    thickness=max(0,r-outer*.82)*.12
    rr=radius(profile(y),d)+.012+thickness
    vv.append([center[0]+d[0]*rr,y,center[1]+d[1]*rr]);uv.append(list(m.uv_layers.active.data[li].uv));tt.append(len(vv)-1)
 (out/(id+'.json')).write_text(json.dumps(dict(id=id,slot='waist',bone='mixamorig:Hips',texture=str(root/'output/class-accessories-batch/meshy'/tex),vertices=vv,triangles=tt,uv=uv)))
 print(id,len(tt)//3)
