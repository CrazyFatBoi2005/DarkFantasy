"""Create a static, textured PSX jester zombie in a separate Blender scene.
Run inside Blender. All generated files are siblings of this script.
"""
import bpy, math, random, json
from mathutils import Vector
from pathlib import Path

OUT = Path(__file__).resolve().parent
rng = random.Random(184)
scene = bpy.data.scenes.new('Zombie Jester - PSX Concept')
bpy.context.window.scene = scene
character = bpy.data.collections.new('CHARACTER | Zombie Jester')
scene.collection.children.link(character)
stage = bpy.data.collections.new('STUDIO | cameras and lights')
scene.collection.children.link(stage)
parts = []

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

skin = material('skin-sage', (.46,.52,.29), .10)
socket = material('skin-shadow', (.29,.34,.17), .08)
inner_ear = material('ear-inner', (.37,.40,.22), .08)
red = material('cloth-wine', (.32,.105,.12), .24)
coal = material('cloth-charcoal', (.115,.12,.105), .25)
gold = material('brass-ochre', (.48,.36,.115), .18)
ivory = material('eye-ivory', (.91,.85,.57), .035)
black = material('face-ink', (.025,.026,.018), .02)
wood = material('staff-wood', (.21,.135,.075), .25)
leather = material('belt-leather', (.16,.11,.065), .20)

def move_to(obj, collection):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    collection.objects.link(obj)

def finish(obj, name, mat, uv=True):
    obj.name = name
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

# Short legs and outward curling shoes.
for s,label,mat in [(-1,'L',red),(1,'R',coal)]:
    segment('Leg '+label,(s*.145,0,.20),(s*.13,0,.52),.083,.105,coal)
    segment('Ankle cuff '+label,(s*.145,0,.205),(s*.145,0,.267),.117,.096,mat)
    segment('Ankle gold hem '+label,(s*.145,0,.203),(s*.145,0,.215),.12,.118,gold)
    ellipsoid('Shoe heel '+label,(s*.155,-.052,.105),(.126,.172,.101),mat,10,6)
    sweep('Curled shoe '+label,
          [(s*.17,-.105,.108),(s*.29,-.15,.095),(s*.40,-.17,.105),(s*.46,-.17,.18),(s*.44,-.17,.246),(s*.38,-.17,.248)],
          [.112,.102,.073,.05,.031,.009],mat,8,.85)
    bell('Shoe bell '+label,(s*.378,-.17,.231),.023)

# Motley tunic, split into alternating angular fabric panels.
tunic=ellipsoid('Motley tunic', (0,.015,.675),(.255,.168,.288),red,12,8)
tunic.data.materials.append(coal)
for p in tunic.data.polygons:
    c=p.center
    if c.x*c.z>0: p.material_index=1

# Triangular pointed skirt and collar, with brass outlines.
def ruff(name,z,radius,length,count):
    for i in range(count):
        a=2*math.pi*i/count
        da=math.pi/count*.89
        vs=[(math.cos(a-da)*radius,math.sin(a-da)*radius*.72,z),
            (math.cos(a+da)*radius,math.sin(a+da)*radius*.72,z),
            (math.cos(a)*radius*1.16,math.sin(a)*radius*.84,z-length)]
        mesh(name+' panel '+str(i),vs,[(0,1,2)],red if i%2 else coal)
        for j in (0,1):
            segment(name+' piping',vs[j],vs[2],.006,.004,gold,5)
        bell(name+' bell '+str(i),vs[2],.016 if name=='Skirt' else .018)
ruff('Skirt',.52,.248,.12,10)
ruff('Collar',.983,.275,.17,10)

# Belt and skull buckle.
belt=segment('Waist belt',(0,.01,.572),(0,.01,.637),.252,.252,leather,12)
belt.scale.y=.70
for zz in (.578,.631):
    o=segment('Belt stitching',(0,.01,zz),(0,.01,zz+.009),.253,.253,gold,12)
    o.scale.y=.706
ellipsoid('Skull buckle',(0,-.179,.607),(.059,.024,.05),gold,8,6)
for x in (-.022,.022):
    ellipsoid('Buckle eye',(x,-.203,.618),(.013,.004,.015),black,6,4)
for x in (-.024,0,.024):
    box('Buckle tooth',(x,-.195,.565),(.014,.019,.021),gold)

# Relaxed bent arms, deliberately separate parts for later rigging.
for s,label,mat in [(-1,'L',red),(1,'R',coal)]:
    a=(s*.21,0,.87);b=(s*.37,-.012,.765);c=(s*.49,-.053,.66)
    segment('Upper sleeve '+label,a,b,.121,.103,coal)
    segment('Sleeve '+label,b,c,.105,.117,mat)
    v=Vector(c)-Vector(b)
    e=Vector(c)-v.normalized()*.033
    segment('Sleeve hem '+label,e,c,.121,.121,gold)
    hand=ellipsoid('Hand '+label,(s*.545,-.065,.583),(.117,.09,.126),skin,8,6)
    ellipsoid('Thumb '+label,(s*.468,-.134,.611),(.05,.043,.071),skin,8,5)
    # Two pixel-like crease marks, not individual high-poly fingers.
    for dz in (-.029,.017):
        box('Finger crease '+label,(s*.55,-.153,.58+dz),(.09,.003,.008),socket)

# Main enormous head and readable face.
head=ellipsoid('Head',(0,0,1.397),(.49,.353,.445),skin,16,12)
head['design_note']='Oversized PSX head; independent mesh for a future head bone.'
for s,label in [(-1,'L'),(1,'R')]:
    vs=[(s*.408,-.005,1.49),(s*.657,-.04,1.59),(s*.585,-.065,1.335),(s*.429,-.025,1.30),
        (s*.48,.087,1.43)]
    mesh('Pointed ear '+label,vs,[(0,1,2,3),(0,4,1),(1,4,2),(2,4,3),(3,4,0)],skin)
    mesh('Ear inner '+label,[(s*.462,-.026,1.461),(s*.601,-.06,1.53),(s*.552,-.08,1.366)],[(0,1,2)],inner_ear)

for x,z,sx,sz,label in [(-.185,1.48,.147,.165,'L'),(.183,1.439,.117,.133,'R')]:
    ellipsoid('Eye socket '+label,(x,-.309,z),(sx*1.14,.049,sz*1.12),socket,10,8)
    ellipsoid('Ivory eye '+label,(x,-.349,z),(sx,.052,sz),ivory,10,8)
    box('Square pupil '+label,(x+.018,-.402,z-.012),(.032,.008,.040),black)

mesh('Nose', [(-.037,-.337,1.329),(.037,-.337,1.329),(0,-.366,1.397),(0,-.401,1.321)],
     [(0,2,3),(2,1,3),(0,3,1)],skin)
for s in (-1,1):
    mesh('Nostril',[(s*.009,-.404,1.325),(s*.031,-.379,1.33),(s*.018,-.385,1.354)],[(0,1,2)],black)

def face_y(x,z,extra=.004):
    return -.353*math.sqrt(max(.05,1-(x/.49)**2-((z-1.397)/.445)**2))-extra
mouth=[(-.20,1.206),(-.12,1.181),(0,1.169),(.12,1.189),(.20,1.221),(.135,1.13),(0,1.107),(-.125,1.145)]
vs=[(x,face_y(x,z,.012),z) for x,z in mouth]
mesh('Crooked smile',vs,[tuple(range(len(vs)))],black)
box('Little tooth',(-.057,face_y(-.057,1.16,.023),1.159),(.043,.023,.043),ivory)
t=box('Long tooth',(.072,face_y(.072,1.14,.033),1.133),(.052,.028,.089),ivory)
t.rotation_euler.y=-.13

# Fitted two-color cap follows the upper skull, with sweeping drooping horns.
vs=[];n=16
for z,rx,ry in [(1.72,.405,.287),(1.837,.32,.235),(1.89,.20,.16)]:
    for i in range(n):
        a=i*math.tau/n
        vs.append((math.cos(a)*rx,math.sin(a)*ry,z))
fs=[]
for j in range(2):
    for i in range(n):fs.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
fs.append(tuple(range(2*n,3*n)))
cap=mesh('Jester cap base',vs,fs,red)
cap.data.materials.append(coal)
for p in cap.data.polygons:
    if p.center.x>0:p.material_index=1
for s,label,mat in [(-1,'L',red),(1,'R',coal)]:
    sweep('Drooping hat horn '+label,
          [(s*.18,.015,1.82),(s*.32,.016,2.027),(s*.50,.008,2.13),(s*.60,-.005,2.02),(s*.658,-.029,1.85)],
          [.247,.192,.129,.081,.016],mat,8,.85)
    bell('Hat bell '+label,(s*.658,-.029,1.822),.052)
# Zigzag brass edge around cap, front and back.
for i in range(32):
    a=i*math.tau/32;b=(i+1)*math.tau/32
    z1=1.715+(.018 if i%2 else 0);z2=1.715+(.018 if (i+1)%2 else 0)
    segment('Cap hem',(.41*math.cos(a),.293*math.sin(a),z1),(.41*math.cos(b),.293*math.sin(b),z2),.006,.006,gold,4)

# Jester sceptre, positioned through the left grip.
sa=(-.605,-.12,.29);sb=(-.754,-.12,1.243)
segment('Sceptre shaft',sa,sb,.017,.014,wood,8)
for f in (.03,.48,.52,.56,.90,.94,.98):
    p=Vector(sa).lerp(Vector(sb),f)
    q=p+(Vector(sb)-Vector(sa)).normalized()*.012
    segment('Sceptre brass band',p,q,.023,.023,gold,8)
bell('Sceptre pommel',sa,.037)
cx,cy,cz=-.763,-.12,1.34
ellipsoid('Sceptre little head',(cx,cy,cz),(.112,.084,.118),gold,10,8)
for dx in (-.040,.039):
    ellipsoid('Sceptre eye',(cx+dx,cy-.074,cz+.018),(.031,.014,.036),ivory,8,6)
    box('Sceptre pupil',(cx+dx+.006,cy-.089,cz+.018),(.01,.003,.015),black)
box('Sceptre smile',(cx,cy-.079,cz-.047),(.078,.006,.014),black)
for dx in (-.021,.016):box('Sceptre teeth',(cx+dx,cy-.084,cz-.045),(.014,.006,.01),ivory)
for s,mat in [(-1,red),(1,coal)]:
    sweep('Sceptre hat',[(cx+s*.04,cy,cz+.09),(cx+s*.10,cy,cz+.181),(cx+s*.15,cy,cz+.12)],
          [.065,.038,.006],mat,6,.8)
    bell('Sceptre tiny bell',(cx+s*.15,cy,cz+.102),.018)

# Parent to one clean root; no changes to the pre-existing scene objects.
root=bpy.data.objects.new('ZombieJester_ROOT',None)
character.objects.link(root)
for o in parts:o.parent=root
root['asset_type']='Static textured concept model; no skinning or animation.'
root['reference']='reference.png'
root['forward']='-Y in Blender; GLB exporter converts to glTF coordinates.'

def track(obj,target):obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()
def camera(name,loc,target,ortho):
    data=bpy.data.cameras.new(name);o=bpy.data.objects.new(name,data);stage.objects.link(o)
    o.location=loc;data.type='ORTHO';data.ortho_scale=ortho;track(o,target);return o
cam=camera('Camera - three quarter',(2.25,-7,2.55),(-.055,0,1.08),2.72)
camera('Camera - front',(0,-7,1.18),(-.05,0,1.18),2.64)
camera('Camera - back',(2.5,6,2.5),(0,0,1.10),2.70)
scene.camera=cam
floor_mat=bpy.data.materials.new('Studio slate');floor_mat.diffuse_color=(.054,.067,.093,1)
floor_mat.use_nodes=True
floor_mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.054,.067,.093,1)
floor_mat.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=1
bpy.ops.mesh.primitive_plane_add(size=200, location=(0,0,-.012))
floor=bpy.context.object;floor.name='Studio floor';move_to(floor,stage);floor.data.materials.append(floor_mat)
for name,loc,power,size,color in [('Key',(-3,-4,6),450,4,(1,.90,.74)),('Fill',(4,-2,3),220,4,(.73,.82,1)),('Rim',(0,3,4),500,3,(.84,.87,1))]:
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size;data.color=color
    ob=bpy.data.objects.new(name,data);stage.objects.link(ob);ob.location=loc;track(ob,(0,0,1))
world=bpy.data.worlds.new('Slate World');world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.12,.145,.19,1)
world.node_tree.nodes['Background'].inputs[1].default_value=.4
scene.world=world
scene.render.engine='CYCLES';scene.cycles.samples=32
scene.cycles.use_denoising=True
scene.render.resolution_x=1000;scene.render.resolution_y=1100;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.render.filepath=str(OUT/'preview.png')
scene.view_settings.view_transform='Standard'

# Model exports contain only the character, never the studio.
bpy.ops.object.select_all(action='DESELECT')
for ob in parts:ob.select_set(True)
root.select_set(True)
bpy.context.view_layer.objects.active=head
for area in (bpy.context.screen.areas if bpy.context.screen else []):
    if area.type=='VIEW_3D':
        area.spaces.active.region_3d.view_perspective='CAMERA'
        area.spaces.active.shading.type='MATERIAL'
bpy.ops.export_scene.gltf(filepath=str(OUT/'zombie-jester.glb'),export_format='GLB',use_selection=True,use_active_scene=True,export_cameras=False,export_lights=False)
bpy.ops.export_scene.fbx(filepath=str(OUT/'zombie-jester.fbx'),use_selection=True,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True)
tris=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in parts if o.type=='MESH')
stats={'meshes':len(parts),'triangles':tris,'height_m':round(max((o.matrix_world@Vector(c)).z for o in parts for c in o.bound_box),3),
       'materials':10,'textures':'64x64 nearest-neighbor','rigged':False,'source':'reference.png'}
(OUT/'model-info.json').write_text(json.dumps(stats,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'zombie-jester.blend'))
print('ZOMBIE_JESTER_DONE '+json.dumps(stats))
