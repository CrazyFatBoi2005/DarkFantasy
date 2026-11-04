import bpy,bmesh,json
from pathlib import Path
from mathutils import Matrix,Vector
OUT=Path(__file__).resolve().parent
s=bpy.data.scenes['Zombie Jester - PSX Concept'];bpy.context.window.scene=s
col=bpy.data.collections['CHARACTER | Zombie Jester']
old=bpy.data.objects['Jester cap base']
bpy.data.objects.remove(old,do_unlink=True)
pivot=Vector((0,0,1.397))
tilt=Matrix.Translation(pivot) @ Matrix.Rotation(.115,4,'Y') @ Matrix.Translation(-pivot)
# Closed continuous cloth panels: the hat silhouette has no intersection seams.
points=[(0,-.30,1.72),(-.40,-.16,1.72),(-.40,-.18,1.90),(-.49,-.13,2.07),(-.575,-.08,2.055),(-.635,-.025,1.825),(-.687,-.02,1.84),(-.64,-.06,2.18),(-.37,-.15,2.215),(0,-.255,1.95)]
tri=[(0,1,2),(0,2,9),(2,8,9),(2,3,8),(3,4,8),(4,7,8),(4,5,6),(4,6,7)]
for sign,name,mat in [(1,'Hat wine panel','cloth-wine'),(-1,'Hat charcoal panel','cloth-charcoal')]:
    vs=[(x*sign,y,z) for x,y,z in points]+[(x*sign,-y,z) for x,y,z in points]
    faces=tri+[tuple(i+10 for i in reversed(t)) for t in tri]
    faces += [(i,(i+1)%10,(i+1)%10+10,i+10) for i in range(10)]
    me=bpy.data.meshes.new(name);me.from_pydata(vs,[],faces);me.update()
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
    o=bpy.data.objects.new(name,me);col.objects.link(o);o.parent=bpy.data.objects['ZombieJester_ROOT']
    o.data.materials.append(bpy.data.materials[mat]);o.matrix_world=tilt
    uv=me.uv_layers.new()
    for loop in me.loops:
        co=me.vertices[loop.vertex_index].co
        uv.data[loop.index].uv=((co.x+.72)/1.44,(co.z-1.70)/.55)
objs=list(col.objects)
bpy.ops.object.select_all(action='DESELECT')
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=bpy.data.objects['Head']
bpy.ops.export_scene.gltf(filepath=str(OUT/'zombie-jester.glb'),export_format='GLB',use_selection=True,use_active_scene=True,export_cameras=False,export_lights=False)
bpy.ops.export_scene.fbx(filepath=str(OUT/'zombie-jester.fbx'),use_selection=True,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True)
meshes=[o for o in objs if o.type=='MESH']
stats={'meshes':len(meshes),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in meshes),'rigged':False,'textures':'10 embedded 64x64 nearest-neighbor textures','reference':'reference.png'}
(OUT/'model-info.json').write_text(json.dumps(stats,indent=2))
s.camera=bpy.data.objects['Camera - three quarter']
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'zombie-jester.blend'))
print(stats)
