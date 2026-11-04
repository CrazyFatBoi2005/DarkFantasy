"""Check radial skull-to-cap clearance and render the missed top angles."""
import bpy,json,math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
OUT=Path(__file__).resolve().parent
s=bpy.data.scenes['Zombie Jester V2 - Approved Turnaround'];bpy.context.window.scene=s
head=bpy.data.objects['ZJ2_Head'];hat=bpy.data.objects['ZJ2_Hat']
def tree(o):
    return BVHTree.FromPolygons([o.matrix_world@v.co for v in o.data.vertices],[list(p.vertices) for p in o.data.polygons],all_triangles=True)
h,c=tree(head),tree(hat)
origin=Vector((0,.031*.6,1.397*.6))
samples=[]
for theta in (0,5,10,15,20,25,30,35):
    for phi in range(0,360,10):
        t,p=math.radians(theta),math.radians(phi)
        direction=Vector((math.sin(t)*math.cos(p),math.sin(t)*math.sin(p),math.cos(t)))
        hp,hn,hi,hd=h.ray_cast(origin,direction,2)
        cp,cn,ci,cd=c.ray_cast(origin,direction,2)
        samples.append({'theta':theta,'phi':phi,'gap_m':None if hp is None or cp is None else cd-hd})
bad=[x for x in samples if x['gap_m'] is None or x['gap_m']<.003]
report={'samples':len(samples),'minimum_clearance_m':min(x['gap_m'] for x in samples if x['gap_m'] is not None),'failed_samples':bad}
(OUT/'crown-verification.json').write_text(json.dumps(report,indent=2))
print('CROWN_CLEARANCE '+json.dumps(report))
for name,loc,target,scale in [('top',(0,-.02,4.0),(-.05,0,.75),1.35),('top-oblique',(1.5,-1.8,3.8),(-.05,0,.77),1.60)]:
    data=bpy.data.cameras.new('V2 Camera '+name);ob=bpy.data.objects.new('V2 Camera '+name,data)
    s.collection.objects.link(ob);ob.location=loc;data.type='ORTHO';data.ortho_scale=scale
    ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()
    s.camera=ob;s.render.filepath=str(OUT/(name+'.png'))
    bpy.ops.render.render(write_still=True,scene=s.name)
assert not bad, 'Cap intersects or fails to cover the upper skull.'
