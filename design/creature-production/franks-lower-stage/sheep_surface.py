"""Find two conformal eye surfaces on the exact sheep bind mesh; emit UV coordinates as the correspondence key."""
import json, sys
from pathlib import Path
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

repo,out=(Path(p) for p in sys.argv[sys.argv.index('--')+1:])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(repo/'Assets/Game/Art/Sheep/GaitV4/WoollyWanderer-walk-v4.fbx'))
mesh=bpy.data.objects['char1'].data
mesh.calc_loop_triangles()
tri=[t.vertices[:] for t in mesh.loop_triangles]
vertices=[v.co for v in mesh.vertices]
uv=mesh.uv_layers.active.data
tree=BVHTree.FromPolygons(vertices,tri,all_triangles=True)
coords=[((-.014138043,.845039904,.46833849),(-.334126,-.081793,.938973)),
        ((.13056469,.84515816,.400060893),(.948644,-.083199,.305210))]
width,height=17,13
eyes=[]
for c,n in coords:
    c,n=Vector(c),Vector(n).normalized()
    x=Vector((0,1,0)).cross(n).normalized()
    y=n.cross(x).normalized()
    samples=[]
    for row in range(height):
        for col in range(width):
            point=c+x*(col/(width-1)-.5)*.105+y*(row/(height-1)-.5)*.074
            loc,normal,i,d=tree.ray_cast(point+n*.06,-n,.17)
            if loc is None or normal.dot(n)<.28:
                raise RuntimeError((row,col,tuple(point), 'ray did not hit intended face', i,d,normal))
            t=[vertices[j] for j in tri[i]]
            tuv=[Vector((*uv[j].uv,0)) for j in mesh.loop_triangles[i].loops]
            u,v,_=barycentric_transform(loc,*t,*tuv)
            samples.append({'u':round(u,8),'v':round(v,8),'x':round(-loc.x*.01,8),
                            'y':round(loc.y*.01,8),'z':round(loc.z*.01,8)})
    eyes.append({'samples':samples})
out.mkdir(parents=True,exist_ok=True)
filename=out/'HumanEyedSheepEyeSurface.json'
filename.write_text(json.dumps({'width':width,'height':height,'eyes':eyes},separators=(',',':'))+'\n')
print(filename, [len(eye['samples']) for eye in eyes])
