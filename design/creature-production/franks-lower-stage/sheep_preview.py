import bpy,json,sys
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

repo, export, out=(Path(p) for p in sys.argv[sys.argv.index('--')+1:])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(repo/'Assets/Game/Art/Sheep/GaitV4/WoollyWanderer-walk-v4.fbx'))
skin=bpy.data.objects['char1']; skin.parent=None
skin.location=(0,0,0);skin.rotation_euler=(0,0,0);skin.scale=(1,1,1)
for mod in list(skin.modifiers):skin.modifiers.remove(mod)
for vert in skin.data.vertices:vert.co=Vector((vert.co.x,-vert.co.z,vert.co.y))
s=bpy.context.scene
s.render.engine='CYCLES';s.cycles.samples=28;s.cycles.use_denoising=True
s.render.resolution_x=450;s.render.resolution_y=350;s.render.resolution_percentage=100
s.view_settings.view_transform='Standard';s.render.image_settings.file_format='PNG'
s.world=bpy.data.worlds.new('Neutral Review');s.world.use_nodes=True
s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.10,.12,.135,1)
skin.data.materials.clear()
def make_tex(name,filename,alpha=False):
 mat=bpy.data.materials.new(name);mat.use_nodes=True
 nt=mat.node_tree
 tex=nt.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(export/filename),check_existing=True);tex.interpolation='Closest'
 shader=nt.nodes.get('Principled BSDF');shader.inputs['Roughness'].default_value=.85
 nt.links.new(tex.outputs['Color'],shader.inputs['Base Color'])
 if alpha:nt.links.new(tex.outputs['Alpha'],shader.inputs['Alpha'])
 return mat
skin.data.materials.append(make_tex('Wool 64','HumanEyedSheepBody.png'))
eyeMat=make_tex('Eye sheet 64','HumanEyedSheepEyes.png',True)
mt=skin.data;mt.calc_loop_triangles()
mdata=json.loads((export/'HumanEyedSheepEyeSurface.json').read_text())
wh=mdata['width'];h=mdata['height'];eyes=[]
for eye,eyedata in enumerate(mdata['eyes']):
 offset=[Vector((-.334126,-.938973,-.081793)),Vector((.948644,-.305210,-.083199))][eye]*.0030
 verts=[Vector((-q['x']*100,-q['z']*100,q['y']*100))+offset for q in eyedata['samples']]
 fs=[(i,i+1,i+1+wh,i+wh) for i in range(wh*(h-1)) if i%wh!=wh-1]
 mesh=bpy.data.meshes.new('Eye surface');mesh.from_pydata(verts,[],fs);mesh.update()
 obj=bpy.data.objects.new('Eye '+str(eye),mesh);s.collection.objects.link(obj)
 obj.data.materials.append(eyeMat)
 uv=mesh.uv_layers.new(name='UVMap');eyes.append((eye,mesh,uv))
def key_light(name,loc,target,power,color,size):
 light=bpy.data.lights.new(name,type='AREA');ob=bpy.data.objects.new(name,light)
 s.collection.objects.link(ob);ob.location=loc;ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()
 light.energy=power;light.color=color;light.shape='DISK';light.size=size
key_light('Key',(.6,-1.4,1.65),(0,0,.7),48,(1,.90,.79),1.5)
key_light('Fill',(-.8,-.85,1.15),(0,0,.7),15,(.72,.82,1),1.8)
camera=bpy.data.objects.new('Camera',bpy.data.cameras.new('Camera'));s.collection.objects.link(camera);s.camera=camera
camera.data.type='ORTHO';camera.data.ortho_scale=.65
for pose in (0,1,3):
 for eye,mesh,uv in eyes:
  for loop in mesh.loops:
   i=loop.vertex_index; uv.data[loop.index].uv=((i%wh)/(wh-1)*.5+eye*.5,(i//wh)/(h-1)*.25+pose*.25)
 camera.location=(-.48,-1.62,.95);target=Vector((.044,-.32,.81));camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler()
 s.render.filepath=str(out/f'HumanEyedSheep-{pose}.png');bpy.ops.render.render(write_still=True)
