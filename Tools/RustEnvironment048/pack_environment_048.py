"""Translate real PBR data to HDRP channel layout. Never generate stand-in albedo/normal/geometry.
Model: R Metal, G AO, B neutral detail mask, A smoothness. Terrain: B actual source displacement.
"""
import json,shutil,re,sys,hashlib
from pathlib import Path
root=Path(__file__).resolve().parent
sys.path.insert(0,str(root/'ToolsCache/pillow'));from PIL import Image,ImageOps,ImageChops
db=json.loads((root/'SOURCE_MANIFEST.json').read_text(encoding='utf-8'));geom=json.loads((root/'MESH_REPORT.json').read_text())
dst=root/'Assets/Models/Environment';doc={'models':[],'terrain':[]}
def path(p):return p.relative_to(root).as_posix()
def read(p):
 with Image.open(p) as im: im.load();return im.copy()
def save_mask(output,r,g,b,a):
 assert r.size==g.size==b.size==a.size
 img=Image.merge('RGBA',(r,g,b,a));assert any(lo!=hi for lo,hi in img.getextrema()),'Uniform derived mask'
 img.save(output,compress_level=7)
def copy(file,folder):
 target=folder/file.name
 if not target.exists() or file.read_bytes()!=target.read_bytes():shutil.copyfile(file,target)
 return target
for meta in db['assets']:
 id=meta['id']
 if meta['category']=='vfx':
  # Matte the dark background of the real CC0 wood-fire photograph. No simulated/noise/VFX pixels.
  photo=ImageOps.exif_transpose(read(root/'Sources/campfire_flame/Fire_in_night.jpg')).convert('RGB').crop((1190,980,2320,2640))
  r,g,b=photo.split(); alpha=ImageChops.subtract(r,b).point(lambda x:max(0,min(255,(x-44)*255//125)))
  w,h=photo.size
  horizontal=Image.new('L',(w,1));horizontal.putdata([max(0,min(255,x*255//70,(w-1-x)*255//70)) for x in range(w)])
  vertical=Image.new('L',(1,h));vertical.putdata([max(0,min(255,y*255//110,(h-1-y)*255//125)) for y in range(h)])
  alpha=ImageChops.multiply(alpha,ImageChops.multiply(horizontal.resize((w,h)),vertical.resize((w,h))))
  photo.putalpha(alpha);target=root/'Assets/Textures/Environment/campfire_flame/campfire_flame_rgba.png';target.parent.mkdir(parents=True,exist_ok=True);photo.save(target,compress_level=7)
  assert len(alpha.getcolors())>50 and alpha.getextrema()==(0,255) and target.stat().st_size>51200
  doc['effects']=[dict(id='campfire_flame',albedo=path(target),width=w,height=h,source=meta['page'],alpha='straight')];continue
 if meta['category']=='terrain':
  out=root/'Assets/Textures/Environment'/id
  tex={k:out/(id+'_'+k+'_2k.jpg') for k in ['albedo','normal_dx','roughness','ao','height']}
  for p in tex.values(): assert read(p).size==(2048,2048)
  mask=out/(id+'_mask_hdrp_2k.png')
  save_mask(mask,Image.new('L',(2048,2048),0),read(tex['ao']).convert('L'),read(tex['height']).convert('L'),ImageOps.invert(read(tex['roughness']).convert('L')))
  doc['terrain'].append(dict(id=id,**{k:path(p) for k,p in tex.items()},mask=path(mask),normalDX=True));continue
 out=dst/id;folder=(root/'Decoded'/id/'LOD0') if meta['provider']=='tevy' else root/'Sources'/id
 g=json.loads((folder/('model.gltf' if meta['provider']=='tevy' else id+'.gltf')).read_bytes())
 def tex(t):
  return None if t is None else folder/g['images'][g['textures'][t['index']]['source']]['uri']
 mats=[]
 for m in g['materials']:
  pbr=m['pbrMetallicRoughness'];al=tex(pbr.get('baseColorTexture'));norm=tex(m.get('normalTexture'));mr=tex(pbr.get('metallicRoughnessTexture'));ao=tex(m.get('occlusionTexture'))
  metallic=pbr.get('metallicFactor',1);rough=pbr.get('roughnessFactor',1)
  assert al and norm
  material=dict(slot=m['name'],albedo=path(copy(al,out)),normal=path(copy(norm,out)),normalDX=False,opacity='',roughness='',ao='',mask='',color=pbr.get('baseColorFactor',[1,1,1,1]),smoothness=1-rough,metallic=metallic,alphaCutout=(m.get('alphaMode')=='MASK'),cutoff=m.get('alphaCutoff',.5),doubleSided=m.get('doubleSided',False))
  if material['alphaCutout']:
   assert read(al).convert('RGBA').getchannel('A').getextrema()[0] <32 and read(al).convert('RGBA').getchannel('A').getextrema()[1]>224
  if id=='rock_moss_set_01':mr=folder/'textures'/(id+'_arm_2k.jpg')
  if mr:
   source=read(mr).convert('RGB'); channels=source.split()
   met=channels[2].point(lambda x:round(x*metallic));smooth=channels[1].point(lambda x:255-round(x*rough))
   if ao:oc=read(ao).convert('RGB').getchannel('R')
   elif '_arm_' in mr.name.lower():oc=channels[0]
   else:oc=Image.new('L',source.size,255)
   mask=out/(id+'_mask_hdrp.png');save_mask(mask,met,oc,Image.new('L',source.size,255),smooth)
   material['mask']=path(mask);material['smoothness']=1;material['metallic']=1
  mats.append(material)
 items=geom[id]
 names=set(x['slot'] for x in mats)
 for it in items:assert set(it['materials'])<=names,(id,it['materials'],names)
 obj=dict(id=id,path=items[0]['path'],materials=mats,dimensions=items[0]['dimensionsUnity'],triangles=items[0]['triangleCount'],lodPaths=[x['path'] for x in items] if id in ('norway_spruce','scots_pine') else [],variantPaths=[x['path'] for x in items[1:]] if id=='rock_moss_set_01' else [])
 doc['models'].append(obj)
# Assert every declared resource exists and is well-formed.
for model in doc['models']:
 for fp in [model['path']]+model['lodPaths']+model['variantPaths']:
  f=root/fp;assert f.read_bytes()[:18]==b'Kaydara FBX Binary' and 50*1024<f.stat().st_size<50*1024**2
 for m in model['materials']:
  for k in ['albedo','normal','mask']:
   if m[k]:
    p=root/m[k];image=read(p);assert image.width>0 and image.height>0 and p.stat().st_size>50*1024
for m in doc['terrain']:
 for k in ['albedo','normal_dx','roughness','ao','height','mask']:assert read(root/m[k]).size==(2048,2048)
(dst/'RustEnvironmentManifest.json').write_text(json.dumps(doc,ensure_ascii=False,indent=2),encoding='utf-8')
notes=['','Local game-ready derivatives:', 'FBX geometry uses metres with +Y up, triangulated UV-mapped original surfaces and lower-centre pivots. Logs, rocks and heavy static props simplified while retaining source UVs; six individual rock variations. Trees preserve all three original LOD meshes; lower LODs share LOD0 texture atlases. Opacity is in downloaded conifer albedo alpha. Metal rail/lumber IDs are their source models, not collision primitives.', 'HDRP model mask: metalness / AO / neutral detail mask / inverse roughness. Terrain mask: metalness / AO / real displacement / inverse roughness. Terrain normals are DirectX, model normals OpenGL. Values not supplied by an original use its material constants. RGBA data are conversions of the published sources, not generated substitutes.','']
for asset in doc['models']:
 notes.append(asset['id']+' | '+asset['path']+' | '+str(asset['triangles'])+' tris | '+str(asset['dimensions'])+' m (Unity XYZ)')
credits=dst/'ASSETS_CREDITS.txt';body=credits.read_text(encoding='utf-8').split('\nLocal game-ready derivatives:')[0].rstrip();credits.write_text(body+'\n'+'\n'.join(notes)+'\n',encoding='utf-8')
# Hash final authored content, excluding Unity .meta; reproducible selection only.
outfiles=[p for p in sorted((root/'Assets').rglob('*')) if p.is_file() and p.suffix!='.meta']
verify={'fileCount':len(outfiles),'bytes':sum(x.stat().st_size for x in outfiles),'maxSize':max(x.stat().st_size for x in outfiles),'sourceFiles':len(db['files']),'sourceBytes':sum(i['size'] for i in db['files']),'files':[{'path':path(f),'size':f.stat().st_size,'sha256':hashlib.sha256(f.read_bytes()).hexdigest()} for f in outfiles]}
(root/'DELIVERY_MANIFEST.json').write_text(json.dumps(verify,indent=2),encoding='utf-8')
print('PACK_OK',len(doc['models']),len(doc['terrain']),verify['fileCount'],verify['bytes'],verify['maxSize'],flush=True)
