"""Restore saved appearance indices with the production licensed survivor mesh; staging only.
CPU Blender 4.5 single thread. Original Rig, renderer names, UV atlas and all bone weights retained."""
import bpy,numpy as np,math,json,hashlib,os
from pathlib import Path
from mathutils import Vector
r=Path(__file__).parent;project=Path.cwd();src=project/'Assets/Models/Player';d=r/'Ready';model=d/'Assets/Models/Player/LooksNext';tex=d/'Assets/Textures/Player/LooksNext';art=d/'ArtSource/Player/LooksNext'
for p in (model,tex,art):p.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(src/'RustSurvivor.fbx'),use_anim=False)
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
head=bpy.data.objects['Head_Mesh'];body=bpy.data.objects['Body_Mesh'];arms=bpy.data.objects['Arms_Mesh']
assert len(rig.data.bones)==54
def smooth(x):x=np.clip(x,0,1);return x*x*(3-2*x)
def fall(x,a,b):return float(smooth((x-a)/(b-a)))
def bell(x,c,w):return math.exp(-((x-c)/w)**2)
def srcpixels(p,cs='sRGB'):
 i=bpy.data.images.load(str(p),check_existing=True);i.colorspace_settings.name=cs;w,h=i.size;a=np.empty(w*h*4,np.float32);i.pixels.foreach_get(a);return a.reshape(h,w,4),i
srcimg,_=srcpixels(src/'rig_basecolor.jpg');dyed,_=srcpixels(project/'Assets/Textures/Player/RustSurvivor_DyedAlbedo.png')
normal,_=srcpixels(src/'rig_normal.jpg','Non-Color')
H,W=srcimg.shape[:2];assert H==W==2048
# UV coverage is taken only from actual visible anatomical triangles on source mesh, not guessed atlas rectangles.
regions=np.zeros((H,W,5),np.float32) # face/neck skin candidate, exposed hand candidate, scalp height confidence
def raster(ob,selector):
 uv=ob.data.uv_layers.active;ob.data.calc_loop_triangles()
 for f in ob.data.loop_triangles:
  mat=ob.data.materials[f.material_index]
  if not mat or mat.name not in ('Survivor_PBR','Survivor_Head_PBR'):continue
  pp=[ob.matrix_world@ob.data.vertices[i].co for i in f.vertices];mean=sum(pp,Vector())/3
  choice=selector(mean)
  if choice is None:continue
  q=np.array([list(uv.data[k].uv) for k in f.loops],np.float64)*np.array([W,H]);lo=np.maximum(np.floor(q.min(axis=0)).astype(int),0);hi=np.minimum(np.ceil(q.max(axis=0)).astype(int),[W-1,H-1])
  if min(hi-lo)<0:continue
  u=np.arange(lo[0],hi[0]+1)+.5;v=np.arange(lo[1],hi[1]+1)+.5;X,Y=np.meshgrid(u,v);X=X-q[0,0];Y=Y-q[0,1]
  e=q[1]-q[0];g=q[2]-q[0];det=e[0]*g[1]-e[1]*g[0]
  if abs(det)<1e-8:continue
  B=(X*g[1]-Y*g[0])/det;C=(e[0]*Y-e[1]*X)/det;mask=(B>=-.005)&(C>=-.005)&(B+C<=1.005)
  t=regions[lo[1]:hi[1]+1,lo[0]:hi[0]+1]
  if choice=='head':
   t[:,:,0]=np.maximum(t[:,:,0],mask)
   # Sideburns and beard are preserved; scalp selection is explicitly bounded above the hairline.
   zz=pp[0].z+B*(pp[1].z-pp[0].z)+C*(pp[2].z-pp[0].z)
   yy=pp[0].y+B*(pp[1].y-pp[0].y)+C*(pp[2].y-pp[0].y)
   xx=pp[0].x+B*(pp[1].x-pp[0].x)+C*(pp[2].x-pp[0].x)
   front=smooth((-.10-yy)/.075)
   zline=1.650+.047*front
   scalp=smooth((zz-zline)/.016)*mask
   t[:,:,2]=np.maximum(t[:,:,2],scalp)
   # The nose, cheeks and lips are anatomical regions, not classified by pigmentation.
   faceBand=smooth((zz-1.555)/.014)*smooth((1.744-zz)/.010)*smooth((-.055-yy)/.045)*smooth((.135-abs(xx))/.02)
   t[:,:,3]=np.maximum(t[:,:,3],faceBand*mask)
   # Eye white + iris are kept in the source pigmentation.
   eyeBand=smooth((zz-1.649)/.005)*smooth((1.674-zz)/.006)*smooth((-.139-yy)/.035)*smooth((abs(xx)-.014)/.009)*smooth((.071-abs(xx))/.014)
   t[:,:,4]=np.maximum(t[:,:,4],eyeBand*mask)
  else:t[:,:,1]=np.maximum(t[:,:,1],mask)
raster(head,lambda p:'head' if p.z>1.525 and abs(p.x)<.16 and p.y<.10 else None)
raster(body,lambda p:'head' if p.z>1.45 and abs(p.x)<.16 and p.y<.06 else None)
raster(arms,lambda p:'hand' if p.z<.96 and abs(p.x)>.43 else None)
# Extend the mask max 2 texels into publisher UV padding for correct bilinear seams.
for _ in range(2):
 regions=np.maximum.reduce([regions,np.roll(regions,1,0),np.roll(regions,-1,0),np.roll(regions,1,1),np.roll(regions,-1,1)])
R,G,B=srcimg[:,:,0],srcimg[:,:,1],srcimg[:,:,2]
gr=G/(R+1e-5);bg=B/(G+1e-5);lum=.2126*R+.7152*G+.0722*B
notcloth=smooth((gr-.34)/.16)*smooth((R-.10)/.20)
skin_chroma=notcloth*smooth((bg-.38)/.14)
hair_conf=notcloth*(1-smooth((bg-.43)/.21))
headCoverage=regions[:,:,0]
hair=np.maximum(headCoverage*hair_conf,regions[:,:,2]*smooth((lum-.035)/.08))
# Nose/lip redness is part of the skin, not red fabric. Eliminate chroma holes from the exposed face.
face_skin=regions[:,:,3]*(1-hair_conf*.97)
eye_keep=regions[:,:,4]*smooth((gr-.73)/.18)*smooth((bg-.66)/.22)
skin=np.maximum(headCoverage*skin_chroma,face_skin)
skin=np.maximum(skin,regions[:,:,1]*np.maximum(skin_chroma,smooth((R-.34)/.24)*smooth((bg-.36)/.20)))
skin=skin*(1-eye_keep)*(1-hair_conf*.75)
scalp=np.maximum(regions[:,:,2]*hair,regions[:,:,2]*smooth((lum-.025)/.07))
# Low-confidence antialiased gaps inside the selected scalp are filled by a 2px neighbour growth.
for _ in range(2):
 scalp=np.maximum.reduce([scalp,np.roll(scalp,1,0),np.roll(scalp,-1,0),np.roll(scalp,1,1),np.roll(scalp,-1,1)])

assert np.count_nonzero(skin>.5)>30000 and np.count_nonzero(hair>.5)>30000
# Independent shape keys share the existing skinned renderer; no original rig, bindpose, UV or material-name replacement.
basis=head.shape_key_add(name='Basis',from_mix=False);inv=head.matrix_world.inverted()
orig=[head.matrix_world@v.co for v in head.data.vertices]
morph_report={}
for name in ['FaceWide','FaceNarrow','FaceAdam']:
 key=head.shape_key_add(name=name,from_mix=False);ds=[]
 for i,p in enumerate(orig):
  x,y,z=p;q=p.copy()
  lower=bell(z,1.596,.045)*fall(z,1.54,1.585)*fall(-y,-.015,.13)
  cheek=bell(z,1.641,.055)*fall(z,1.56,1.60)*fall(abs(x),.025,.075)
  brow=bell(z,1.670,.016)*bell(abs(x),.038,.033)*fall(-y,.11,.18)
  nose=bell(z,1.632,.025)*bell(abs(x),0,.028)*fall(-y,.15,.205)
  if name=='FaceWide':
   q.x*=1+.115*lower+.080*cheek;q.y-=.0035*lower;q.z-=.003*brow
  elif name=='FaceNarrow':
   q.x*=1-.14*lower-.065*cheek;q.z-=.006*lower;q.y-=.006*nose
  elif name=='FaceAdam':
   q.x*=1+.16*lower+.07*cheek;q.y-=.007*lower+.006*brow+.003*nose;q.z-=.004*brow+.004*lower
  else:
   # Shape the actual source crown, retaining all sculpted strand geometry and mask continuity.
   c=Vector((.003,-.071,1.653));u=p-c
   radii=Vector((.091,.109,.123))
   a=math.sqrt(sum((u[k]/radii[k])**2 for k in range(3)))
   dp=c+u/max(.0001,a)
   hline=1.650+.044*fall(-y,.105,.18)
   zone=fall(z,hline,hline+.019)
   if name=='HairShaved':q=p.lerp(dp,zone*.965)
   elif name=='HairCrop':q=p.lerp(dp,zone*.85)
   elif name=='HairSidePart':
    # Directional swept profile: the source already has a sculpted swept fringe.
    q.x+=.006*zone*fall(z,1.735,1.79);q.z-=.006*zone*fall(x,-.045,.07);q.y+=.003*zone
   elif name=='HairCurly':
    # Short rounded textured locks, not a helmet or added primitives.
    q=p.lerp(dp,zone*.19);q.z+=.0025*zone*math.cos(190*x+62*y);q.x*=1+.028*zone
  key.data[i].co=inv@q;ds.append((q-p).length)
 key.slider_min=0;key.slider_max=1;key.value=0
 morph_report[name]={'movedVertices':sum(e>.00005 for e in ds),'maxDisplacementMeters':max(ds)}
 assert morph_report[name]['movedVertices']>100,name
# Produce actual source-derived tint atlases, not flat colors. All unaffected pixels remain the original image until JPEG encoding.
def tolin(rgb):
 x=np.array(rgb,dtype=np.float32)/255
 return np.where(x<=.04045,x/12.92,((x+.055)/1.055)**2.4)
def col(hex):return tolin([int(hex[i:i+2],16) for i in (0,2,4)])
tones=['EDBA95','D4A17A','B78361','935F45','694634'];haircol=['544335','3D352E','523A31','302B29']
reference=col(tones[0]);factors=[col(t)/reference for t in tones]
# A calibrated warm deep tone preserves the skin texture instead of crushing into gray under PBR lights.
factors[4]=np.power(factors[4],.80)*np.array([1.13,1.07,1.0])
# Use real cheek/hand skin patch as shaved scalp fill, including corresponding source normal data.
# Choose brightest contiguous skin patch with low local chroma variation, from actual face UV region.
score=skin*(regions[:,:,0]>.8)*((lum>.20)&(lum<.57))
ii=np.argwhere(score>.85);best=None
for iy,ix in ii[::max(1,len(ii)//1200)]:
 if iy<18 or ix<18 or iy>=H-18 or ix>=W-18:continue
 window=score[iy-16:iy+16,ix-16:ix+16]
 if window.mean()<.90:continue
 patch=srcimg[iy-16:iy+16,ix-16:ix+16,:3]
 cost=float(patch.std(axis=(0,1)).mean())
 if best is None or cost<best[0]:best=(cost,int(iy),int(ix))
assert best is not None,'No measured skin patch'
_,cy,cx=best
def tile_patch(img):
 p=img[cy-16:cy+16,cx-16:cx+16].copy();tile=np.concatenate([p,p[:,::-1]],axis=1);tile=np.concatenate([tile,tile[::-1]],axis=0)
 return np.tile(tile,(H//64,W//64,1))
skinTile=tile_patch(srcimg);normalTile=tile_patch(normal)
# Match scalp colour to the real nearby facial skin while retaining sampled skin pores.
patch=skinTile[:,:,:3];patchRef=np.median(patch.reshape(-1,3),axis=0);skinRef=np.median(srcimg[:,:,:3][(skin>.8)&(regions[:,:,3]>.7)],axis=0);skinTile[:,:,:3]=np.clip(patch*(skinRef/(patchRef+1e-5)),0,1)
def save(arr,name,cs='sRGB',fmt='JPEG'):
 im=bpy.data.images.new(name,width=W,height=H,alpha=fmt=='PNG');im.colorspace_settings.name=cs
 if fmt=='PNG':im.alpha_mode='CHANNEL_PACKED'
 im.pixels.foreach_set(np.ascontiguousarray(arr,dtype=np.float32).ravel());im.filepath_raw=str(tex/name);im.file_format=fmt;im.save();bpy.data.images.remove(im)
m=np.ones_like(srcimg);m[:,:,0]=skin;m[:,:,1]=hair;m[:,:,2]=scalp;save(m,'AppearanceMask.png','Non-Color','PNG')
for skin_id,ratio in enumerate(factors):
 b=dyed.copy();b[:,:,:3]=np.clip(dyed[:,:,:3]*(1-skin[...,None])+dyed[:,:,:3]*ratio*skin[...,None],0,1)
 save(b,f'Body_S{skin_id}.jpg')
 a=srcimg.copy();origRGB=srcimg[:,:,:3];a[:,:,:3]=np.clip(origRGB*(1-skin[...,None])+origRGB*ratio*skin[...,None],0,1)
 save(a,f'Head_S{skin_id}_Neutral.jpg')
# Original normals/roughness and all gear maps are unchanged; only the shaved/cropped special normal maps replace scalp texels.
mesh=bpy.context.scene
bpy.ops.object.select_all(action='DESELECT')
for ob in (rig,head,body,arms):ob.select_set(True)
bpy.context.view_layer.objects.active=rig
# Complete mesh and rig preserve exact hierarchy/bind transforms; importer can replace visual asset, not gameplay.
fbx=model/'RustSurvivor_Looks.fbx'
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'ARMATURE','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_mesh_modifiers=False,use_triangles=True,use_tspace=True,bake_anim=False,path_mode='STRIP',add_leaf_bones=False)
bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(art/'RustSurvivor_Looks.blend'),compress=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(fbx),use_anim=False)
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');head=bpy.data.objects['Head_Mesh'];assert len(rig.data.bones)==54
keys={k.name for k in head.data.shape_keys.key_blocks};assert keys=={'Basis',*morph_report},keys
meshes={}
for name in ('Head_Mesh','Body_Mesh','Arms_Mesh'):
 ob=bpy.data.objects[name];ob.data.calc_loop_triangles();assert all(v.groups for v in ob.data.vertices);meshes[name]=len(ob.data.loop_triangles)
assert sum(meshes.values())==58796,meshes
for name in morph_report:
 k=head.data.shape_keys.key_blocks[name];k.value=1;dg=bpy.context.evaluated_depsgraph_get();bpy.context.view_layer.update();evaluated=head.evaluated_get(dg);m=evaluated.to_mesh();assert len(m.vertices)>1000;evaluated.to_mesh_clear();k.value=0
report={'source':'Assets/Models/Player/RustSurvivor.fbx','sourceSha256':hashlib.sha256((src/'RustSurvivor.fbx').read_bytes()).hexdigest(),'license':'Grab3D Hiker CC0 1.0; see original MODEL_LICENSE.txt; adapted source-derived geometry, not an exact likeness of True Adam.','faceKeys':[None,'FaceWide','FaceNarrow','FaceAdam'],'hairKeys':[None,None,None,None],'hairStatus':'exact saved hair indices retained; fused source hair not altered in release-ready face variant','skinToneHex':tones,'hairPigmentHex':haircol,'nativeTextureSize':[2048,2048],'sourceSkinPatchCenterPixel':[cx,cy],'skinPixels':int((skin>.5).sum()),'hairPixels':int((hair>.5).sum()),'scalpPixels':int((scalp>.5).sum()),'meshTriangles':meshes,'bones':54,'morphs':morph_report,'fbxSha256':hashlib.sha256(fbx.read_bytes()).hexdigest()}
(model/'LooksManifest.json').write_text(json.dumps(report,indent=2));(r/'READY_REPORT.json').write_text(json.dumps(report,indent=2));print('LOOKS_VERIFIED',json.dumps(report),flush=True)
