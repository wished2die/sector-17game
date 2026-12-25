"""Fetch licensed, measured 2K tileable cloth/leather/metal maps for the 0.077 survivor. Python 3 + Pillow."""
from pathlib import Path
import concurrent.futures, hashlib, io, json, statistics, time, urllib.request, re, uuid
from PIL import Image,ImageOps,ImageStat
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Assets/Textures/Player/Raw/Tactical077'
CACHE=ROOT/'Logs/Survivor077/MaterialDownloads'
SLOTS={'Canvas077':('rough_linen',(75,77,52)),'Leather077':('brown_leather',(75,55,43)),'Hardware077':('metal_plate_02',None)}
def sha(b):return hashlib.sha256(b).hexdigest()
def write(p,b):
    if not p.exists() or p.read_bytes()!=b:
        p.parent.mkdir(parents=True,exist_ok=True)
        p.write_bytes(b)
def get(url):
    if not url.startswith(('https://api.polyhaven.com/','https://dl.polyhaven.org/','https://dl.polyhaven.com/')):raise ValueError(url)
    for i in range(3):
        try:
            with urllib.request.urlopen(urllib.request.Request(url,headers={'User-Agent':'Sector17Assets/0.077 (attributed game textures)'}),timeout=30) as resp:return resp.read()
        except OSError:
            if i==2:raise
            time.sleep(i+1)
def fixed_meta(p,template=None):
    f=Path(str(p)+'.meta')
    if f.exists():return
    guid=uuid.uuid5(uuid.NAMESPACE_URL,'sector17/survivor077/'+p.relative_to(ROOT).as_posix()).hex
    if template:
        s=re.sub(r'(?m)^guid: .*','guid: '+guid,template,count=1)
        s=re.sub(r'(?m)^(\s*wrap[UV]:) \d+',r'\1 0',s)
    elif p.is_dir():
        s='fileFormatVersion: 2\nguid: '+guid+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    else:
        s='fileFormatVersion: 2\nguid: '+guid+'\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    write(f,s.encode())
def one(item):
    slot,(asset,median_rgb)=item
    result={'slot':slot,'asset':asset,'page':'https://polyhaven.com/a/'+asset,'license':'CC0-1.0','source':{},'files':{}}
    api=json.loads(get('https://api.polyhaven.com/files/'+asset))
    info=json.loads(get('https://api.polyhaven.com/info/'+asset))
    result['authors']=list(info.get('authors',{}))
    maps={}
    for channel in ('Diffuse','nor_gl','arm'):
        entry=api[channel]['2k']['jpg']
        md5=entry['md5']
        cache=CACHE/(asset+'_'+channel+'_2k.jpg')
        raw=cache.read_bytes() if cache.exists() else b''
        if hashlib.md5(raw).hexdigest()!=md5:raw=get(entry['url'])
        if len(raw)!=entry['size'] or hashlib.md5(raw).hexdigest()!=md5:raise ValueError(entry['url'])
        with Image.open(io.BytesIO(raw)) as im:
            im.load()
            if im.format!='JPEG' or max(im.size)<2048:raise ValueError((entry['url'],im.size))
            rgb=im.convert('RGB')
        result['source'][channel]={'url':entry['url'],'size':len(raw),'dimensions':rgb.size,'sha256':sha(raw),'md5':md5}
        if abs(rgb.width/rgb.height-1)>0.08:raise ValueError((asset,'unexpected source aspect',rgb.size))
        maps[channel]=rgb if rgb.size==(2048,2048) else rgb.resize((2048,2048),Image.Resampling.LANCZOS)
        write(cache,raw)
    diffuse=maps['Diffuse']
    if median_rgb:
        # Keep the captured thread, stitch and wear variations; dye only the diffuse channels.
        med=ImageStat.Stat(diffuse).median
        diffuse=Image.merge('RGB',tuple(c.point([int(min(255,round(v*t/max(1,m)))) for v in range(256)]) for c,t,m in zip(diffuse.split(),median_rgb,med)))
    ao,rough,metal=maps['arm'].split()
    if slot!='Hardware077':metal=Image.new('L',rough.size,0) # Nonmetals.
    mask=Image.merge('RGBA',(metal,ao,Image.new('L',rough.size,0),ImageOps.invert(rough)))
    for suffix,im,template in [('BaseColor.jpg',diffuse,'rig_basecolor.jpg'),('NormalGL.jpg',maps['nor_gl'],'rig_normal.jpg'),('MaskMap.png',mask,'rig_mask_hdrp.png')]:
        fp=OUT/(slot+'_'+suffix)
        if suffix=='NormalGL.jpg' and maps['nor_gl'].size==tuple(result['source']['nor_gl']['dimensions']):
            raw=(CACHE/(asset+'_nor_gl_2k.jpg')).read_bytes()
        else:
            buf=io.BytesIO()
            if suffix.endswith('.jpg'):im.save(buf,format='JPEG',quality=94,subsampling=0)
            else:im.save(buf,format='PNG',compress_level=4)
            raw=buf.getvalue()
        with Image.open(io.BytesIO(raw)) as check:
            check.load()
            if check.size!=(2048,2048) or max(ImageStat.Stat(check).stddev)<0.5:raise ValueError(fp.name)
            ranges=check.getextrema()
        write(fp,raw)
        fixed_meta(fp,(ROOT/'Assets/Models/Player'/(template+'.meta')).read_text())
        result['files'][fp.name]={'bytes':len(raw),'sha256':sha(raw),'dimensions':[2048,2048],'channelRanges':ranges}
    return result
def main():
    OUT.mkdir(parents=True,exist_ok=True)
    for d in [OUT.parent.parent,OUT.parent,OUT]:fixed_meta(d)
    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
        results=list(pool.map(one,SLOTS.items()))
    doc={'license':'CC0-1.0','licenseURL':'https://polyhaven.com/license','materials':results,'processing':'2K source images. Olive and brown dye multiplies diffuse channels; unaltered OpenGL normals. R metallic, G occlusion, B unused, A inverse roughness from source ARM. Tile UV0. Base face/skin and shoe outsole use original licensed character atlas.'}
    fp=OUT/'SOURCES.json';write(fp,(json.dumps(doc,indent=2)+'\n').encode());fixed_meta(fp)
    for r in results: print(r['slot'],r['asset'],len(r['files']),'maps verified')
if __name__=='__main__':main()
