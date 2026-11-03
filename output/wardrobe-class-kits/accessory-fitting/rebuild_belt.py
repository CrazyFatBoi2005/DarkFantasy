"""Replace the malformed Meshy belt with a thin open strap and attached hip pouches."""
from pathlib import Path
prefix=Path(__file__).with_name('prepare_accessories.py').read_text().split('# Keep existing approved hat texture and geometry.')[0]
prefix=prefix.replace('shade_pixel(pa*u+pb*v+pc*w,tri.normal,name)', 'shade_pixel(pa*u+pb*v+pc*w,tri.normal,name,tri.material_index)')
exec(prefix)
bpy.ops.wm.read_factory_settings(use_empty=True)
parts=[]
def part(name,vertices,faces,category):
 m=bpy.data.meshes.new(name);m.from_pydata(vertices,[],faces);m.update();o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o)
 for i in range(3):m.materials.append(bpy.data.materials.get('paint'+str(i)) or bpy.data.materials.new('paint'+str(i)))
 for p in m.polygons:p.material_index=category
 parts.append(o);return o
# Sixteen-sided ring, only15mm thick in normalized source units. The existing measured hole is unchanged.
N=16;vertices=[]
for rx,ry,z in [(.295,.315,-.035),(.310,.330,-.035),(.295,.315,.035),(.310,.330,.035)]:
 for i in range(N):
  a=2*math.pi*i/N;vertices.append((rx*math.cos(a),.06+ry*math.sin(a),z))
faces=[]
for i in range(N):
 j=(i+1)%N
 for a,b,c,d in [(i,j,N+j,N+i),(2*N+i,3*N+i,3*N+j,2*N+j),(i,2*N+i,2*N+j,j),(N+i,N+j,3*N+j,3*N+i)]:faces.append((a,b,c,d))
part('Thin leather band',vertices,faces,0)
# Pouches sit directly against the front-side strap and retain their own shallow depth.
for side in [-1,1]:
 angle=side*.65;normal=Vector((math.sin(angle),-math.cos(angle),0));tangent=Vector((math.cos(angle),math.sin(angle),0))
 center=Vector((.310*math.sin(angle),.06-.330*math.cos(angle),-.043))+normal*.033
 verts=[center+tangent*x+normal*y+Vector((0,0,z)) for x,y,z in [(-.060,-.035,-.070),(.060,-.035,-.070),(.060,.035,-.070),(-.060,.035,-.070),(-.060,-.035,.070),(.060,-.035,.070),(.060,.035,.070),(-.060,.035,.070)]]
 part('Attached hip pouch',verts,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],1)
# A real rectangular frame, with an open centre rather than a distorted painted triangle.
vertices=[]
for y in [-.279,-.269]:
 for sx,sz in [(.063,.027),(.047,.016)]:
  vertices.extend([(-sx,y,-sz),(sx,y,-sz),(sx,y,sz),(-sx,y,sz)])
faces=[]
for i in range(4):
 j=(i+1)%4
 faces.extend([(i,j,4+j,4+i),(8+i,12+i,12+j,8+j),(i,8+i,8+j,j),(4+i,4+j,12+j,12+i)])
part('Buckle frame',vertices,faces,2)
bpy.ops.object.select_all(action='DESELECT')
for p in parts:p.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();belt=bpy.context.object;belt.name='RogueBelt'
bm=bmesh.new();bm.from_mesh(belt.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(belt.data);bm.free()
def shade_pixel(p,n,name,category):
 x,y,z=p;f=((((math.floor(x*55)*73856093)^(math.floor(y*55)*19349663)^(math.floor(z*55)*83492791))&255)/255-.5)*.035
 if category==2:return (.64+f,.48+f*.6,.23,1)
 if category==0:return (.235+f,.12+f*.5,.053,1)
 col=(.32+f,.18+f*.6,.075,1)
 # Draw a simple flap seam and dull fastener into the pouch, no extra meshes.
 if -.012<z<-.004:col=(.13,.065,.028,1)
 if .008<z<.021 and abs(abs(x)-.207)<.012:col=(.62,.46,.18,1)
 return col
texture(belt,'RogueBelt');save(belt,'RogueBelt');render(belt,'RogueBelt')
assert not belt.ray_cast(Vector((0,.06,1)),Vector((0,0,-1)))[0]
(root/'belt-rebuild-validation.json').write_text(json.dumps({'assets':report,'hole_preserved':True,'inner_radii':[.295,.315],'outer_radii':[.310,.330],'pouches_touch_band':True,'credits':0,'reason':'thin strap replaces thick floating generated ring'},indent=2)+'\n')
