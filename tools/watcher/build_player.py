"""Run with Blender in background from the project root. Keep original Mixamo skin weights."""
from pathlib import Path
import bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
root=Path.cwd()/'Assets/Game/Art/Watcher'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root/'Motion/Walking.fbx'))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
mesh=next(o for o in bpy.context.scene.objects if o.type=='MESH')
rig.animation_data_clear()
for b in rig.pose.bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update()
bpy.ops.import_scene.fbx(filepath=str(root/'Watcher.fbx'))
body,skull,jaw=[bpy.data.objects[n] for n in ('Watcher_Body','Watcher_Floating_Skull','Watcher_Jaw')]
def points(o):return [o.matrix_world@v.co for v in o.data.vertices]
source=points(mesh)
art=sum((points(o) for o in (body,skull,jaw)),[])
height=lambda vs:max(v.z for v in vs)-min(v.z for v in vs)
scale=height(source)/height(art)
offset=Vector((0,0,min(v.z for v in source)-scale*min(v.z for v in art)))
to_rig=lambda v:v*scale+offset
coords=list(map(to_rig,points(body)))
body.data.calc_loop_triangles();tris=list(body.data.loop_triangles)
tree=BVHTree.FromPolygons(coords,[t.vertices for t in tris],all_triangles=True)
# The approved jaw is already cut from the skull. Replace only the floating island
# above the air gap; the Mixamo body keeps its original topology, joints and weights.
cut=(max(v.z for v in coords)+min(to_rig(v).z for v in points(jaw)))*.5
bm=bmesh.new();bm.from_mesh(mesh.data)
bmesh.ops.delete(bm,geom=[v for v in bm.verts if (mesh.matrix_world@v.co).z>cut],context='VERTS')
bm.to_mesh(mesh.data);bm.free();mesh.data.update()
uv=mesh.data.uv_layers.active or mesh.data.uv_layers.new()
old_uv=body.data.uv_layers.active
for poly in mesh.data.polygons:
 _,_,idx,_=tree.find_nearest(mesh.matrix_world@poly.center);tri=tris[idx]
 a,b,c=[coords[i] for i in tri.vertices];ua,ub,uc=[old_uv.data[i].uv.to_3d() for i in tri.loops]
 for i in poly.loop_indices:
  v=mesh.data.vertices[mesh.data.loops[i].vertex_index]
  p=barycentric_transform(mesh.matrix_world@v.co,a,b,c,ua,ub,uc)
  uv.data[i].uv=p.xy
mat=body.data.materials[0];mesh.data.materials.clear();mesh.data.materials.append(mat);mesh.name='Watcher_RiggedBody'
bpy.context.scene.frame_set(1)
for o in (skull,jaw):
 verts=list(map(to_rig,points(o)))
 if o==skull: pivot=sum(verts,Vector())/len(verts)
 else: pivot=Vector((sum(v.x for v in verts)/len(verts),max(v.y for v in verts)-.008,max(v.z for v in verts)-.008))
 o.animation_data_clear();o.parent=None;o.matrix_world=Matrix.Translation(pivot)
 for v,new in zip(o.data.vertices,verts):v.co=new-pivot
 o.data.update()
jaw_world=jaw.matrix_world.copy();jaw.parent=skull;jaw.matrix_world=jaw_world
bpy.ops.object.select_all(action='DESELECT')
for o in (rig,mesh,skull,jaw):o.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(root/'WatcherPlayer.fbx'),use_selection=True,object_types={'MESH','ARMATURE'},bake_anim=False,add_leaf_bones=False,apply_unit_scale=True)
print('Watcher player vertices',len(mesh.data.vertices),'rig bones',len(rig.data.bones),'size',height(source))
