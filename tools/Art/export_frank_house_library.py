import bpy,json,math,sys,argparse
from pathlib import Path
from mathutils import Vector, Matrix
parser=argparse.ArgumentParser()
parser.add_argument('--library',type=Path,required=True)
parser.add_argument('--output',type=Path,default=Path('Assets/Game/Art/FranksFarmArchitecture/HouseInteriorR1'))
args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
lib=args.library.resolve();out=args.output.resolve()
(out/'Models').mkdir(parents=True,exist_ok=True)
kit=lib/'medieval-building-parts/3D Retro Medieval Fantasy Kit/3D Retro Medieval Fantasy Kit.blend'
rows=[]
def export(meshes,name,kind='Wood',turn=False):
    if bpy.context.object and bpy.context.object.mode!='OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.hide_set(False);o.hide_viewport=False;o.select_set(True)
    bpy.context.view_layer.objects.active=meshes[0]
    bpy.ops.object.convert(target='MESH')
    bpy.ops.object.join()
    o=bpy.context.object
    transform=o.matrix_world.copy()
    if turn: transform=Matrix.Rotation(math.pi/2,4,'Z')@transform
    o.data.transform(transform);o.matrix_world=Matrix.Identity(4)
    points=[v.co for v in o.data.vertices]
    lo=Vector(tuple(min(v[i] for v in points) for i in range(3)));hi=Vector(tuple(max(v[i] for v in points) for i in range(3)))
    pivot=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
    for v in o.data.vertices:v.co-=pivot
    old=[m.name if m else '' for m in o.data.materials]
    materials=[]
    for i,oldname in enumerate(old):
        surface=kind
        if kind=='Bed':surface='Wood' if i==0 else ('Linen' if i==1 else 'Cloth')
        elif kind=='Books':surface=['Leather','Paper','Wood'][i%3]
        elif kind=='Chest':surface='Wood' if i==0 else 'Iron'
        elif kind=='Ceramic':surface='Clay'
        elif kind=='Armchair':surface='Cloth'
        mat=bpy.data.materials.get('House_'+surface) or bpy.data.materials.new('House_'+surface)
        materials.append(mat)
    if not materials:materials=[bpy.data.materials.new('House_'+kind)]
    o.data.materials.clear()
    for m in materials:o.data.materials.append(m)
    o.data.update()
    uv=o.data.uv_layers.active or o.data.uv_layers.new(name='UVMap')
    for face in o.data.polygons:
        n=face.normal;axis=max(range(3),key=lambda i:abs(n[i]));pairs=[(1,2),(0,2),(0,1)];a,b=pairs[axis]
        for l in face.loop_indices:
            p=o.data.vertices[o.data.loops[l].vertex_index].co
            uv.data[l].uv=(p[a]*1.5,p[b]*1.5)
    o.name=name;o.data.name=name
    bpy.ops.export_scene.fbx(filepath=str(out/'Models'/f'{name}.fbx'),use_selection=True,object_types={'MESH'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',bake_anim=False,use_mesh_modifiers=True)
    rows.append({'id':name,'materials':[m.name for m in materials],'dimensions':list(hi-lo),'triangles':sum(len(p.vertices)-2 for p in o.data.polygons)})
for source,name,kind,turn in [('Table Large','DiningTable','Wood',True),('Table Small','WorkTable','Wood',False),('Side Table','SideTable','Wood',False),('Bed Single','LongBed','Bed',True),('Cot','ChildBed','Bed',True),('Trunk','Chest','Chest',False),('Crate','Crate','Chest',False),('Shelf Long','Shelf','Wood',False),('Sideboard','Cupboard','Chest',False),('Bookshelf','Bookshelf','Wood',False),('Stool','Stool','Wood',False),('Book Stack','Books','Books',False),('Cooking Bowl','Bowl','Ceramic',False),('Cooking Mug','Mug','Ceramic',False),('Cooking Plate','Plate','Ceramic',False),('Cooking Pot','Pot','Ceramic',False),('Bottle','Jug','Ceramic',False),('Logs','Logs','Wood',False)]:
    bpy.ops.wm.open_mainfile(filepath=str(kit),load_ui=False)
    export([bpy.data.objects[source]],name,kind,turn)
for file,name,kind in [(lib/'avramania-interiors/Interiors_Furniture/glTF/mdvl_interiors_chair_01.glb','Chair','Wood'),(lib/'avramania-interiors/Interiors_Furniture/glTF/mdvl_interiors_bench_01.glb','Bench','Wood'),(lib/'avramania-interiors/Interiors_Furniture/glTF/mdvl_interiors_workbench_01.glb','Workbench','Wood'),(lib/'psx-furniture-free/psx-furniture-free/glb/armchair_red.glb','SoftArmchair','Armchair')]:
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(file))
    export([o for o in bpy.context.scene.objects if o.type=='MESH'],name,kind)
(out/'models.json').write_text(json.dumps(rows,indent=2))
assert len(rows)==22 and all(min(x['dimensions'])>0 for x in rows)
print('EXPORTED',len(rows),sum(x['triangles'] for x in rows))
