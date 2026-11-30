"""Bake Blender 5.2: blender -b --python creatures.py -- <repo> <artifact-output> <master-output>."""
import json, math, re, struct, sys
from pathlib import Path
import bpy, numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree
from math import sin, cos, pi, tau

size = 64
palette = ['514039','776055','9b8068','645347','a58f73','bdab8c','d2bea0','3c3029','968166',
           'c29e54','271f1d','d9c48b','534437','715343','a06c4b','673e34','944a38','c07a53',
           '433b32','6d5540','b29a70','a2865b','342a22','e2ca94','8c5c3f','51432f']

def V(x,y,z):
    return Vector((x,-y,z))  # use longitudinal +forward meters in authoring tables

def smooth(a,b,t):
    t=max(0,min(1,(t-a)/(b-a)))
    return t*t*(3-2*t)

defs={
'Owlbear': {
 'part':3,'length':1.32,'scale':1.22,'pivot':(.018,-.06), 'body':V(0,-.17,.50),
 'bones': [('Head','Body',(0,.27,.62),(0,.59,.64)),
           ('LowerBill','Head',(0,.504,.575),(0,.614,.560)),
           ('RibL','Body',(.19,-.13,.46),(.2,.16,.46)),('RibR','Body',(-.19,-.13,.46),(-.2,.16,.46))],
 'legs': [
 ('ForeL',(.19,.11,.51),(.24,.10,.26),(.24,.18,.07),(.24,.29,.04),(.15,.02,-.10),0),
 ('ForeR',(-.20,.11,.51),(-.25,.10,.26),(-.25,.18,.07),(-.25,.29,.04),(-.16,.02,-.10),.50),
 ('HindL',(.23,-.46,.47),(.25,-.39,.24),(.25,-.54,.065),(.25,-.42,.04),(.04,.17,-.22),.75),
 ('HindR',(-.24,-.46,.47),(-.25,-.39,.24),(-.25,-.54,.065),(-.25,-.42,.04),(-.04,.17,-.22),.25)],
 'walk':(36,.18,.07), 'idle':78,'variation':58,'turn':29,
},
'Cockatrice': {
 'part':2,'length':1.16,'scale':1.28,'pivot':(-.006,.035), 'body':V(0,.15,.31),
 'bones':[('Neck','Body',(0,.31,.34),(0,.39,.56)),('Head','Neck',(0,.40,.54),(0,.52,.64)),('Comb','Head',(0,.395,.698),(0,.402,.786)),
          ('WingL','Body',(.09,.24,.36),(.14,-.07,.23)),('WingR','Body',(-.09,.24,.36),(-.14,-.07,.23)),
          ('Tail1','Body',(.005,-.12,.22),(-.055,-.32,.09)),
          ('Tail2','Tail1',(-.055,-.32,.09),(-.062,-.47,.069)),
          ('Tail3','Tail2',(-.062,-.47,.069),(.18,-.57,.123))],
 'legs':[
 ('LegL',(.054,.248,.29),(.057,.132,.145),(.058,.174,.039),(.057,.31,.019),(.01,-.20,-.04),0),
 ('LegR',(-.044,.242,.29),(-.045,.134,.148),(-.047,.186,.040),(-.046,.31,.021),(-.01,-.20,-.04),.50)],
 'walk':(21,.15,.072), 'idle':60,'variation':42,'turn':22,
},
'RustMonster': {
 'part':1,'length':1.46,'scale':1.27,'pivot':(0,-.09), 'body':V(0,-.18,.30),
 'bones':[('Head','Body',(0,.17,.29),(0,.35,.247)),('Tail','Body',(0,-.44,.257),(0,-.72,.268))],
 'legs':[],
 'walk':(27,.126,.052),'idle':70,'variation':56,'turn':26,
}}
for side,s in [('L',1),('R',-1)]:
    for i,(xs,ys,zs) in enumerate([((.095,.166,.170),(.151,.137,.170),(.21,.105,.02)),((.108,.201,.217),(.047,.056,.089),(.238,.113,.017)),
          ((.12,.233,.254),(-.197,-.190,-.173),(.248,.112,.018)),((.091,.196,.222),(-.405,-.463,-.462),(.218,.119,.020))]):
        defs['RustMonster']['legs'].append((f'Leg{i+1}{side}',(xs[0]*s,ys[0],zs[0]),(xs[1]*s,ys[1],zs[1]),
            (xs[2]*s,ys[2],zs[2]),((xs[2]+.034)*s,ys[2]+.04,.008),(.18*s,-.03,-.05), (.5*((i+(s<0))%2)+.14*i)%1))
    defs['RustMonster']['bones'].extend([
        (f'Feeler{side}1','Head',(.053*s,.329,.242),(.114*s,.489,.316)),
        (f'Feeler{side}2',f'Feeler{side}1',(.114*s,.489,.316),(.183*s,.64,.286)),
        (f'Feeler{side}3',f'Feeler{side}2',(.183*s,.64,.286),(.215*s,.797,.189))])

def read_mesh(name,cfg):
    raw=(source/f"Generated/Animals/Animals_Part0{cfg['part']}.asset").read_text()
    vs=list(struct.iter_unpack('<8f',bytes.fromhex(re.search(r'_typelessdata: ([a-f0-9]+)',raw)[1])))
    fs=list(struct.iter_unpack('<3H',bytes.fromhex(re.search(r'm_IndexBuffer: ([a-f0-9]+)',raw)[1])))
    lo=list(map(min,zip(*vs))); hi=list(map(max,zip(*vs))); ratio=cfg['length']/(hi[2]-lo[2]); center=(hi[2]+lo[2])*.5
    verts=[V(x*ratio,(z-center)*ratio,(y-lo[1])*ratio) for x,y,z,*_ in vs]
    tex=[(v[6],v[7]) for v in vs]
    # The stock single centre feeler is replaced by the two independently articulated feelers.
    fs=[(c,b,a) for a,b,c in fs if name!='RustMonster' or max(-verts[j].y for j in (a,b,c))<.352]
    keep=sorted(set(j for face in fs for j in face)); remap={j:i for i,j in enumerate(keep)}
    verts=[verts[j] for j in keep]; tex=[tex[j] for j in keep]; fs=[tuple(remap[j] for j in f) for f in fs]
    for v in verts:
        x,y,z=v.x,-v.y,v.z
        if name=='Owlbear' and y>.21:
            h=smooth(.21,.59,y)
            v.x=(x+.065*h)*(1-.29*h)
            v.y+=.102*smooth(.42,.66,y)
        if name=='Owlbear' and z<.19:
            v.x += math.copysign(.025*smooth(.19,.035,z),x)
        if name=='Cockatrice' and y>.32 and z>.54:
            v.z+=.026*smooth(.55,.74,z)
    return verts,fs,tex

def dist(p,a,b):
    d=b-a
    return (p-(a+d*max(0,min(1,(p-a).dot(d)/d.length_squared)))).length

def rig_weights(name,p,bones,legs):
    x,y,z=p.x,-p.y,p.z
    side='L' if x>=0 else 'R'
    best=min((leg for leg in legs if leg[0].endswith(side)),key=lambda leg:min(
        dist(p,leg[1],leg[2]),dist(p,leg[2],leg[3]),dist(p,leg[3],leg[4])))
    leg,h,k,a,t,_,_=best
    if name=='Owlbear':
        wt=smooth(.61,.25,z)*smooth(.048,.155,abs(x)) * (1-.92*smooth(.29,.48,y))
        wt=max(wt,smooth(.113,.036,z)*smooth(.031,.065,abs(x)))
        head=smooth(.23,.43,y)*smooth(.33,.53,z)
        breath=smooth(.118,.263,abs(x))*smooth(.28,.51,z)*smooth(.79,.64,z)*smooth(-.48,-.31,y)*smooth(.34,.17,y)
        base={'Body':(1-head)*(1-breath), 'Head':head, 'Rib'+side:breath*(1-head)}
    elif name=='Cockatrice':
        wt=smooth(.30,.145,z)*smooth(-.052,.11,y)
        neck=smooth(.286,.418,y)*smooth(.26,.38,z)
        neck=max(neck,smooth(.421,.57,z)*smooth(.178,.280,y))
        head=smooth(.493,.609,z)
        comb=smooth(.692,.76,z)*smooth(.065,.029,abs(x))
        tail=smooth(-.08,-.26,y)
        tw1=smooth(-.255,-.362,y); tw2=smooth(-.40,-.53,y)
        wing=smooth(.069,.127,abs(x))*smooth(.18,.28,z)*(1-neck)*(1-tail)
        base={'Body':max(0, 1-neck-tail-wing), 'Neck':neck*(1-head), 'Head':neck*head*(1-comb), 'Comb':neck*head*comb,
              'Wing'+side:wing, 'Tail1':tail*(1-tw1), 'Tail2':tail*tw1*(1-tw2), 'Tail3':tail*tw1*tw2}
    else:
        wt=smooth(.255,.128,z)*smooth(.072,.132,abs(x))
        head=smooth(.215,.332,y)
        tail=smooth(-.43,-.58,y)*.91
        base={'Body':max(0,1-head-tail),'Head':head,'Tail':tail}
    # A weld across donor UV splits is achieved by solving each coincident vertex by position.
    # Deliberate component weights have already been assigned for the new face and feelers.
    lower=smooth(k.z+.065,k.z-.057,z)
    paw=smooth(a.z+.026,a.z-.021,z)
    clean={b:w*(1-wt) for b,w in base.items()}
    clean.update({leg+'Upper':wt*(1-lower),leg+'Lower':wt*lower*(1-paw),leg+'Paw':wt*lower*paw})
    return clean

def shape_builder(verts,fs,colour,weights):
    def append(points,faces,col,w):
        o=len(verts); verts.extend(points); fs.extend(tuple(o+i for i in face) for face in faces)
        colour.extend(col if isinstance(col,list) else [col]*len(faces))
        weights.extend(w if isinstance(w,list) else [w]*len(points))
    return append

def relief(add,center,radii,axis,ringcols,bone,steps=12):
    """Shallow faceted convex form from the back towards the tip."""
    c=V(*center); n=V(*axis).normalized(); r=Vector((0,0,1)).cross(n).normalized(); u=n.cross(r)
    pts=[]; polys=[]; cols=[]
    for sc,d,idx in radii:
        pts.extend(c+sc*(r*cos(tau*i/steps)+u*sin(tau*i/steps)*.91)+n*d for i in range(steps))
    for j in range(len(radii)-1):
        for i in range(steps):
            a=j*steps+i; b=j*steps+(i+1)%steps
            polys.append((a,b,b+steps,a+steps))
            col=ringcols[j]
            cols.append((col+(1 if i in (2,3,4,8,9,10) else 0)) if isinstance(col,int) else col[i%len(col)])
    polys.append(tuple(reversed(range(steps))));cols.append(ringcols[0][0] if isinstance(ringcols[0],list) else ringcols[0])
    polys.append(tuple(range((len(radii)-1)*steps,len(radii)*steps)));cols.append(radii[-1][2])
    add(pts,polys,cols,{bone:1})

def detail(name,add,donor):
    if name=='Owlbear':
        # The ruff and the owl's forward-set facial disks follow the same head bone as the skull.
        for side in (-1,1):
            relief(add,(.137*side,.447,.642),[(.185,-.063,3),(.174,.035,4),(.135,.077,5),(.071,.083,5)],
               (.27*side,1,.067),[3,[4,5,5,6,6,5,4,4,3,4,4,5],4],'Head')
            relief(add,(.132*side,.529,.682),[(.065,-.010,7),(.047,.006,9),(.027,.011,10)],
               (.26*side,1,.04),[[7],[8]],'Head',10)
            relief(add,(.123*side,.544,.700),[(.012,-.003,11),(.009,.001,11)],
               (.26*side,1,.04),[[11]],'Head',7)
            feather=[]
            for i in range(4):
                xx=side*(.105+i*.032)
                feather.append([V(xx,.494-i*.012,.54+i*.007),V(xx+.037*side,.458-i*.011,.545+i*.009),
                                V(xx+.019*side,.517-i*.025,.48+i*.004),V(xx+.013*side,.509-i*.014,.541+i*.01)])
            for ps in feather:
                add(ps,[(0,1,3),(1,2,3),(2,0,3),(0,2,1)],[4,3,4,3],{'Head':1})
        add([V(0,.539,.694),V(-.070,.553,.642),V(.070,.553,.642),V(-.048,.612,.630),
             V(.048,.612,.630),V(0,.638,.612),V(0,.614,.543),V(0,.556,.565)],
             [(0,2,4),(0,4,5),(0,5,3),(0,3,1),(1,3,7),(2,7,4),(3,5,6),(4,6,5),(3,6,7),(4,7,6),(1,7,2),(0,1,2)],
             [14,21,20,21,13,13,12,12,10,10,10,13],{'Head':1})
        add([V(-.037,.519,.572),V(.037,.519,.572),V(.038,.588,.559),V(0,.614,.554),V(-.038,.588,.559),
             V(-.023,.542,.545),V(.023,.542,.545),V(0,.599,.536)],
            [(0,2,1),(0,4,3),(0,3,2),(0,5,4),(1,2,6),(2,7,6),(2,3,7),(3,4,7),(4,5,7),(5,6,7),(0,1,6,5)],
            [10,13,13,7,7,7,13,7,7,7,7],{'LowerBill':1})
    elif name=='Cockatrice':
        # A physically serrated comb reinforces the inherited crest; an eye is recessed behind the beak.
        ps=[V(-.013,.298,.700),V(-.013,.332,.786),V(-.012,.365,.74),V(-.012,.395,.799),
            V(-.013,.430,.747),V(-.015,.452,.776),V(-.015,.487,.706),V(-.014,.385,.680)]
        ps += [Vector((-p.x,p.y,p.z)) for p in ps]
        fs=[(0,7,2),(0,2,1),(2,7,4),(2,4,3),(4,7,6),(4,6,5)]
        fs+= [tuple(i+8 for i in reversed(f)) for f in fs[:]]
        fs+=[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)]
        add(ps,fs,[16,15,16,17,16,17]*2+[15,17,15,17,15,16,15,15],{'Comb':1})
        for s in (-1,1):
            # Establish the socket on the actual rest surface: the donor's narrow skull is asymmetric.
            ray = V(-s,-.22,0).normalized()
            hit, normal, _, _ = donor.ray_cast(V(.26*s,.493,.631),ray,.32)
            if hit is None:
                raise ValueError('Missing Cockatrice eye surface')
            n = (normal + V(s,.2,.06)).normalized()
            if n.x*s < .30: n = V(s,.2,.0).normalized()
            relief(add,(hit.x,-hit.y,hit.z),[(.018,-.008,15),(.017,.0018,9),(.0082,.004,10)],
                   (n.x,-n.y,n.z),[[15],[9]],'Head',8)
    else:
        for side,s in [('L',1),('R',-1)]:
            centers=[V(.053*s,.329,.242),V(.079*s,.407,.281),V(.114*s,.489,.316),V(.151*s,.575,.315),
                     V(.183*s,.64,.286),V(.2*s,.733,.243),V(.215*s,.797,.189),V(.217*s,.805,.183)]
            radii=[.02,.0175,.014,.013,.0125,.017,.013,.004]
            names=[('Head',f'Feeler{side}1',.25),(f'Feeler{side}1',None,0),(f'Feeler{side}1',f'Feeler{side}2',.5),
                   (f'Feeler{side}2',None,0),(f'Feeler{side}2',f'Feeler{side}3',.5),(f'Feeler{side}3',None,0),
                   (f'Feeler{side}3',None,0),(f'Feeler{side}3',None,0)]
            points=[]; faces=[]; cols=[]; weights=[]
            ring=6
            for i,(p,r) in enumerate(zip(centers,radii)):
                d=(centers[min(i+1,len(centers)-1)]-centers[max(0,i-1)]).normalized()
                u=d.cross(Vector((0,0,1))).normalized(); v=d.cross(u)
                first,second,t=names[i]; w={first:1-t}
                if second:w[second]=t
                for j in range(ring):
                    points.append(p+r*(u*cos(tau*j/ring)+v*sin(tau*j/ring)));weights.append(w)
            for i in range(len(centers)-1):
                for j in range(ring):
                    q=i*ring+j;k=i*ring+(j+1)%ring
                    faces.append((q,k,k+ring,q+ring));cols.append((24 if j in (0,4,5) else 21) if i<5 else (20 if j%2 else 17))
            faces.append(tuple(range((len(centers)-1)*ring,len(centers)*ring)));cols.append(21)
            add(points,faces,cols,weights)
        for s in (-1,1):
            relief(add,(.117*s,.274,.256),[(.024,-.011,22),(.019,.005,14),(.011,.012,7)],
                   (.87*s,.47,.03),[[22],[19]],'Head',8)

def make_image(name,mesh,donor_count,old_uv,colors,original):
    """Pack preserving UV edges and rasterize donor UVs into a separate 64 x 64 species atlas.
    The last eight texel rows are flat face-color swatches reserved for the authored forms.
    """
    coords=np.full((64,64,4),[.07,.055,.041,1.],np.float32)
    quality=np.full((64,64),-np.inf,np.float32)
    uv=mesh.uv_layers.active
    for poly in tuple(mesh.polygons)[:donor_count]:
        loops=list(poly.loop_indices)
        st=np.array([tuple(uv.data[i].uv) for i in loops])*64-.5
        uvds=np.array([old_uv[mesh.loops[i].vertex_index] for i in loops])
        points=np.array([tuple(mesh.vertices[mesh.loops[i].vertex_index].co) for i in loops])
        p,q,r=st
        M=np.array((q-p,r-p)).T
        if abs(np.linalg.det(M))<1e-8:continue
        inv=np.linalg.inv(M)
        for y in range(max(8,int(math.floor(st[:,1].min()-2))),min(64,int(math.ceil(st[:,1].max()+2))+1)):
            for x in range(max(0,int(math.floor(st[:,0].min()-2))),min(64,int(math.ceil(st[:,0].max()+2))+1)):
                b,c=inv@(np.array((x,y))-p); a=1-b-c
                # An interior pixel always wins; near-triangle samples fill mip padding.
                edge=min(a,b,c)*min(np.linalg.norm(M[:,0]),np.linalg.norm(M[:,1]))
                if edge< -1.52 or edge<quality[y,x]:continue
                w=np.clip((a,b,c),0,1);w/=sum(w)
                u,v=w@uvds
                src=original[min(original.shape[0]-1,max(0,int(v*original.shape[0]))),
                             min(original.shape[1]-1,max(0,int(u*original.shape[1])))][:3]
                px,py,pz=w@points
                if name=='RustMonster':
                    tint=np.array((1.24,.86,.62)) if pz>.37 else np.array((1.07,.90,.72))
                elif name=='Cockatrice':
                    tint=np.array((.89,1.02,.86)) if pz<.58 else np.array((1.14,.73,.55))
                else:
                    tint=np.array((1.16,1.05,.90))
                coords[y,x,:3]=np.minimum(src*tint+.008,1)
                quality[y,x]=edge
    # Background texels in the pack are filled by neighboring material instead of black.
    known=np.isfinite(quality)
    for step in range(9):
        ghost=coords.copy(); updated=known.copy()
        for axes in [(0,1),(0,-1),(1,1),(1,-1)]:
            candidates=np.roll(known,axes[1],axis=axes[0]) & ~updated
            candidates[:8]=False; candidates[-1]=False;candidates[:,0]=False;candidates[:,-1]=False
            ghost[candidates]=np.roll(coords,axes[1],axis=axes[0])[candidates]
            updated|=candidates
        coords,known=ghost,updated
    coords[8,:]=coords[9,:];coords[:,0]=coords[:,1];coords[:,-1]=coords[:,-2]
    for i,code in enumerate(palette):
        x=4*(i%16);y=4*(i//16)
        coords[y:y+4,x:x+4,:3]=[srgb_to_lin(int(code[j:j+2],16)/255) for j in (0,2,4)]
    for poly,col in zip(tuple(mesh.polygons)[donor_count:],colors):
        x=4*(col%16)+2;y=4*(col//16)+2
        for i in poly.loop_indices: uv.data[i].uv=(x/64,y/64)
    image=bpy.data.images.new(name+'_Atlas',64,64,alpha=False)
    image.pixels.foreach_set(coords.ravel())
    image.filepath_raw=str(out/(name+'.png'))
    image.file_format='PNG';image.save();image.pack()
    image.filepath_raw='//' + name + '.png'
    return image

def srgb_to_lin(c):
    return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4

def build_mesh(name,cfg):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.render.fps=24
    original_img=bpy.data.images.load(str(source/'Animals/Animals_base_color.png'))
    original=np.zeros(len(original_img.pixels),dtype=np.float32);original_img.pixels.foreach_get(original)
    original=original.reshape(original_img.size[1],original_img.size[0],4)
    verts,fs,old_uv=read_mesh(name,cfg)
    donor_count=len(fs)
    bones={b:(parent,V(*h),V(*t)) for b,parent,h,t in cfg['bones']}
    bones={'Body':('Floor',cfg['body'],cfg['body']+V(0,.31,.029)),**bones}
    legs=[(leg,V(*hip),V(*knee),V(*ankle),V(*toe),V(*bend),ph) for leg,hip,knee,ankle,toe,bend,ph in cfg['legs']]
    for leg,h,k,a,t,d,ph in legs:
        bones.update({leg+'Upper':('Body',h,k),leg+'Lower':(leg+'Upper',k,a),leg+'Paw':(leg+'Lower',a,t)})
    weights=[rig_weights(name,v,bones,legs) for v in verts];colors=[]
    donor=BVHTree.FromPolygons(verts,fs,all_triangles=True)
    detail(name,shape_builder(verts,fs,colors,weights),donor)
    mesh=bpy.data.meshes.new(name+'Geometry');mesh.from_pydata(verts,[],fs);mesh.update()
    obj=bpy.data.objects.new(name+'Skin',mesh);scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active=obj;obj.select_set(True)
    uv=mesh.uv_layers.new(name='UVMap')
    for poly in mesh.polygons:
        poly.select=poly.index<donor_count
        for i in poly.loop_indices:
            uv.data[i].uv=old_uv[mesh.loops[i].vertex_index] if poly.select else (.01,.01)
    # UV islands are already split on the source vertex stream. Pack only the donor before adding the compact swatches.
    scene.tool_settings.mesh_select_mode=(False,False,True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.uv.pack_islands(rotate=True, rotate_method='ANY', margin_method='FRACTION', margin=.018,
                            shape_method='CONCAVE', pin=False, merge_overlap=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    uv=mesh.uv_layers.active
    for poly in tuple(mesh.polygons)[:donor_count]:
        for idx in poly.loop_indices:
            u,v=uv.data[idx].uv;uv.data[idx].uv=((2+60*u)/64,(10+52*v)/64)
    image=make_image(name,mesh,donor_count,old_uv,colors,original)
    bpy.data.images.remove(original_img)
    mat=bpy.data.materials.new(name+'_Atlas');mat.use_nodes=True
    tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest'
    bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.92
    mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color']);mesh.materials.append(mat)
    shift=V(*cfg['pivot'],0);sc=cfg['scale']
    for v in mesh.vertices:v.co=(v.co-shift)*sc
    bpy.ops.object.select_all(action='DESELECT')
    armdata=bpy.data.armatures.new(name+'Skeleton');arm=bpy.data.objects.new(name+'Rig',armdata)
    scene.collection.objects.link(arm);bpy.context.view_layer.objects.active=arm;arm.select_set(True);arm.show_in_front=True
    bpy.ops.object.mode_set(mode='EDIT')
    b=armdata.edit_bones.new('Floor');b.head=(0,0,0);b.tail=(0,0,.15)
    for bone,(parent,h,t) in bones.items():
        b=armdata.edit_bones.new(bone);b.head=(h-shift)*sc;b.tail=(t-shift)*sc;b.parent=armdata.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    obj.parent=arm
    mod=obj.modifiers.new('GenericSkin','ARMATURE');mod.object=arm
    groups={bone:obj.vertex_groups.new(name=bone) for bone in bones}
    per_bone={bone:0 for bone in bones}
    for vi,w in enumerate(weights):
        w=sorted(((b,k) for b,k in w.items() if k>.002),key=lambda x:-x[1])[:4]
        total=sum(value for _,value in w)
        if total<.001:raise ValueError(f'{name} vertex {vi} is unweighted')
        for b,k in w:
            groups[b].add([vi],k/total,'REPLACE')
            if k/total>.05:per_bone[b]+=1
    assert all(per_bone.values()),(name,per_bone)
    return obj,arm,legs

def transform_pose(arm,poses,name,quat=None,location=None):
    pb=arm.pose.bones[name];p=pb.parent
    rest=pb.bone.matrix_local
    base=rest if p is None else poses[p.name]@p.bone.matrix_local.inverted()@rest
    if location is not None:
        q=quat or base.to_quaternion()
        matrix=Matrix.Translation(location)@q.to_matrix().to_4x4()
        pb.matrix_basis=base.inverted()@matrix
    else:
        pb.matrix_basis=quat.to_matrix().to_4x4() if quat else Matrix.Identity(4)
        matrix=base@pb.matrix_basis
    poses[name]=matrix

def orient(arm,poses,name,start,end):
    b=arm.data.bones[name]
    delta=(b.tail_local-b.head_local).rotation_difference(end-start)
    transform_pose(arm,poses,name,delta@b.matrix_local.to_quaternion(),start)

def foot_pose(arm,poses,leg,ankle,hint):
    upper,lower,paw=(leg+'Upper',leg+'Lower',leg+'Paw')
    bh=arm.data.bones[upper];bk=arm.data.bones[lower];ba=arm.data.bones[paw]
    hip=poses['Body']@arm.data.bones['Body'].matrix_local.inverted()@bh.head_local
    d=ankle-hip
    r=d.normalized();la=bh.length;lb=bk.length
    ds=min(la+lb-.0004,max(abs(la-lb)+.0004,d.length))
    n=hint-r*hint.dot(r)
    l=(la**2-lb**2+ds*ds)/(2*ds)
    knee=hip+r*l+n.normalized()*math.sqrt(max(0,la**2-l*l))
    ankle=hip+r*ds
    orient(arm,poses,upper,hip,knee);orient(arm,poses,lower,knee,ankle)
    transform_pose(arm,poses,paw,ba.matrix_local.to_quaternion(),ankle)

def axis_quat(b,rot):
    q=Quaternion()
    for n,val in enumerate(rot):
        a=Vector(tuple(1. if i==n else 0 for i in range(3)))
        q=q@Quaternion(b.bone.matrix_local.to_quaternion().inverted()@a,val*pi/180)
    return q

def peak(age, center, length):
    progress = abs(age-center) / length
    return cos(progress*pi*.5)**2 if progress < 1 else 0.


def first_species_action(name, kind, age, progress, activity):
    """Add species gestures over the existing motion. Offsets are model-space meters."""
    body = Vector()
    bones = {}
    feet = {}
    if name == 'Owlbear':
        # A small opposed rib translation reads as breathing without moving or scaling the floor.
        breath = .017 * (.5 - .5 * cos(progress*tau))
        bones.update(RibL=V(breath,0,0), RibR=V(-breath,0,0))
        if kind == 'Inspect':
            breathe = peak(age,.625,.28)
            turn = peak(age,.80,.72)
            activity['Head'] = (-13*breathe, -2*turn, -20*turn)
            activity['LowerBill'] = (25*breathe,0,0)
            bones['RibL'] += V(.016*breathe,0,0)
            bones['RibR'] += V(-.016*breathe,0,0)
        elif kind == 'ReleaseReady':
            reach = peak(age,.25,.24)
            body += V(.016*reach,.033*reach,-.029*reach)
            activity['Head'] = (15*reach,0,-5*reach)
            feet['ForeL'] = V(0,.102*reach,.067*reach)
        elif kind == 'PenVariation':
            first = peak(age,.80,.35)
            second = peak(age,1.64,.42)
            scratch = first + second
            body += V(-.027*scratch,.030*scratch,-.042*scratch)
            activity['Head'] = (16*scratch,0,8*scratch)
            feet['ForeR'] = V(-.02*scratch,.14*first+.11*second,.063*scratch)
    elif name == 'Cockatrice':
        if kind == 'Inspect':
            stretch = peak(age,.54,.47)
            recover = peak(age,1.07,.39)
            bones['Neck'] = V(0,.077*stretch,.036*stretch)
            activity['Head'] = (-9*stretch,0,-16*stretch+12*recover)
            activity['Neck'] = (11*stretch,3*stretch,-8*stretch)
            activity['Comb'] = (12*peak(age,.50,.18)-12*peak(age,.76,.18),6*stretch,0)
            activity['WingL'] = (-12*stretch,4*stretch,0)
        elif kind == 'ReleaseReady':
            first = peak(age,.16,.15)
            second = peak(age,.38,.19)
            feet['LegL'] = V(0,.045*first,.055*first)
            feet['LegR'] = V(0,.052*second,.052*second)
            activity['Tail1'] = (5*second,0,-9*second)
            activity['Tail2'] = (4*peak(age,.49,.175),0,-8*peak(age,.49,.175))
        elif kind == 'PenVariation':
            peck = peak(age,.68,.32)+peak(age,1.21,.30)
            look = peak(age,2.05,.39)
            body += V(0,.023*peck,-.041*peck)
            bones['Neck'] = V(0,-.018*peck,-.050*peck)
            activity['Neck'] = (59*peck,0,-13*look)
            activity['Head'] = (34*peck,0,22*look)
            activity['Comb'] = (-11*peck,0,0)
            activity['Tail1'] = (15*peck,0,-10*look)
            activity['Tail2'] = (8*peck,0,0)
    else:
        if kind in ('Inspect','InspectionReply'):
            if kind == 'InspectionReply':
                touches = (peak(age,.375,.24), peak(age,.875,.19)+peak(age,1.25,.20))
            else:
                touches = (peak(age,.40,.28), peak(age,1.13,.34))
            body += V(0,.050*max(touches),.004*max(touches))
            for side, sign, touch in zip(('L','R'),(1,-1),touches):
                for index in range(1,4):
                    activity[f'Feeler{side}{index}'] = (-9*touch,4*touch,-sign*(12-2*index)*touch)
            activity['Head'] = (-4*touches[0]-5*touches[1],0,6*(touches[0]-touches[1]))
        elif kind == 'ReleaseReady':
            reach = peak(age,.40,.35)
            body += V(0,.030*reach,0)
            activity['Head'] = (6*reach,0,0)
            for side in ('L','R'):
                for index in range(1,4):
                    activity[f'Feeler{side}{index}'] = (-7*reach,0,0)
        elif kind == 'PenVariation':
            probe = peak(age,1.26,.94)
            drop = peak(age,2.02,.72)
            activity['Head'] = (13*drop,0,10*probe)
            for side, sign in (('L',1),('R',-1)):
                for index in range(1,4):
                    ripple = sin(tau*(progress-.08*index))
                    activity[f'Feeler{side}{index}'] = ((6*ripple+6*drop)*probe,0,(16+5*ripple)*sign*probe)
    return body,bones,feet


def clip_pose(name,cfg,arm,legs,kind,u,duration):
    phase=tau*u
    pulse=sin(pi*u)**2
    moving=kind in ('Walk','Turn')
    turn=kind=='Turn'
    activity=dict()
    sway=sin(phase)
    bob=0
    if name=='Owlbear':
        bob=(.019 if moving else .005)*(-.5-.5*cos(phase*2))
        angles=(1.9*sway if moving else .8*sway, .8*cos(phase), 1.2*sway if moving else 0)
        activity['Head']=(-4*pulse if kind=='IdleVariation' else 1.2*sin(phase), 2.3*sway, (22*sway*pulse if kind=='IdleVariation' else 9*pulse if turn else 2*sway))
    elif name=='Cockatrice':
        bob=(.018 if moving else .006)*(-.5-.5*cos(phase*2))
        angles=(1.8*sway, (3.5 if moving else 1.)*sway, 3.5*sway if moving else 0)
        peck=(sin(pi*max(0,min(1,(u-.24)/.55)))**4) if kind=='IdleVariation' else 0
        activity.update(Neck=(-30*peck + (5 if moving else 2)*cos(phase*2),0,3*sway),
                        Head=(-12*peck-7*cos(phase*2) if moving else -23*peck+2*sway,0,17*sway*pulse),
                        WingL=(7*pulse if kind=='IdleVariation' else 2*sway,-10*peck,1),
                        WingR=(6*pulse if kind=='IdleVariation' else -2*sway,10*peck,-1),
                        Tail1=(3*sway,0,5*sway),Tail2=(3*cos(phase),0,4*cos(phase)),Tail3=(2*sway,0,4*sin(phase-.7)))
    else:
        bob=(.012 if moving else .004)*(-.5-.5*cos(phase*2))
        angles=(.9*sway,1.6*sway,1.0*sway if moving else 0)
        activity.update(Head=(1.7*sway,1.7*sin(phase+.9),9*sway*pulse if kind=='IdleVariation' else 3*sway),
                         Tail=(2*sway,0,4*sway))
        for side,s in [('L',1),('R',-1)]:
            for i in range(1,4):
                a=phase-.66*i+(.8 if s<0 else 0)
                amp=(1.45 if kind=='IdleVariation' else .71) if not turn else .8
                activity[f'Feeler{side}{i}']=((5+i*.8)*sin(a)*amp,(4+i*.8)*cos(a)*amp,(10+i)*sin(a+.52)*amp*s)
    if kind == 'PenIdle':
        activity['Head'] = (2.5*sway, 1.2*cos(phase), 5.1*sway)
    body_shift, detail_shift, step = first_species_action(name,kind,u*duration,u,activity)
    poses={}
    transform_pose(arm,poses,'Floor')
    b=arm.pose.bones['Body']
    q=b.bone.matrix_local.to_quaternion()@axis_quat(b,angles)
    drift=(.017 if name=='Owlbear' else .01 if name=='Cockatrice' else .006)*sway
    transform_pose(arm,poses,'Body',q,b.bone.head_local+Vector((drift,0,bob))+body_shift)
    for bone, *_ in cfg['bones']:
        pb=arm.pose.bones[bone]
        action_rotation=axis_quat(pb,activity.get(bone,(0,0,0)))
        if bone in detail_shift:
            parent=pb.parent
            rest=poses[parent.name]@parent.bone.matrix_local.inverted()@pb.bone.matrix_local
            transform_pose(arm,poses,bone,rest.to_quaternion()@action_rotation,
                           rest.translation+detail_shift[bone]*cfg['scale'])
        else:
            transform_pose(arm,poses,bone,action_rotation)
    for leg,h,k,a,t,hint,offset in legs:
        base=arm.data.bones[leg+'Paw'].head_local.copy()
        if moving:
            dur=.62 if name=='Owlbear' else .55 if name=='Cockatrice' else .58
            f=(u+offset)%1
            stride=cfg['walk'][1]*cfg['scale']*(.45 if turn else 1)
            height=cfg['walk'][2]*(.76 if turn else 1.)
            if f<dur:
                reach=.5-f/dur; lift=0.
            else:
                x=(f-dur)/(1-dur); reach=-.5+x*x*(3-2*x);lift=sin(pi*x)**1.4
            s=1 if leg.endswith('L') else -1
            base+=V((-s if turn else .16*s)*lift*.038,reach*stride*(s if turn else 1),lift*height)
        foot_pose(arm,poses,leg,base+step.get(leg,Vector())*cfg['scale'],hint)

def export(name,cfg,obj,arm,legs):
    scene=bpy.context.scene
    arm.animation_data_create()
    clips={'Idle':cfg['idle'],'IdleVariation':cfg['variation'],'Walk':cfg['walk'][0],'Turn':cfg['turn'],
           'Inspect':42,'ReleaseReady':15,'PenIdle':94,'PenVariation':66}
    if name == 'RustMonster':
        clips['InspectionReply']=42
    stats={}
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True);arm.select_set(True);bpy.context.view_layer.objects.active=arm
    for kind,duration in clips.items():
        act=bpy.data.actions.new(kind)
        act.use_fake_user=True;arm.animation_data.action=act
        for frame in range(1,duration+2):
            clip_pose(name,cfg,arm,legs,kind,(frame-1)/duration,duration/24)
            for pb in arm.pose.bones:
                if pb.name=='Floor':continue
                pb.rotation_mode='QUATERNION'
                for p in ('rotation_quaternion','location'):pb.keyframe_insert(p,frame=frame,group=pb.name)
        scene.frame_start=1;scene.frame_end=duration+1
        lo=Vector((1e3,1e3,1e3));hi=-lo
        for f in range(1,duration+2):
            scene.frame_set(f); dg=bpy.context.evaluated_depsgraph_get()
            mesh=obj.evaluated_get(dg).data
            for vertex in mesh.vertices:
                p=vertex.co
                for i in range(3):lo[i]=min(lo[i],p[i]);hi[i]=max(hi[i],p[i])
        scene.frame_set(1)
        stats[kind]=[[round(x,4) for x in (lo.x,lo.z,-hi.y)],[round(x,4) for x in (hi.x,hi.z,-lo.y)]]
    arm.animation_data.action=None
    for pb in arm.pose.bones:pb.matrix_basis=Matrix.Identity(4)
    scene.frame_set(1);scene.frame_end=max(clips.values())+1
    bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=str(masters/(name+'.blend')),compress=True)
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')), use_selection=True,object_types={'ARMATURE','MESH'},
        axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
        add_leaf_bones=False,use_mesh_modifiers=False,bake_anim=True,bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=.01,
        path_mode='STRIP')
    obj.data.calc_loop_triangles()
    rest=[list(v.co) for v in obj.data.vertices]
    for metadata,b in ((lo, min),(hi, max)):
        for i in range(3):metadata[i]=b(v[i] for v in rest)
    stats.update(rest=[[round(x,4) for x in (lo.x,lo.z,-hi.y)],[round(x,4) for x in (hi.x,hi.z,-lo.y)]],
                 triangles=len(obj.data.loop_triangles),vertices=len(rest),bones=len(arm.data.bones),
                 seconds={name:duration/24 for name,duration in clips.items()})
    return stats

def main():
    global out, masters, source
    repo, out, masters = (Path(p).resolve() for p in sys.argv[sys.argv.index('--') + 1:])
    for path in (out, masters):
        path.mkdir(parents=True, exist_ok=True)
    source = repo/'Assets/Game/Art/NightMeshy'
    result={}
    for name,cfg in defs.items():
        model,arm,legs=build_mesh(name,cfg)
        for pb in arm.pose.bones:pb.rotation_mode='QUATERNION'
        result[name]=export(name,cfg,model,arm,legs)
    (masters/'measurements.json').write_text(json.dumps(result,indent=2)+'\n')


if __name__ == '__main__':
    main()
