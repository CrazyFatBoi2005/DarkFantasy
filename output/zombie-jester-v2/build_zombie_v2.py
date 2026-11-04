"""Create a static, textured PSX jester zombie in a separate Blender scene.
Run inside Blender. All generated files are siblings of this script.
"""
import bpy, math, random, json
from mathutils import Vector
from pathlib import Path

OUT = Path(__file__).resolve().parent
rng = random.Random(184)
scene = bpy.data.scenes.new('Zombie Jester V2 - Approved Turnaround')
bpy.context.window.scene = scene
character = bpy.data.collections.new('CHARACTER V2 | Zombie Jester')
scene.collection.children.link(character)
stage = bpy.data.collections.new('STUDIO V2 | cameras and lights')
scene.collection.children.link(stage)
parts = []
GROUP = "Torso"

def material(name, rgb, noise=.12):
    """Small pixel texture with coherent mottles; deliberately no PBR detail maps."""
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    m.use_nodes = True
    bs = m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Roughness'].default_value = .92
    bs.inputs['Specular IOR Level'].default_value = .05
    im = bpy.data.images.new(name + ' | 64px', width=64, height=64, alpha=True)
    coarse = [[rng.uniform(-1, 1) for _ in range(16)] for _ in range(16)]
    pix = []
    for y in range(64):
        for x in range(64):
            k = 1 + noise * (coarse[y//4][x//4] * .60 + rng.uniform(-.5, .5))
            pix.extend([max(0, min(1, c*k)) for c in rgb] + [1])
    im.pixels.foreach_set(pix)
    im.filepath_raw = str(OUT / (name + '.png'))
    im.file_format = 'PNG'
    im.save()
    im.pack()
    tex = m.node_tree.nodes.new('ShaderNodeTexImage')
    tex.image = im
    tex.interpolation = 'Closest'
    m.node_tree.links.new(tex.outputs['Color'], bs.inputs['Base Color'])
    return m

skin = material('skin-sage', (.47,.51,.32), .10)
socket = material('skin-shadow', (.29,.34,.17), .08)
inner_ear = material('ear-inner', (.37,.40,.22), .08)
red = material('cloth-wine', (.29,.095,.105), .24)
coal = material('cloth-charcoal', (.095,.10,.088), .25)
gold = material('brass-ochre', (.48,.36,.115), .18)
ivory = material('eye-ivory', (.91,.86,.66), .035)
black = material('face-ink', (.025,.026,.018), .02)
wood = material('staff-wood', (.21,.135,.075), .25)
leather = material('belt-leather', (.16,.11,.065), .20)

def move_to(obj, collection):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    collection.objects.link(obj)

def finish(obj, name, mat, uv=True):
    obj.name = name
    obj["part_group"] = GROUP
    move_to(obj, character)
    if mat:
        obj.data.materials.append(mat)
    parts.append(obj)
    if obj.type == 'MESH':
        for p in obj.data.polygons:
            p.use_smooth = False
        if uv and not obj.data.uv_layers:
            layer = obj.data.uv_layers.new(name='UVMap')
            for p in obj.data.polygons:
                n = p.normal
                axis = max(range(3), key=lambda i: abs(n[i]))
                dims = [i for i in range(3) if i != axis]
                for li in p.loop_indices:
                    co = obj.data.vertices[obj.data.loops[li].vertex_index].co
                    layer.data[li].uv = ((co[dims[0]]*1.7) % 1, (co[dims[1]]*1.7) % 1)
    return obj

def mesh(name, verts, faces, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    obj = bpy.data.objects.new(name, me)
    character.objects.link(obj)
    return finish(obj, name, mat)

def ellipsoid(name, loc, scale, mat, segments=12, rings=8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=1, location=loc)
    o = bpy.context.object
    o.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(o, name, mat)

def box(name, loc, scale, mat, bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object
    o.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = o.modifiers.new('One-segment corners', 'BEVEL')
        mod.width = bevel
        mod.segments = 1
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return finish(o, name, mat)

def segment(name, a, b, r1, r2, mat, vertices=8):
    a,b = Vector(a), Vector(b)
    d = b-a
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=r1, radius2=r2, depth=d.length, location=(a+b)*.5)
    o=bpy.context.object
    o.rotation_euler = d.to_track_quat('Z','Y').to_euler()
    return finish(o,name,mat)

def sweep(name, centers, radii, mat, sides=8, depth_ratio=1):
    vs=[]
    for j,pt in enumerate(centers):
        tangent=Vector(centers[min(j+1,len(centers)-1)])-Vector(centers[max(0,j-1)])
        tangent.normalize()
        u=Vector((0,1,0))
        v=tangent.cross(u).normalized()
        for k in range(sides):
            a=2*math.pi*k/sides
            co=Vector(pt)+radii[j]*(u*math.cos(a)*depth_ratio+v*math.sin(a))
            vs.append(tuple(co))
    fs=[tuple(range(sides-1,-1,-1))]
    for j in range(len(centers)-1):
        for k in range(sides):
            fs.append((j*sides+k,j*sides+(k+1)%sides,(j+1)*sides+(k+1)%sides,(j+1)*sides+k))
    fs.append(tuple((len(centers)-1)*sides+k for k in range(sides)))
    return mesh(name,vs,fs,mat)

def bell(name, p, size=.034):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=size, location=p)
    o=finish(bpy.context.object,name,gold)
    # A tiny dark slit makes each faceted bead read as an actual bell.
    box(name+' slit',(p[0],p[1]-size*.89,p[2]-.004),(size*.18,.004,size*.83),black)
    return o

# All forms below are modelled in depth. The final asset is consolidated by
# anatomical part and uses one 256px texture atlas, not hundreds of materials.
import bmesh
from mathutils import Matrix

def ringmesh(name,rings,mat,sides=16):
    # z, x radius, y radius, y offset
    vs=[]
    for z,rx,ry,cy in rings:
        for i in range(sides):
            a=math.tau*i/sides
            vs.append((rx*math.cos(a),cy+ry*math.sin(a),z))
    fs=[tuple(reversed(range(sides)))]
    for j in range(len(rings)-1):
        for i in range(sides):fs.append((j*sides+i,j*sides+(i+1)%sides,(j+1)*sides+(i+1)%sides,(j+1)*sides+i))
    fs.append(tuple((len(rings)-1)*sides+i for i in range(sides)))
    o=mesh(name,vs,fs,mat)
    uv=o.data.uv_layers.active
    for p in o.data.polygons:
        ids=[o.data.loops[k].vertex_index for k in p.loop_indices]
        wrap=any(i%sides==0 for i in ids) and any(i%sides==sides-1 for i in ids)
        for k in p.loop_indices:
            idx=o.data.loops[k].vertex_index
            u=(idx%sides)/sides
            if wrap and idx%sides==0:u=1
            uv.data[k].uv=(u,(idx//sides)/(len(rings)-1))
    return o

def stitch_path(name,coords,mat=gold,r=.003,skip=1):
    for i in range(0,len(coords)-1,skip):segment(name,coords[i],coords[i+1],r,r,mat,4)

def fix_normals(o):
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(o.data);bm.free()

# Compact rounded torso with a forward belly, broad shoulders and a real back.
GROUP='Torso'
torso=ringmesh('Rounded motley doublet',[(.425,.232,.179,.025),(.49,.238,.191,.015),(.60,.236,.212,-.012),(.73,.235,.192,.0),(.845,.262,.166,.025),(.91,.195,.135,.025),(.947,.112,.108,.015)],red,16)
torso.data.materials.append(coal)
for p in torso.data.polygons:
    if p.center.x*p.center.z>0:p.material_index=1
# Harlequin appliques follow the curved doublet front/back instead of floating.
for front in (-1,1):
    for x,z,sz in [(-.12,.76,.052),(.12,.76,.052),(0,.675,.050),(-.13,.49,.04),(.13,.49,.04)]:
        ry=.19 if z>.7 else .205
        yy=front*ry*math.sqrt(max(.1,1-(x/.25)**2))-.004 if front<0 else front*ry*math.sqrt(max(.1,1-(x/.25)**2))+.026
        diamond=[(x,yy,z+sz),(x+sz*.67,yy,z),(x,yy,z-sz),(x-sz*.67,yy,z)]
        mesh('Motley diamond',diamond,[(0,1,2,3)],red if x>0 else coal)
        for k in range(4):segment('Applique stitch',diamond[k],diamond[(k+1)%4],.0025,.0025,gold,4)

def ruff3d(name,z,rx,ry,length,count):
    for i in range(count):
        a=math.tau*i/count;da=math.pi/count*.96
        # Two layers with a folded ridge: cloth tabs have actual thickness.
        v=[(rx*.67*math.cos(a-da),ry*.67*math.sin(a-da),z+.03),
           (rx*.67*math.cos(a+da),ry*.67*math.sin(a+da),z+.03),
           (rx*math.cos(a+da),ry*math.sin(a+da),z-.022),
           (rx*1.10*math.cos(a),ry*1.10*math.sin(a),z-length),
           (rx*math.cos(a-da),ry*math.sin(a-da),z-.022),
           (rx*1.045*math.cos(a),ry*1.045*math.sin(a),z-.048)]
        o=mesh(name+' folded point',v,[(0,1,5),(1,2,5),(2,3,5),(3,4,5),(4,0,5)],red if i%2 else coal)
        mod=o.modifiers.new('Cloth thickness','SOLIDIFY');mod.thickness=.007
        bpy.context.view_layer.objects.active=o
        bpy.ops.object.modifier_apply(modifier=mod.name)
        stitch_path(name+' hem',[v[4],v[3],v[2]],r=.004)
        bell(name+' bell',v[3],.019)
ruff3d('Collar',.935,.285,.209,.12,12)
ruff3d('Skirt',.491,.239,.188,.115,10)

GROUP='Belt'
belt=ringmesh('Curved leather belt',[(.551,.241,.213,-.009),(.615,.241,.213,-.009)],leather,20)
for z in (.554,.608):
    ringmesh('Belt sewn edge',[(z,.244,.216,-.009),(z+.006,.244,.216,-.009)],gold,20)
for x in (-.163,-.096,.096,.163):
    ellipsoid('Belt brass stud',(x,-.217*math.sqrt(1-(x/.244)**2)-.01,.584),(.007,.006,.007),gold,6,4)
ellipsoid('Skull buckle',(0,-.238,.582),(.048,.026,.042),gold,10,6)
for x in (-.018,.018):ellipsoid('Skull socket',(x,-.259,.590),(.010,.006,.012),black,6,4)
for x in (-.022,0,.022):box('Skull tooth',(x,-.253,.547),(.012,.015,.022),gold)

# Legs and a shaped forward-projecting toe box, with asymmetric curly tips.
for s,side,col in [(-1,'R',red),(1,'L',coal)]:
    GROUP='Leg.'+side
    leg=ringmesh('Short trouser leg',[(.175,.09,.097,0),(.27,.093,.11,.009),(.39,.119,.118,.023),(.475,.117,.115,.021)],coal,10)
    leg.location.x=s*.157
    for z in (.252,.33):
        cuff=segment('Trouser cloth band',(s*.157,.009,z),(s*.157,.009,z+.026),.099,.104,col,10)
    GROUP='Foot.'+side
    # Ring sweeps have depth and a flattened underside, not a sideways canoe.
    shoe=ellipsoid('Boot heel',(s*.164,.008,.109),(.123,.143,.09),col,12,6)
    for v in shoe.data.vertices:
        if v.co.z<-.07:v.co.z=-.07
    centers=[(s*.164,-.05,.112),(s*.19,-.17,.108),(s*.252,-.275,.113),(s*.322,-.325,.158),(s*.359,-.303,.222),(s*.335,-.265,.251),(s*.300,-.256,.227)]
    # Stable local frame is transported perpendicular to the curve.
    vs=[];sides=8;rads=[(.113,.079),(.115,.079),(.090,.064),(.052,.047),(.036,.033),(.026,.024),(.008,.01)]
    for j,p in enumerate(centers):
        t=(Vector(centers[min(j+1,len(centers)-1)])-Vector(centers[max(j-1,0)])).normalized()
        u=Vector((1,0,0));u=(u-t*u.dot(t)).normalized();v=t.cross(u).normalized()
        for k in range(sides):
            a=math.tau*k/sides
            co=Vector(p)+u*math.cos(a)*rads[j][0]+v*math.sin(a)*rads[j][1]
            co.z=max(.038,co.z);vs.append(tuple(co))
    faces=[tuple(reversed(range(sides)))]
    for j in range(len(centers)-1):
        for k in range(sides):faces.append((j*sides+k,j*sides+(k+1)%sides,(j+1)*sides+(k+1)%sides,(j+1)*sides+k))
    faces.append(tuple((len(centers)-1)*sides+k for k in range(sides)))
    shoe=mesh('Curled toe with volume',vs,faces,col);fix_normals(shoe)
    bell('Boot toe bell',(s*.301,-.256,.219),.021)
    for z in (.191,.208):
        segment('Boot cuff',(s*.162,0,z),(s*.162,0,z+.013),.118,.117,gold if z==.191 else col,10)

# A-pose arms, full palms, and separately modelled finger segments.
for s,side,col in [(-1,'R',red),(1,'L',coal)]:
    a=Vector((s*.238,.023,.84));b=Vector((s*.368,.001,.733));c=Vector((s*.462,-.032,.608))
    GROUP='UpperArm.'+side
    sweep('Shoulder and upper sleeve',[tuple(a),tuple(a.lerp(b,.35)),tuple(b)],[.123,.117,.097],coal,10)
    GROUP='Forearm.'+side
    ellipsoid('Continuous elbow fold',tuple(b),(.107,.108,.108),coal,10,6)
    sweep('Full forearm sleeve',[tuple(b),tuple(b.lerp(c,.5)),tuple(c)],[.102,.115,.118],col,10)
    unit=(c-b).normalized()
    segment('Cuff gold trim',c-unit*.019,c,.122,.121,gold,10)
    segment('Cuff dark lip',c-unit*.04,c-unit*.02,.124,.123,coal,10)
    GROUP='Hand.'+side
    ellipsoid('Rounded palm',(s*.502,-.040,.531),(.100,.082,.109),skin,10,8)
    # Fingers extend from the palm and bend slightly toward the front.
    for k,(dx,z) in enumerate([(-.062,.433),(-.020,.413),(.022,.416),(.063,.439)]):
        x=s*(.502+dx)
        segment('Finger upper',(x,-.055,.508),(x+s*.013,-.064,z+.025),.023,.021,skin,6)
        segment('Finger tip',(x+s*.013,-.064,z+.025),(x+s*.008,-.079,z),.021,.016,skin,6)
    sweep('Bent thumb',[(s*.425,-.054,.564),(s*.405,-.112,.521),(s*.430,-.135,.492)],[.039,.034,.022],skin,7)

# Large cranium: 0.99m wide and 0.85m deep, with a rounded occiput and jaw.
GROUP='Head'
head=ringmesh('Head volume',[(.959,.12,.12,-.005),(1.004,.262,.257,-.034),(1.081,.377,.350,-.029),(1.188,.451,.402,.009),(1.312,.494,.425,.027),(1.447,.492,.434,.032),(1.581,.469,.422,.037),(1.709,.405,.377,.042),(1.805,.285,.269,.04),(1.864,.13,.128,.031),(1.88,.02,.02,.02)],skin,24)
head['cranial_depth_to_width']=.86
# Actual carved mouth cavity; retain a dark inset behind the opening.
outline=[(-.175,1.168),(-.10,1.154),(0,1.148),(.10,1.162),(.17,1.185),(.135,1.108),(0,1.097),(-.135,1.128)]
vertices=[(x,y,z) for y in (-.56,-.285) for x,z in outline]
faces=[tuple(range(7,-1,-1)),tuple(range(8,16))]+[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)]
data=bpy.data.meshes.new('Mouth cutter');data.from_pydata(vertices,[],faces);data.update()
cutter=bpy.data.objects.new('Mouth cutter',data);scene.collection.objects.link(cutter);fix_normals(cutter)
head.data.materials.append(black)
cutter.data.materials.append(skin);cutter.data.materials.append(black)
for p in cutter.data.polygons:p.material_index=1
bpy.context.view_layer.objects.active=head
mod=head.modifiers.new('Recessed mouth','BOOLEAN');mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter
bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.data.objects.remove(cutter,do_unlink=True)
box('Little front tooth',(-.051,-.367,1.142),(.033,.032,.043),ivory,.004)
t=box('Crooked long tooth',(.055,-.367,1.108),(.043,.040,.106),ivory,.004);t.rotation_euler.y=-.13

# Thick ears with recessed inner bowls and a raised rim.
for sign,side in [(-1,'R'),(1,'L')]:
    out=[(.418,.022,1.45),(.626,.012,1.546),(.604,-.002,1.401),(.54,-.01,1.321),(.435,.015,1.323)]
    vs=[(sign*x,y-.055,z) for x,y,z in out]
    vs += [(sign*(.51+(x-.51)*.64),y-.054,z*.64+1.42*.36) for x,y,z in out]
    vs += [(sign*x,y+.036,z) for x,y,z in out]
    fs=[]
    for k in range(5):fs.extend([(k,(k+1)%5,(k+1)%5+5,k+5),(k,k+10,(k+1)%5+10,(k+1)%5)])
    fs.extend([tuple(range(5,10)),tuple(reversed(range(10,15)))])
    ear=mesh('Thick pointed ear '+side,vs,fs,skin);ear.data.materials.append(inner_ear)
    ear.data.polygons[-2].material_index=1;fix_normals(ear)

# Recessed eyes with fitted upper/lower eyelid surfaces blending into the face.
head.data.materials.append(socket)
# Keep the uncut head UV projection so the eyelid texture continues the face.
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
head.data.calc_loop_triangles()
face_vertices=[v.co.copy() for v in head.data.vertices]
face_triangles=[tuple(t.vertices) for t in head.data.loop_triangles]
face_uvs=[[Vector((*head.data.uv_layers.active.data[k].uv,0)) for k in t.loops] for t in head.data.loop_triangles]
face_bvh=BVHTree.FromPolygons(face_vertices,face_triangles,all_triangles=True)
def face_sample(px,pz):
    hit,normal,idx,distance=face_bvh.ray_cast(Vector((px,-1,pz)),Vector((0,1,0)))
    assert hit is not None
    return hit,idx

def project_face_uv(obj):
    for poly in obj.data.polygons:
        for li in poly.loop_indices:
            co=obj.data.vertices[obj.data.loops[li].vertex_index].co
            hit,idx=face_sample(co.x,co.z)
            a,b,c=[face_vertices[k] for k in face_triangles[idx]]
            uva,uvb,uvc=face_uvs[idx]
            uv=barycentric_transform(hit,a,b,c,uva,uvb,uvc)
            obj.data.uv_layers.active.data[li].uv=(uv.x,uv.y)

for x,z,rx,rz,side in [(-.178,1.416,.128,.148,'R'),(.183,1.394,.108,.125,'L')]:
    GROUP='Head'
    N=32
    # Pointed corners and unequal upper/lower arcs; there is no circular rim.
    boundary=[]
    for i in range(N):
        a=math.tau*i/N;cs=math.cos(a);sn=math.sin(a)
        dz=rz*(.74 if sn>=0 else .66)*abs(sn)**1.5*(1 if sn>=0 else -1)
        boundary.append((x+rx*.99*cs,z+dz))
    # A narrow opening through the face, not a bowl-shaped orbital excavation.
    vs=[(px,yy,pz) for yy in (-.65,-.18) for px,pz in boundary]
    fs=[tuple(reversed(range(N))),tuple(range(N,2*N))]
    fs += [(i,(i+1)%N,(i+1)%N+N,i+N) for i in range(N)]
    me=bpy.data.meshes.new('Eyelid opening cutter');me.from_pydata(vs,[],fs);me.update()
    cutter=bpy.data.objects.new('Eyelid opening cutter',me);scene.collection.objects.link(cutter)
    cutter.data.materials.append(skin);fix_normals(cutter)
    bpy.context.view_layer.objects.active=head
    mod=head.modifiers.new('Almond eye opening '+side,'BOOLEAN');mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter,do_unlink=True)
    GROUP='Eye.'+side
    # The visible sclera follows the curved facial plane with a shallow dome.
    # Its edge meets the eyelids directly instead of sinking down a funnel.
    vs=[]
    for r in (0,.35,.7,1.025):
        for px,pz in boundary:
            xx=x+(px-x)*r;zz=z+(pz-z)*r
            hit,idx=face_sample(xx,zz)
            vs.append((xx,hit.y+.002-.022*(1-min(1,r*r)),zz))
    fs=[]
    for j in range(3):
        for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
    # Backing closes the eyeball component behind the face.
    vs.append((x,-.20,z));back=len(vs)-1
    for i in range(N):fs.append((3*N+i,back,3*N+(i+1)%N))
    eye=mesh('Shallow inset eyeball '+side,vs,fs,ivory);fix_normals(eye)
    # Remove coincident center vertices from the concentric surface.
    bm=bmesh.new();bm.from_mesh(eye.data)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(eye.data);bm.free()
    pv=[]
    for dx,dz in [(-.0135,-.0165),(.0135,-.0165),(.0135,.0165),(-.0135,.0165)]:
        xx=x+.012+dx;zz=z-.006+dz
        hit,idx=face_sample(xx,zz)
        pv.append((xx,hit.y-.024,zz))
    pupil=mesh('Square pupil '+side,pv,[(0,1,2,3)],black);fix_normals(pupil)
    GROUP='Head'
    # Two independent tapered eyelids. Narrow convex skin lips, no annular slope.
    for upper in (True,False):
        vs=[];steps=16
        for row in range(4):
            for i in range(steps+1):
                a=math.pi*i/steps;sn=math.sin(a);cs=math.cos(a)
                xx=x+rx*.99*cs
                edgez=z+(1 if upper else -1)*rz*(.74 if upper else .66)*sn**1.5
                taper=sn**.65
                width=(.034 if upper else .012)*taper
                dz=(0,.24,.62,1)[row]*width*(1 if upper else -1)
                hit,idx=face_sample(xx,edgez+dz)
                bulge=(.004,.019 if upper else .007,.011 if upper else .004,-.001)[row]*taper
                vs.append((xx,hit.y-bulge,edgez+dz))
        fs=[]
        for j in range(3):
            for i in range(steps):
                fs.append((j*(steps+1)+i,j*(steps+1)+i+1,(j+1)*(steps+1)+i+1,(j+1)*(steps+1)+i))
        lid=mesh(('Upper' if upper else 'Lower')+' tapered eyelid '+side,vs,fs,skin)
        fix_normals(lid);project_face_uv(lid)


GROUP='Head'
mesh('Nose bridge',[(-.039,-.394,1.265),(.039,-.394,1.265),(0,-.407,1.345),(0,-.451,1.257)],[(0,2,3),(2,1,3),(0,3,1)],skin)
for sign in (-1,1):mesh('Recessed nostril',[(sign*.008,-.452,1.263),(sign*.028,-.438,1.267),(sign*.015,-.437,1.3)],[(0,1,2)],black)

# A single branching cloth shell. Both horns grow from a shared rounded cap.
# The low rear hem covers the occiput, as specified by the approved back view.
GROUP='Hat'
N=24;vs=[];fs=[];mi=[]
head_rings=[(.959,.12,.12,-.005),(1.004,.262,.257,-.034),(1.081,.377,.350,-.029),(1.188,.451,.402,.009),(1.312,.494,.425,.027),(1.447,.492,.434,.032),(1.581,.469,.422,.037),(1.709,.405,.377,.042),(1.805,.285,.269,.04),(1.864,.13,.128,.031),(1.88,.02,.02,.02)]
def skull_at(z):
    for a,b in zip(head_rings,head_rings[1:]):
        if a[0]<=z<=b[0]:
            t=(z-a[0])/(b[0]-a[0]);return tuple(a[k]*(1-t)+b[k]*t for k in (1,2,3))
    return (.13,.13,.03)
for j in range(3):
    for i in range(N):
        a=i*math.tau/N
        if j==0:
            z=1.493-.258*math.sin(a);rx,ry,cy=skull_at(z);rx+=.025;ry+=.025
        elif j==1:
            z=1.73-.088*math.sin(a);rx,ry,cy=skull_at(z);rx+=.065;ry+=.06
        else:
            z=1.846;rx=.397;ry=.345;cy=.031
        vs.append((rx*math.cos(a),cy+ry*math.sin(a),z))
for j in range(2):
    for i in range(N):
        fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i));mi.append(0 if math.cos((i+.5)*math.tau/N)<0 else 1)
seam=[]
for yy in (-.1725,0,.1725):
    # The seam arches OVER the 1.88m crown, rather than cutting through it.
    seam.append(len(vs));vs.append((0,.031+yy,1.94 if yy==0 else 1.925))
for sign in (-1,1):
    if sign<0:
        boundary=[2*N+i for i in range(6,19)]+seam
        u=Vector((0,1,0))
    else:
        boundary=[2*N+(18+i)%N for i in range(13)]+list(reversed(seam))
        u=Vector((0,-1,0))
    centers=[(sign*.215,.031,1.846),(sign*.283,.022 if sign<0 else .075,2.007),(sign*.473,-.021 if sign<0 else .094,2.133),(sign*.582,-.057 if sign<0 else .118,2.055),(sign*.646,-.083 if sign<0 else .137,1.858)]
    radii=[(.22,.29),(.203,.261),(.120,.174),(.069,.097),(.019,.026)]
    prev=boundary
    for j in range(1,len(centers)):
        tangent=(Vector(centers[min(j+1,len(centers)-1)])-Vector(centers[j-1])).normalized()
        uu=(u-tangent*u.dot(tangent)).normalized();vv=tangent.cross(uu).normalized()
        curr=[]
        for k in range(16):
            # D-shaped base arc maps to a round cross-section without a seam.
            a=math.pi*k/12 if k<=12 else math.pi+(k-12)*math.pi/4
            co=Vector(centers[j])+uu*math.cos(a)*radii[j][1]+vv*math.sin(a)*radii[j][0]
            # Inner horn vertices must also clear the domed skull; otherwise
            # the triangles adjoining the seam dip back through the crown.
            if j==1 and abs(co.x)<.25 and abs(co.y-.031)<.26:
                co.z=max(co.z,1.935)
            curr.append(len(vs));vs.append(tuple(co))
        for k in range(16):fs.append((prev[k],prev[(k+1)%16],curr[(k+1)%16],curr[k]));mi.append(0 if sign<0 else 1)
        prev=curr
    fs.append(tuple(reversed(prev)));mi.append(0 if sign<0 else 1)
hat=mesh('Continuous rounded jester cap',vs,fs,red);hat.data.materials.append(coal)
for p,idx in zip(hat.data.polygons,mi):p.material_index=idx
fix_normals(hat)
# Proper UVs: keep visible cloth pixel scale stable over front and rear.
uv=hat.data.uv_layers.active
for p in hat.data.polygons:
    for li in p.loop_indices:
        c=hat.data.vertices[hat.data.loops[li].vertex_index].co
        uv.data[li].uv=((c.x+.76)/1.52,(c.z-1.15)/1.10)
for i in range(N):
    a=vs[i];b=vs[(i+1)%N]
    segment('Cap edge binding',a,b,.010,.010,gold,5)
    p=Vector(a).lerp(Vector(b),.43);q=Vector(a).lerp(Vector(b),.59);p.z+=.013;q.z+=.029
    segment('Cap hand stitch',p,q,.004,.004,ivory,4)
# Central seam along the crown and back.
for i in (6,18):
    stitch_path('Cap seam',[vs[i],vs[N+i],vs[2*N+i]],gold,.004)
for sign in (-1,1):
    GROUP='HatBell.'+('R' if sign<0 else 'L')
    bell('Large cap bell',(sign*.646,-.083 if sign<0 else .137,1.82),.049)

# Retain the recognisable sceptre as its own movable object, beside the A-pose.
GROUP='Sceptre'
sa=(-.855,-.045,.065);sb=(-.885,-.045,1.205)
segment('Sceptre wooden shaft',sa,sb,.017,.016,wood,8)
for f in (.02,.77,.80,.83,.87,.91,.95):
    p=Vector(sa).lerp(Vector(sb),f);q=p+Vector((0,0,.014))
    segment('Sceptre bands',p,q,.024,.024,gold,8)
bell('Sceptre bottom bell',sa,.041)
ellipsoid('Sceptre carved head',(-.888,-.045,1.313),(.103,.093,.117),gold,12,8)
for xx in (-.039,.037):
    ellipsoid('Sceptre eye',(-.888+xx,-.126,1.327),(.029,.019,.037),ivory,8,6)
    box('Sceptre pupil',(-.884+xx,-.145,1.326),(.012,.003,.014),black)
box('Sceptre crooked mouth',(-.888,-.133,1.265),(.079,.013,.021),black)
for xx in (-.026,.013):box('Sceptre tooth',(-.888+xx,-.142,1.263),(.016,.01,.016),ivory)
for sign,mat in [(-1,red),(1,coal)]:
    sweep('Sceptre miniature cap',[(-.888+sign*.035,-.045,1.394),(-.888+sign*.084,-.045,1.483),(-.888+sign*.148,-.048,1.425)],[.068,.045,.009],mat,8,.85)
    bell('Sceptre miniature bell',(-.888+sign*.15,-.048,1.410),.019)

# Texture atlas: one material and one embedded image across all body parts.
materials=[skin,socket,inner_ear,red,coal,gold,ivory,black,wood,leather]
atlas=bpy.data.images.new('ZombieJester_V2_Atlas_256',width=256,height=256,alpha=True)
pixels=[0.0]*(256*256*4)
for idx,mat in enumerate(materials):
    im=next(n.image for n in mat.node_tree.nodes if n.type=='TEX_IMAGE')
    src=list(im.pixels);tx=(idx%4)*64;ty=(idx//4)*64
    for y in range(64):
        for x in range(64):
            # Copy a 60px inner sample with two-pixel texture padding.
            xx=min(61,max(2,x));yy=min(61,max(2,y))
            pixels[((ty+y)*256+tx+x)*4:((ty+y)*256+tx+x)*4+4]=src[(yy*64+xx)*4:(yy*64+xx)*4+4]
atlas.pixels.foreach_set(pixels);atlas.filepath_raw=str(OUT/'zombie-jester-atlas.png');atlas.file_format='PNG';atlas.save();atlas.pack()
atlasmat=bpy.data.materials.new('ZombieJester_V2_Atlas');atlasmat.use_nodes=True
bs=atlasmat.node_tree.nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.94;bs.inputs['Specular IOR Level'].default_value=.035
tex=atlasmat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=atlas;tex.interpolation='Closest'
atlasmat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
for o in parts:
    if o.type!='MESH':continue
    if not o.data.uv_layers:o.data.uv_layers.new()
    uv=o.data.uv_layers.active
    for p in o.data.polygons:
        mat=o.data.materials[p.material_index]
        idx=materials.index(mat)
        for li in p.loop_indices:
            u,v=uv.data[li].uv
            u=max(0,min(1,u));v=max(0,min(1,v))
            uv.data[li].uv=((idx%4*64+2.5+u*59)/256,(idx//4*64+2.5+v*59)/256)
        p.material_index=0
    o.data.materials.clear();o.data.materials.append(atlasmat)

# Consolidate by anatomical ownership for clean editing and future rigging.
groups={}
for o in parts:groups.setdefault(o.get('part_group','Torso'),[]).append(o)
final=[]
for name,obs in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]
    bpy.ops.object.join()
    o=bpy.context.object;o.name='ZJ2_'+name
    # Export explicit triangles for consistent normals between Blender and Unity.
    mod=o.modifiers.new('Low-poly triangles','TRIANGULATE')
    bpy.ops.object.modifier_apply(modifier=mod.name)
    final.append(o)
root=bpy.data.objects.new('ZombieJester_V2_ROOT',None);character.objects.link(root)
for o in final:o.parent=root
root['status']='Static A-pose model. Anatomical parts retained; not skinned or rigged.'
root['reference']='approved-turnaround.png'
root['forward']='-Y in Blender'

# Neutral studio and six real orthographic rotations of the same solid model.
def track(obj,p):obj.rotation_euler=(Vector(p)-obj.location).to_track_quat('-Z','Y').to_euler()
cams=[]
for name,angle in [('front',0),('three-quarter',45),('right',90),('back',180),('rear-three-quarter',135),('left',270)]:
    a=math.radians(angle)
    data=bpy.data.cameras.new('V2 Camera '+name);ob=bpy.data.objects.new('V2 Camera '+name,data);stage.objects.link(ob)
    ob.location=(math.sin(a)*7,-math.cos(a)*7,1.15);track(ob,(-.07,0,1.15));data.type='ORTHO';data.ortho_scale=2.60
    cams.append(ob)
data=bpy.data.cameras.new('V2 Camera hero');hero=bpy.data.objects.new('V2 Camera hero',data);stage.objects.link(hero)
hero.location=(3,-7,2.7);track(hero,(-.10,0,1.12));data.type='ORTHO';data.ortho_scale=2.72
scene.camera=hero
floor_mat=bpy.data.materials.new('V2 Studio warm slate');floor_mat.use_nodes=True
bs=floor_mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(.16,.175,.20,1);bs.inputs['Roughness'].default_value=1
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,.038));floor=bpy.context.object;floor.name='V2 Studio floor';move_to(floor,stage);floor.data.materials.append(floor_mat)
for name,loc,power,size,color in [('Key',(-3,-4,5),430,3.5,(1,.94,.85)),('Fill',(4,-2,3),150,4,(.80,.87,1)),('Rim',(1,3,4),500,3,(.90,.93,1))]:
    ld=bpy.data.lights.new('V2 '+name,'AREA');ld.energy=power;ld.shape='DISK';ld.size=size;ld.color=color
    ob=bpy.data.objects.new('V2 '+name,ld);stage.objects.link(ob);ob.location=loc;track(ob,(0,0,1))
world=bpy.data.worlds.new('V2 World');world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.17,.19,.23,1);world.node_tree.nodes['Background'].inputs[1].default_value=.4;scene.world=world
scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
scene.render.resolution_x=1050;scene.render.resolution_y=1150;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.view_settings.view_transform='Standard'
scene.render.filepath=str(OUT/'preview.png')
# Physical game scale: a short character, about 1.35m including the hat.
root.scale=(.6,.6,.6)
for ob in stage.objects:
    ob.location*=.6
    if ob.type=='CAMERA':ob.data.ortho_scale*=.6
    if ob.type=='LIGHT':ob.data.energy*=.36;ob.data.size*=.6
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
for o in final:o.select_set(True)
root.select_set(True);bpy.context.view_layer.objects.active=final[0]
bpy.ops.export_scene.gltf(filepath=str(OUT/'zombie-jester-v2.glb'),export_format='GLB',use_selection=True,use_active_scene=True,export_cameras=False,export_lights=False)
bpy.ops.export_scene.fbx(filepath=str(OUT/'zombie-jester-v2.fbx'),use_selection=True,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True)
corners=[o.matrix_world@Vector(c) for o in final for c in o.bound_box]
height=max(c.z for c in corners)-min(c.z for c in corners)
stats={'triangles':sum(len(o.data.polygons) for o in final),'meshes':len(final),'materials':1,'atlas':'256x256 nearest-neighbor','height_m':round(height,3),'rigged':False,'pose':'relaxed A-pose','source':'approved-turnaround.png'}
(OUT/'model-info.json').write_text(json.dumps(stats,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'zombie-jester-v2.blend'))
bpy.ops.render.render(write_still=True,scene=scene.name)
for cam in cams:
    scene.camera=cam;scene.render.filepath=str(OUT/(cam.name.replace('V2 Camera ','')+'.png'))
    bpy.ops.render.render(write_still=True,scene=scene.name)
print('ZOMBIE_V2_DONE '+json.dumps(stats))
