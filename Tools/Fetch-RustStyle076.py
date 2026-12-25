"""Rebuild licensed UI assets; run from the Unity project with Pillow, fonttools and resvg-py installed."""
from pathlib import Path
import concurrent.futures as cf, hashlib, io, json, os, re, struct, time, urllib.request as req, urllib.parse as url, uuid, wave
from PIL import Image, ImageOps
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from resvg_py import svg_to_bytes
root=Path(__file__).resolve().parents[1]
base=root/'Assets/UI/RustStyle'
def dest(group,name):
    return base/group/'Resources/Sector17/RustStyle'/group/name
def write(p,b):
    p.parent.mkdir(parents=True,exist_ok=True)
    if not p.exists() or p.read_bytes()!=b: p.write_bytes(b)
def get(u):
    for i in range(3):
        try:
            with req.urlopen(req.Request(u,headers={'User-Agent':'Sector17Assets/0.076 (game asset attribution)'}),timeout=15) as r: return r.read()
        except Exception:
            if i==2:raise
            time.sleep(i+1)
def sha(b):return hashlib.sha256(b).hexdigest()
def guid(p):return uuid.uuid5(uuid.NAMESPACE_URL,'sector17-ruststyle/'+p.relative_to(root).as_posix()).hex
def meta(p,template=None):
    f=Path(str(p)+'.meta')
    if f.exists() and template is None:return
    if template:
        s=re.sub(r'(?m)^guid: .*','guid: '+guid(p),template,count=1)
    else:
        s='fileFormatVersion: 2\nguid: '+guid(p)+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' if p.is_dir() else 'fileFormatVersion: 2\nguid: '+guid(p)+'\n'
    write(f,s.encode())
texmeta=(root/'Assets/Materials/RustCar/Iron.png.meta').read_text()
def png(p,im,repeat=False):
    data=io.BytesIO();im.save(data,format='PNG');write(p,data.getvalue())
    s=texmeta
    for k,v in {'enableMipMap':0,'spriteMode':1,'spriteMeshType':0,'nPOTScale':0,'textureType':8,'textureCompression':0,'alphaIsTransparency':1,'spriteGenerateFallbackPhysicsShape':0,'wrapU':0 if repeat else 1,'wrapV':0 if repeat else 1,'wrapW':0 if repeat else 1,'maxTextureSize':512}.items():s=re.sub(r'(?m)^(\s*'+k+'): .*',r'\g<1>: '+str(v),s)
    s=re.sub(r'(?m)^(\s*spriteID): .*',r'\g<1>: '+guid(p),s);meta(p,s)
    return sha(data.getvalue())
pin='https://raw.githubusercontent.com/waysidemapping/pinhead/492a9fefac4d579f9e34a42b2d7a22e973ad4eee/icons/'
wiki={'settings':'Gear (89378) - The Noun Project.svg','headlights':'ISO 7000 - Ref-No 0083.svg','backpack':'Backpack (2551) - The Noun Project.svg'}
names={'health':'heart','energy':'bolt','water':'droplet','food':'apple','fuel':'gasoline_pump','lock':'locked_lock_with_keyhole','skull':'skull','chevron-left':'tall_chevron_up','chevron-right':'tall_chevron_up'}
def icon(item):
    key,value=item
    if key in wiki:
        n=value.replace(' ','_');h=hashlib.md5(n.encode()).hexdigest();u='https://upload.wikimedia.org/wikipedia/commons/'+h[0]+'/'+h[:2]+'/'+url.quote(n);page='https://commons.wikimedia.org/wiki/File:'+url.quote(n)
    else:u=pin+value+'.svg';page='https://github.com/waysidemapping/pinhead'
    b=get(u);assert b'<svg' in b
    im=Image.open(io.BytesIO(svg_to_bytes(svg_string=b.decode('utf-8-sig'),width=512,height=512,skip_system_fonts=True))).convert('RGBA')
    mask=im.getchannel('A');mask=mask.crop(mask.getbbox());mask.thumbnail((216,216),Image.Resampling.LANCZOS)
    if 'chevron' in key:mask=mask.transpose(Image.Transpose.ROTATE_90 if key.endswith('left') else Image.Transpose.ROTATE_270)
    out=Image.new('RGBA',(256,256),(255,255,255,0));fg=Image.new('RGBA',mask.size,(255,255,255,255));fg.putalpha(mask);out.paste(fg,((256-mask.width)//2,(256-mask.height)//2));assert out.getchannel('A').getextrema()==(0,255)
    p=dest('Icons',key+'.png');return (key,page,'CC0 / public domain (see source)',u,sha(b),png(p,out))
def texture(item):
    name,asset=item;api='https://api.polyhaven.com/files/'+asset
    info=json.loads(get(api));rec=next(v for k,v in info.items() if k.lower() in ('diff','diffuse','albedo'))['1k']['jpg'];u=rec['url'];b=get(u);assert len(b)==rec['size']
    im=Image.open(io.BytesIO(b)).convert('L');assert min(im.size)>=512
    im=ImageOps.autocontrast(im,cutoff=1).resize((512,512),Image.Resampling.LANCZOS);p=dest('Textures',name+'.png')
    return name,'https://polyhaven.com/a/'+asset,'CC0 https://polyhaven.com/license',u,sha(b),png(p,im,True)
def font():
    uri='https://raw.githubusercontent.com/google/fonts/main/ofl/robotocondensed/';u=uri+'RobotoCondensed%5Bwght%5D.ttf';b=get(u);tt=TTFont(io.BytesIO(b));assert all(c in tt.getBestCmap() for c in list(range(1040,1104))+[1025,1105])
    tt=instantiateVariableFont(tt,{'wght':500},inplace=True);tt.recalcTimestamp=False
    out=io.BytesIO();tt.save(out);write(dest('Fonts','RobotoCondensed.ttf'),out.getvalue());write(base/'Licenses/RobotoCondensed-OFL.txt',get(uri+'OFL.txt'))
    return 'RobotoCondensed','https://github.com/google/fonts/tree/main/ofl/robotocondensed','SIL Open Font License 1.1 (NOT CC0)',u,sha(b),sha(out.getvalue())
def audio():
    src=root/'Assets/Audio/Car/headlight_switch.wav';raw=src.read_bytes()
    with wave.open(str(src)) as f:rate=f.getframerate();assert f.getsampwidth()==2 and f.getnchannels()==1;samples=[x[0] for x in struct.iter_unpack('<h',f.readframes(f.getnframes()))]
    peak=max(range(len(samples)),key=lambda i:abs(samples[i]));records=[]
    for name,length,pre in [('click',.23,.035),('hover',.095,.012)]:
        n=min(len(samples),round(rate*length));start=max(0,min(len(samples)-n,peak-round(rate*pre)));s=samples[start:start+n]
        vals=[int(v*min(1,i/(.002*rate),(n-1-i)/(.012*rate))) for i,v in enumerate(s)];assert max(map(abs,vals))>100
        out=io.BytesIO()
        with wave.open(out,'wb') as f:f.setparams((1,2,rate,0,'NONE','not compressed'));f.writeframes(struct.pack('<'+'h'*n,*vals))
        p=dest('Audio',name+'.wav');write(p,out.getvalue());meta(p,Path(str(src)+'.meta').read_text());records.append((name,'https://freesound.org/people/khenshom/sounds/504954/','CC0 1.0; recorded by khenshom','Assets/Audio/Car/headlight_switch.wav (frames %d:%d)'%(start,start+n),sha(raw),sha(out.getvalue())))
    return records
if __name__=='__main__':
    rows=audio();tasks=[(icon,a) for a in dict(names,**wiki).items()]+[(texture,('metal-grain','rusty_metal_04')),(texture,('concrete-grain','concrete_floor_worn_001')),(lambda _:font(),None)]
    errors=[]
    with cf.ThreadPoolExecutor(max_workers=7) as pool:
        futures={pool.submit(fn,a):str(a) for fn,a in tasks}
        for fut in cf.as_completed(futures):
            try:r=fut.result();rows.append(r);print('OK',r[0],flush=True)
            except Exception as e:errors.append(str((futures[fut],repr(e))));print('ERROR',errors[-1],flush=True)
    body=['# Sector 17 / interface assets','', 'Icons rasterized from the listed public-domain vectors; game-specific names are aliases. Textures are 512px grayscale adaptations of genuine seamless Poly Haven photographs. Audio is edited field recording, not synthesized. Roboto Condensed Medium is separately licensed under SIL OFL 1.1; see Licenses/RobotoCondensed-OFL.txt.','']
    for name,page,license,url_,a,b in sorted(rows):body+=['## '+name,'- Source: '+page,'- License: '+license,'- Input: '+url_,'- SHA256 source: '+a,'- SHA256 imported file: '+b,'']
    write(base/'CREDITS.md','\n'.join(body).encode())
    for p in (dest('Fonts','RobotoCondensed.ttf'),base/'Licenses/RobotoCondensed-OFL.txt',base/'CREDITS.md',root/'Assets/Sector17/Runtime/RustUITheme.cs'):
        if p.exists() and not Path(str(p)+'.meta').exists():meta(p)
    for group in ('Icons','Textures','Fonts','Audio','Licenses'):
        d=base/group
        if d.exists():
            for p in [d]+[f for f in d.rglob('*') if f.is_dir()]: meta(p)
    # The binary distribution embeds this font; ship its OFL notice beside the player.
    notices=root/'Assets/StreamingAssets/ThirdParty/RustUI076'
    for target,source in [('CREDITS.txt',base/'CREDITS.md'),('RobotoCondensed-OFL.txt',base/'Licenses/RobotoCondensed-OFL.txt')]:
        if source.exists():
            out=notices/target;write(out,source.read_bytes());meta(out)
    if notices.exists():
        for d in [notices,notices.parent,notices.parent.parent]:meta(d)
    meta(base)
    if errors:raise SystemExit('; '.join(errors))
