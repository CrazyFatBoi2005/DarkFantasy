import bpy,json,math,shutil
import numpy as np
from pathlib import Path
from mathutils import Vector
ROOT=Path('/Users/1nternetdirector/Unity/DarkFantasy');OUT=ROOT/'output/class-accessories-batch/full-outfits/strongman-boots';OUT.mkdir(exist_ok=True)
BODY=json.loads((ROOT/'output/class-accessories-batch/full-outfits/body.json').read_text());bv=np.array(BODY['vertices']);bones=BODY['bones'];bpy.ops.wm.read_factory_settings(use_empty=True)
tex=OUT/'StrongmanBoot_Albedo_256.png';shutil.copy2(ROOT/'Assets/Game/Art/ClassAccessories/StrongmanBoot_Albedo_256.png',tex)
mat=bpy.data.materials.new('StrongmanBoot');mat.use_nodes=True;bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Roughness'].default_value=.9;tn=mat.node_tree.nodes.new('ShaderNodeTexImage');tn.image=bpy.data.images.load(str(tex));tn.interpolation='Closest';mat.node_tree.links.new(tn.outputs['Color'],bs.inputs['Base Color'])
reports=[]
for side,suffix,source in [('Left','L','StrongmanBootLeft'),('Right','R','StrongmanBoot')]:
 before=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(ROOT/'Assets/Game/Art/ClassAccessories'/(source+'.fbx')));src=next(o for o in set(bpy.data.objects)-before if o.type=='MESH');src.data.calc_loop_triangles();raw=np.array([(src.matrix_world@v.co)[:] for v in src.data.vertices]);cv=np.stack([raw[:,0],raw[:,2],-raw[:,1]],axis=1)
 mn=cv.min(0);mx=cv.max(0);upper=cv[cv[:,1]>mx[1]-(mx[1]-mn[1])*.13];cuff=(upper.min(0)+upper.max(0))*.5
 footidx=next(i for i,b in enumerate(bones) if b['name']=='mixamorig:'+side+'Foot');toeidx=next(i for i,b in enumerate(bones) if b['name']=='mixamorig:'+side+'ToeBase');ankle=np.array(bones[footidx]['position']);toe=np.array(bones[toeidx]['position'])
 forward=toe-ankle;forward[1]=0;forward/=np.linalg.norm(forward);up=np.array([0,1,0]);right=np.cross(up,forward);frame=np.column_stack([right,up,forward])
 points=bv[[sum(w for j,w in weights if j in (footidx,toeidx))>.35 for weights in BODY['weights']]];local=(points-ankle)@frame;fmin=local.min(0);fmax=local.max(0)
 sx=max((fmax[0]+.012)/(mx[0]-cuff[0]),(-fmin[0]+.012)/(cuff[0]-mn[0]))*1.18
 sz=max((fmax[2]+.014)/(mx[2]-cuff[2]),(-fmin[2]+.014)/(cuff[2]-mn[2]))*1.18
 sy=max(.225,(fmax[1]-fmin[1])*1.65)/(mx[1]-mn[1]);scale=np.array([sx,sy,sz]);offset=np.array([-cuff[0]*sx,fmin[1]-.025-mn[1]*sy,-cuff[2]*sz]);fitted=(cv*scale+offset)@frame.T+ankle
 verts=[];uvs=[];tris=[]
 for t in src.data.loop_triangles:
  start=len(verts)
  for k in range(3):
   verts.append(fitted[t.vertices[k]].tolist());uvs.append(list(src.data.uv_layers.active.data[t.loops[k]].uv))
  tris.extend([start,start+1,start+2])
 data={'id':'SBoot_'+suffix,'slot':side.lower()+'-foot','texture':str(tex),'bone':'mixamorig:'+side+'Foot','vertices':verts,'triangles':tris,'uv':uvs};(OUT/(data['id']+'.json')).write_text(json.dumps(data,separators=(',',':')))
 mesh=bpy.data.meshes.new(data['id']);mesh.from_pydata([(v[0],-v[2],v[1]) for v in verts],[],[tris[i:i+3] for i in range(0,len(tris),3)]);mesh.update();uv=mesh.uv_layers.new()
 for loop in mesh.loops:uv.data[loop.index].uv=uvs[loop.vertex_index]
 ob=bpy.data.objects.new(data['id'],mesh);bpy.context.scene.collection.objects.link(ob);ob.data.materials.append(mat);bpy.data.objects.remove(src,do_unlink=True)
 reports.append({'id':data['id'],'source':source,'triangles':len(tris)//3,'scale':scale.tolist(),'foot_forward':forward.tolist(),'cuff_world':(np.array([0,mx[1]*sy+offset[1],0])@frame.T+ankle).tolist()})
mesh=bpy.data.meshes.new('Body');mesh.from_pydata([(p[0],-p[2],p[1]) for p in BODY['vertices']],[],[BODY['triangles'][i:i+3] for i in range(0,len(BODY['triangles']),3)]);mesh.update();ob=bpy.data.objects.new('Base body',mesh);bpy.context.scene.collection.objects.link(ob)
bmat=bpy.data.materials.new('Body review');bmat.use_nodes=True;next(n for n in bmat.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=(.35,.4,.22,1);ob.data.materials.append(bmat)
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=24;scene.render.resolution_x=1000;scene.render.resolution_y=700;scene.render.resolution_percentage=100;scene.world=bpy.data.worlds.new('World');scene.world.use_nodes=True;next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND').inputs[0].default_value=(.15,.17,.2,1)
for pos,power,size in [((0,-2,3),120,3),((2,1,2),70,2)]:
 d=bpy.data.lights.new('Light','AREA');d.energy=power;d.shape='DISK';d.size=size;o=bpy.data.objects.new('Light',d);scene.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector((0,0,.2))-o.location).to_track_quat('-Z','Y').to_euler()
d=bpy.data.cameras.new('Camera');c=bpy.data.objects.new('Camera',d);scene.collection.objects.link(c);scene.camera=c;d.type='ORTHO';d.ortho_scale=.82;scene.view_settings.view_transform='AgX'
for name,pos in [('front',(.65,-1.4,.55)),('side',(1.5,-.15,.45)),('back',(.5,1.3,.5))]:
 c.location=pos;c.rotation_euler=(Vector((0,0,.18))-c.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)
(OUT/'manifest.json').write_text(json.dumps(reports,indent=2));bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'StrongmanBoots_Fitted.blend'));print('RESULT',reports)
