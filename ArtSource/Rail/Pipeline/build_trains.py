"""Convert CC0 source rail models without changing the live project. Blender CPU 1 thread."""
import bpy,math,json,hashlib,shutil,re,numpy as np,os
from pathlib import Path
from mathutils import Vector,Matrix
r=Path(__file__).parent;delivery=r/'Delivery';model=delivery/'Assets/Models/Rail';tex=delivery/'Assets/Textures/Rail';art=delivery/'ArtSource/Rail';pre=r/'Previews'
for p in (model,tex,art,pre):p.mkdir(parents=True,exist_ok=True)
types={'Diesel':'diesel-locomotive','Subway':'metro-train-car','Tanker':'rail-tank-wagon','Flatbed':'flatbed-railcar','Workcart':'diesel-locomotive'}
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def bounds(obs):
 pts=[o.matrix_world@v.co for o in obs for v in o.data.vertices];return [[float(fn(p[k] for p in pts)) for k in range(3)] for fn in (min,max)]
def digest(o):
 o.data.calc_loop_triangles();return len(o.data.loop_triangles)
def pack(asset,name,lod):
 dest=tex/name/("LOD"+str(lod));dest.mkdir(parents=True,exist_ok=True)
 b=r/'Decoded'/asset/('LOD'+str(lod));j=json.loads((b/'model.gltf').read_text());m=j['materials'][0];pbr=m['pbrMetallicRoughness']
 def image(i):return b/j['images'][j['textures'][i]['source']]['uri']
 shutil.copyfile(image(pbr['baseColorTexture']['index']),dest/'BaseColor.png')
 if 'normalTexture' in m:shutil.copyfile(image(m['normalTexture']['index']),dest/'NormalGL.png')
 src=image(pbr['metallicRoughnessTexture']['index']);im=bpy.data.images.load(str(src));im.colorspace_settings.name='Non-Color';width,height=im.size
 a=np.empty(width*height*4,dtype=np.float32);im.pixels.foreach_get(a);a=a.reshape((-1,4));result=np.ones_like(a);result[:,0]=a[:,2]*pbr.get('metallicFactor',1);result[:,3]=1-a[:,1]*pbr.get('roughnessFactor',1)
 if 'occlusionTexture' in m and m['occlusionTexture']['index']==pbr['metallicRoughnessTexture']['index']:result[:,1]=a[:,0]
 o=bpy.data.images.new('MaskMap',width=width,height=height,alpha=True);o.colorspace_settings.name='Non-Color';o.alpha_mode='CHANNEL_PACKED';o.pixels.foreach_set(result.ravel());o.filepath_raw=str(dest/'MaskMap.png');o.file_format='PNG';o.save();return {'base':list(bpy.data.images.load(str(dest/'BaseColor.png'),check_existing=True).size),'normal':list(bpy.data.images.load(str(dest/'NormalGL.png'),check_existing=True).size) if (dest/'NormalGL.png').exists() else None,'nativeMask':[width,height],'metalFactor':pbr.get('metallicFactor',1),'maskAOFromSource':'occlusionTexture' in m}
def rename_materials(name,lod):
 out={}
 for m in bpy.data.materials:
  images=[n for n in m.node_tree.nodes if n.type=='TEX_IMAGE'] if m.use_nodes else []
  old=m.name
  if images:m.name='Rail_Workcart_BogieAtlas' if name=='Workcart' and 'flatbed' in old else 'Rail_'+name+'_Atlas_LOD'+str(lod)
  else:m.name='Rail_'+name+'_'+old
  out[m.name]=old
 return out
def workcart_remodel():
 # Compact powered inspection car, using the donor cab and platform as actual meshes.
 # Only hood length changes materially; full-length cab remains usable.
 def map_y(y):
  if y< -5.25:return -1.7+(y+5.25)*.37
  if y< -2.5:return y+3.55
  return 1.05+(y+2.5)*.24
 def warp(p):return Vector((p.x*.84,map_y(p.y),.82*(p.z-.641)))
 old=list(bpy.context.scene.objects);empties=[o for o in old if o.type=='EMPTY'];doors={}
 for o in old:
  if o.type!='MESH':continue
  if 'bogie_' in o.name or 'wheelset_' in o.name:bpy.data.objects.remove(o,do_unlink=True);continue
  W=o.matrix_world.copy();piv=W.translation
  if o.name.startswith('door_') and o.parent:
   key='door_L' if o.name.startswith('door_L') else 'door_R'
   if key not in doors:doors[key]=[warp(o.parent.matrix_world.translation),[]]
   doors[key][1].append(o)
  center=warp(piv);o.parent=None
  for v in o.data.vertices:v.co=warp(W@v.co)-center
  o.matrix_world=Matrix.Translation(center);o.data.update()
 for o in empties:bpy.data.objects.remove(o,do_unlink=True)
 for key,(pivot,parts) in doors.items():
  d=bpy.data.objects.new(key,None);bpy.context.scene.collection.objects.link(d);d.location=pivot;bpy.context.view_layer.update()
  for o in parts:M=o.matrix_world.copy();o.parent=d;o.matrix_world=M
 # Donor two-axle freight frame instead of a visually incorrect empty box on a truncated three-axle bogie.
 before=set(bpy.context.scene.objects);bpy.ops.import_scene.gltf(filepath=str(r/'Decoded/flatbed-railcar/LOD0/model.gltf'))
 donor=[o for o in bpy.context.scene.objects if o not in before];kept=[]
 for o in donor:
  if o.type!='MESH':continue
  if not any(o.name.startswith(n) for n in ('bogie_front_mesh','wheelset_1_mesh','wheelset_2_mesh')):continue
  W=o.matrix_world.copy();piv=W.translation;name=o.name
  if 'bogie' in name:
   fn=lambda p:Vector((p.x,(p.y+3.5)*1.5,p.z))
  else:
   goal=-1.35 if 'wheelset_1' in name else 1.35
   fn=lambda p:Vector((p.x,p.y-piv.y+goal,p.z))
  center=fn(piv);o.parent=None
  for v in o.data.vertices:v.co=fn(W@v.co)-center
  o.matrix_world=Matrix.Translation(center);o.name='Workcart_'+name;kept.append(o);o.data.update()
 for o in donor:
  if o not in kept:bpy.data.objects.remove(o,do_unlink=True)
 bpy.context.view_layer.update()
def render(name,root,col=0):
 sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.denoising_use_gpu=False;sc.render.threads_mode='FIXED';sc.render.threads=1
 sc.world=bpy.data.worlds.new('Studio');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.35,.40,.48,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.65
 obs=[o for o in sc.objects if o.type=='MESH'];lo,hi=bounds(obs);center=Vector([(a+b)/2 for a,b in zip(lo,hi)]);l=hi[1]-lo[1]
 def area(pos,power,size):
  d=bpy.data.lights.new('Softbox','AREA');d.energy=power;d.shape='DISK';d.size=size;o=bpy.data.objects.new('Softbox',d);sc.collection.objects.link(o);o.location=center+Vector(pos);o.rotation_euler=(center-o.location).to_track_quat('-Z','Y').to_euler()
 area((6,-8,12),3000,8);area((-8,4,8),2200,7)
 def shoot(file,pos,tar,orth,size):
  d=bpy.data.cameras.new('Studio');o=bpy.data.objects.new('StudioCam',d);sc.collection.objects.link(o);sc.camera=o;o.location=pos;o.rotation_euler=(Vector(tar)-o.location).to_track_quat('-Z','Y').to_euler();d.clip_start=.025
  if orth:d.type='ORTHO';d.ortho_scale=size
  else:d.type='PERSP';d.lens=18
  sc.render.resolution_x=720;sc.render.resolution_y=480;sc.render.resolution_percentage=100;sc.render.filepath=str(pre/file);bpy.ops.render.render(write_still=True)
 shoot(name+'.png',center+Vector((l*.85,-l*.63,l*.33)),center,True,l*1.12)
 if name=='Subway':
  # The source has actual longitudinal sofas and aisle, floor about 1.1m above rails.
  shoot('Subway_Interior.png',(0,4.4,2.4),(0,-5,2.25),False,0)
report={}
for name,source in types.items():
 rows=[];matinfo=None
 for lod in range(3 if name!='Workcart' else 1):
  bpy.ops.wm.read_factory_settings(use_empty=True);p=r/'Decoded'/source/('LOD'+str(lod))/'model.gltf';bpy.ops.import_scene.gltf(filepath=str(p));sc=bpy.context.scene;sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
  if name=='Workcart':workcart_remodel()
  obs=[o for o in sc.objects if o.type=='MESH'];assert obs
  # The Tevy wheel flange is 35mm beneath rail head. Flatbed source uses ground at 0.
  shift=0 if name in ('Flatbed','Workcart') else .641
  holder=bpy.data.objects.new(name+'_RailOrigin',None);sc.collection.objects.link(holder)
  for o in list(sc.objects):
   if o==holder or o.parent:continue
   M=Matrix.Translation((0,0,-shift))@o.matrix_world;o.parent=holder;o.matrix_world=M
  bpy.context.view_layer.update()
  names=rename_materials(name,lod);bb=bounds(obs);triangles=sum(digest(o) for o in obs);assert triangles>1000
  for o in obs:
   textured=any(m.use_nodes and any(n.type=='TEX_IMAGE' for n in m.node_tree.nodes) for m in o.data.materials if m)
   assert not textured or o.data.uv_layers.active,o.name
  dst=model/name;dst.mkdir(exist_ok=True)
  matinfo=pack(source,name,lod)
  if name=='Workcart': matinfo['bogieMaps']=pack('flatbed-railcar','Workcart_Bogie',0)
  if lod==0:
   # pack the actual material maps in the editable art source file, independent of temporary paths.
   bpy.ops.file.pack_all();bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(art/(name+'.blend')),compress=True)
  bpy.ops.object.select_all(action='DESELECT')
  for o in sc.objects:
   if o.type in ('MESH','EMPTY'):o.select_set(True)
  bpy.context.view_layer.objects.active=holder
  f=dst/(name+'_LOD'+str(lod)+'.fbx')
  bpy.ops.export_scene.fbx(filepath=str(f),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_triangles=True,use_tspace=True,bake_anim=False,path_mode='STRIP',add_leaf_bones=False)
  parts=[{'name':o.name,'parent':o.parent.name if o.parent else None,'positionUnity':[round(o.matrix_world.translation.x,4),round(o.matrix_world.translation.z,4),round(-o.matrix_world.translation.y,4)],'triangles':digest(o)} for o in obs]
  if lod==0 and not (pre/(name+'.png')).exists():render(name,holder)
  elif name=='Subway' and lod==0 and not (pre/'Subway_Interior.png').exists():render(name,holder)
  bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(f),use_anim=False)
  q=[o for o in bpy.context.scene.objects if o.type=='MESH'];actual=sum(digest(o) for o in q);assert triangles==actual,(name,lod,triangles,actual)
  bb2=bounds(q);assert max(abs(a-b) for A,B in zip(bb,bb2) for a,b in zip(A,B))<.002,(name,lod,bb,bb2)
  rows.append(dict(lod=lod,fbx=str(f.relative_to(delivery).as_posix()),triangles=actual,sha256=sha(f),boundsBlender=bb2,extentUnity=[round(bb2[1][k]-bb2[0][k],4) for k in (0,2,1)],materials=names,maps=matinfo,parts=parts))
  print('FBX_VERIFIED',name,lod,actual,flush=True)
 report[name]={'source':source,'license':'CC0 1.0','sourcePage':'https://tevy.dev/models/'+source,'adapted':name=='Workcart','maps':matinfo,'lods':rows}
 (r/'REPORT.json').write_text(json.dumps(report,indent=2))
# Guard against overwriting any active file; release owner checks this manifest before copying.
entries=[{'path':p.relative_to(delivery).as_posix(),'sha256':sha(p),'bytes':p.stat().st_size,'expectedLive':'ABSENT'} for p in sorted(delivery.rglob('*')) if p.is_file()]
(r/'DELIVERY_MANIFEST.json').write_text(json.dumps(entries,indent=2))
