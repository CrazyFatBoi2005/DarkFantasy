import bpy,os
from mathutils import Vector
OUT=os.path.dirname(__file__);TEXTURE=os.path.abspath(OUT+'/../cursed-eyes-pair-v1.png')
CENTERS=[(-.014138043,.845039904,.46833849),(.13056469,.84515816,.400060893)]
def apply_eyes(mesh):
 mat=mesh.data.materials[0].copy();mat.name='SheepBody_HumanEyeOverlay';mesh.data.materials[0]=mat
 attr=mesh.data.attributes.get('CursedEyeRestPosition') or mesh.data.attributes.new('CursedEyeRestPosition','FLOAT_VECTOR','POINT')
 for v in mesh.data.vertices:attr.data[v.index].vector=v.co
 nt=mat.node_tree;n=nt.nodes;L=nt.links;bs=next(x for x in n if x.type=='BSDF_PRINCIPLED');original=bs.inputs['Base Color'].links[0].from_socket;col=original
 a=n.new('ShaderNodeAttribute');a.attribute_name='CursedEyeRestPosition'
 def math(op,x,y):
  z=n.new('ShaderNodeMath');z.operation=op
  for i,v in enumerate([x,y]):
   if isinstance(v,(int,float)):z.inputs[i].default_value=v
   else:L.new(v,z.inputs[i])
  return z.outputs[0]
 def dot(v,axis):
  z=n.new('ShaderNodeVectorMath');z.operation='DOT_PRODUCT';L.new(v,z.inputs[0]);z.inputs[1].default_value=axis;return z.outputs['Value']
 def mix(c1,c2,fac):
  z=n.new('ShaderNodeMixRGB');L.new(fac,z.inputs[0]);L.new(c1,z.inputs[1])
  if isinstance(c2,tuple):z.inputs[2].default_value=c2
  else:L.new(c2,z.inputs[2])
  return z.outputs[0]
 for side,c in enumerate(CENTERS):
  sub=n.new('ShaderNodeVectorMath');sub.operation='SUBTRACT';L.new(a.outputs['Vector'],sub.inputs[0]);sub.inputs[1].default_value=c
  # Project from the front quarter into the existing face, no added surface or floating cards.
  normal=Vector((-.334126,-.081793,.938973) if side==0 else (.948644,-.083199,.305210)).normalized();right=Vector((0,1,0)).cross(normal).normalized();up=normal.cross(right).normalized()
  W=.064;H=.048
  u=math('DIVIDE',dot(sub.outputs['Vector'],right),W);v=math('DIVIDE',dot(sub.outputs['Vector'],up),H)
  depth=math('LESS_THAN',math('ABSOLUTE',dot(sub.outputs['Vector'],normal),0),.055)
  ellipse=math('LESS_THAN',math('ADD',math('MULTIPLY',u,u),math('MULTIPLY',v,v)),.29)
  backing=math('MULTIPLY',ellipse,depth);col=mix(col,(.012,.008,.009,1),backing)
  bounds=(142,274,811,618) if side==0 else (966,274,1632,618)
  tu=math('ADD',math('MULTIPLY',math('ADD',u,.5),(bounds[2]-bounds[0])/1774),bounds[0]/1774)
  tv=math('ADD',math('MULTIPLY',math('ADD',v,.5),(bounds[3]-bounds[1])/887),1-bounds[3]/887)
  vec=n.new('ShaderNodeCombineXYZ');L.new(tu,vec.inputs[0]);L.new(tv,vec.inputs[1]);tex=n.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(TEXTURE,check_existing=True);tex.image.pack();tex.extension='CLIP';L.new(vec.outputs[0],tex.inputs[0])
  box=math('MULTIPLY',math('LESS_THAN',math('ABSOLUTE',u,0),.5),math('LESS_THAN',math('ABSOLUTE',v,0),.5))
  mask=math('MULTIPLY',math('MULTIPLY',box,depth),math('GREATER_THAN',tex.outputs['Alpha'],.1));col=mix(col,tex.outputs['Color'],mask)
 toggle=n.new('ShaderNodeValue');toggle.name='CursedEyeReveal';toggle.label='0 normal / 1 cursed';toggle.outputs[0].default_value=1
 final=mix(original,col,toggle.outputs[0]);L.new(final,bs.inputs['Base Color']);L.new(final,bs.inputs['Emission Color'])
 return toggle
if __name__=='__main__':
 s=bpy.context.scene;m=bpy.data.objects['char1'];bpy.data.objects['Armature'].data.pose_position='REST';s.frame_set(1);toggle=apply_eyes(m)
 for view,loc in [('quarter',(.55,-1.6,1)),('front',(.05,-1.6,.88)),('other',(-.65,-1.4,1))]:
  center=Vector((.05,-.44,.82));cam=s.camera;cam.location=loc;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=.65
  for state in ['normal','cursed']:
   toggle.outputs[0].default_value=state=='cursed';s.render.filepath=OUT+'/'+state+'-'+view+'.png';bpy.ops.render.render(write_still=True)
 toggle.outputs[0].default_value=1
 for im in bpy.data.images:
  if im.source=='FILE':im.pack()
 bpy.ops.wm.save_as_mainfile(filepath=OUT+'/WoollyWanderer-cursed-eyes-v1.blend')
