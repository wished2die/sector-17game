import bpy,json,math
from pathlib import Path
from mathutils import Vector
r=Path(__file__).parent;proj=Path.cwd();d=r/'Ready';tex=d/'Assets/Textures/Player/LooksNext';src=proj/'Assets/Models/Player';p=r/'Previews';p.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(d/'Assets/Models/Player/LooksNext/RustSurvivor_Looks.fbx'),use_anim=False)
sc=bpy.context.scene
def material(name,col,norm=None):
 m=bpy.data.materials[name];m.use_nodes=True;nt=m.node_tree;nt.nodes.clear();bs=nt.nodes.new('ShaderNodeBsdfPrincipled');out=nt.nodes.new('ShaderNodeOutputMaterial');nt.links.new(bs.outputs[0],out.inputs[0]);bs.inputs['Roughness'].default_value=.68;bs.inputs['Specular IOR Level'].default_value=.30
 def img(path,cs):
  n=nt.nodes.new('ShaderNodeTexImage');n.image=bpy.data.images.load(str(path),check_existing=True);n.image.colorspace_settings.name=cs;return n
 n=img(col,'sRGB');nt.links.new(n.outputs['Color'],bs.inputs['Base Color'])
 if norm:
  n=img(norm,'Non-Color');nm=nt.nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=1.0;nt.links.new(n.outputs['Color'],nm.inputs['Color']);nt.links.new(nm.outputs[0],bs.inputs['Normal'])
 return m
for n in ('Canvas077','Leather077','Hardware077'):
 material(n,proj/'Assets/Textures/Player/Raw/Tactical077'/(n+'_BaseColor.jpg'),proj/'Assets/Textures/Player/Raw/Tactical077'/(n+'_NormalGL.jpg'))
sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=10;sc.cycles.use_denoising=True;sc.cycles.denoising_use_gpu=False;sc.render.threads_mode='FIXED';sc.render.threads=1
sc.world=bpy.data.worlds.new('Studio');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.35,.39,.45,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.55
def light(pos,targ,power,size,col):
 data=bpy.data.lights.new('Softbox','AREA');data.energy=power;data.shape='DISK';data.size=size;data.color=col
 ob=bpy.data.objects.new('Softbox',data);sc.collection.objects.link(ob);ob.location=pos;ob.rotation_euler=(Vector(targ)-ob.location).to_track_quat('-Z','Y').to_euler()
light((-.8,-1.65,2.4),(0,-.08,1.66),105,1.35,(1,.91,.80));light((1.1,-.8,2.1),(0,-.08,1.66),95,1.4,(.79,.88,1));light((0,.7,2.15),(0,-.08,1.66),90,.8,(1,.96,.90))
ca=bpy.data.cameras.new('Studio');ob=bpy.data.objects.new('StudioCam',ca);sc.collection.objects.link(ob);sc.camera=ob
ob.location=(.22,-1.30,1.72);ob.rotation_euler=(Vector((0,-.075,1.665))-ob.location).to_track_quat('-Z','Y').to_euler();ca.type='ORTHO';ca.ortho_scale=.36
sc.render.resolution_x=360;sc.render.resolution_y=420;sc.render.resolution_percentage=100
head=bpy.data.objects['Head_Mesh'];keys=head.data.shape_keys.key_blocks
for face,skin,hair in [(0,0,2),(1,1,2),(2,2,2),(3,4,2),(0,3,2)]:
 for k in keys:k.value=0.
 f=[None,'FaceWide','FaceNarrow','FaceAdam'][face];h=['HairShaved','HairCrop','HairSidePart','HairCurly'][hair]
 if f:keys[f].value=1
 pass
 n=[tex/'Normal_Shaved.png',tex/'Normal_Crop.png',src/'rig_normal.jpg',src/'rig_normal.jpg'][hair]
 material('Survivor_Head_PBR',tex/f'Head_S{skin}_Neutral.jpg',n);material('Survivor_PBR',tex/f'Body_S{skin}.jpg',src/'rig_normal.jpg')
 bpy.context.view_layer.update();sc.render.filepath=str(p/f'Ready_Face{face}_Skin{skin}.png');bpy.ops.render.render(write_still=True)
