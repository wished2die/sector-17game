"""CPU-only visual QC. No modifications to the production .blend or Unity scenes."""
import bpy,math
from pathlib import Path
from mathutils import Vector
r=Path.cwd();bpy.ops.wm.open_mainfile(filepath=str(r/'ArtSource/Player/RustSurvivor.blend'))
sc=bpy.context.scene
sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=18;sc.cycles.use_denoising=True;sc.cycles.denoiser='OPENIMAGEDENOISE';sc.cycles.denoising_use_gpu=False;sc.render.threads_mode='FIXED';sc.render.threads=1
sc.world=bpy.data.worlds.new('Studio');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.32,.37,.45,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.55
def light(pos,targ,power,size,col):
 data=bpy.data.lights.new('Softbox','AREA');data.energy=power;data.shape='DISK';data.size=size;data.color=col
 ob=bpy.data.objects.new('Softbox',data);sc.collection.objects.link(ob);ob.location=pos;ob.rotation_euler=(Vector(targ)-ob.location).to_track_quat('-Z','Y').to_euler()
light((-2,-3,3.8),(0,0,.95),170,2.4,(1,.91,.80));light((1.8,-1.65,2.1),(0,0,1.05),130,2.2,(.79,.88,1));light((.9,1.6,2.9),(0,0,1.2),235,1.7,(1,.92,.78))
camera=bpy.data.cameras.new('Studio');ob=bpy.data.objects.new('StudioCam',camera);sc.collection.objects.link(ob);sc.camera=ob
def shoot(name,pos,tar,scale,sx,sy):
 ob.location=pos;ob.rotation_euler=(Vector(tar)-ob.location).to_track_quat('-Z','Y').to_euler();camera.type='ORTHO';camera.ortho_scale=scale;camera.clip_start=.01
 sc.render.resolution_x=sx;sc.render.resolution_y=sy;sc.render.resolution_percentage=100;sc.render.filepath=str(r/'Logs/Survivor077'/name)
 bpy.ops.render.render(write_still=True)
shoot('Survivor-studio.png',(.95,-3.3,1.45),(0,-.025,.91),1.98,480,640)
shoot('Glove-detail.png',(1.1,-.38,1.01),(.529,-.128,.858),.25,440,480)
