"""Fetch the Sector 17 forest/road scene CC0 sources. Python 3.9+ standard library only.
Usage: python download_environment_048.py <staging-root>. Reruns verify and reuse completed files.
GLTF source descriptors and individual buffers may be <50KiB; renderable delivered models are verified separately.
"""
import argparse, concurrent.futures, hashlib, json, os, struct, time
from pathlib import Path
from urllib.request import Request,urlopen
from urllib.parse import urlparse,unquote
from threading import Lock
P=argparse.ArgumentParser();P.add_argument('out',type=Path);args=P.parse_args();out=args.out.resolve()
models=('dead_tree_trunk','rock_moss_set_01','barrel_03','old_military_crate','concrete_road_barrier','stone_fire_pit','metal_jerrycan')
surfaces=('forrest_ground_03','muddy_tracks','mossy_rock')
ua='Sector17/0.48 (Unity game environment; https://github.com/wished2die/sector-17game)'
lockfile=Path(__file__).resolve().with_name('SOURCE_LOCK_048.json');lock=json.loads(lockfile.read_text(encoding='utf-8')) if lockfile.exists() else {}
credit='CC0 1.0 Universal https://creativecommons.org/publicdomain/zero/1.0/'
def get(url):
    for attempt in range(4):
        try:
            assert urlparse(url).scheme=='https' and urlparse(url).hostname in ('api.polyhaven.com','dl.polyhaven.org','cdn.polyhaven.com','tevy.dev','upload.wikimedia.org'),url
            with urlopen(Request(url,headers={'User-Agent':ua}),timeout=90) as r:
                if r.headers.get_content_type()=='text/html': raise ValueError('HTML response: '+url)
                return r.read()
        except Exception:
            if attempt==3: raise
            time.sleep(2**attempt)
def api(path): return json.loads(get('https://api.polyhaven.com/'+path))
def jpeg_size(data):
    pos=2
    while pos < len(data):
        if data[pos]!=255: raise ValueError('Invalid JPEG')
        while data[pos]==255: pos+=1
        marker=data[pos];pos+=1
        if marker in (0xC0,0xC1,0xC2): return struct.unpack_from('>HH',data,pos+3)[::-1]
        pos+=struct.unpack_from('>H',data,pos)[0]
    raise ValueError('No JPEG size')
def verify(path,data,info):
    suffix=path.suffix.lower();assert len(data)==info.get('size',len(data)) and len(data)>0
    if 'sha256' in info: assert hashlib.sha256(data).hexdigest()==info['sha256']
    if 'md5' in info: assert hashlib.md5(data).hexdigest()==info['md5']
    dims=None
    if suffix in ('.jpg','.jpeg','.png','.glb'): assert len(data)>50*1024,(path,len(data))
    if suffix=='.jpg':
        assert data[:3]==b'\xff\xd8\xff';dims=jpeg_size(data)
    if suffix=='.png':
        assert data.startswith(b'\x89PNG\r\n\x1a\n');dims=struct.unpack_from('>II',data,16)
    if dims and not info.get('photo'): assert max(dims)==2048,(path,dims)
    if suffix=='.gltf': assert json.loads(data)['asset']['version']=='2.0'
    if suffix=='.glb':
        assert struct.unpack_from('<4sII',data)==(b'glTF',2,len(data))
        g=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]]);assert g['meshes'] and g['materials'] and g['accessors']
    return {'size':len(data),'sha256':hashlib.sha256(data).hexdigest(),'dimensions':dims}
def download(entry):
    path,info,id=entry
    if lock:
        expected=lock[path.as_posix()]
        assert expected['asset']==id and expected['url']==info['url'] and expected['size']==info.get('size',expected['size']),('Changed upstream source',path)
        info=dict(info,sha256=expected['sha256'])
    path=out/path;path.parent.mkdir(parents=True,exist_ok=True)
    data=None
    if path.exists():
        try:
            data=path.read_bytes();verify(path,data,info)
        except Exception:data=None
    if data is None: data=get(info['url'])
    report=verify(path,data,info)
    if not path.exists() or path.read_bytes()!=data:
        tmp=path.with_suffix(path.suffix+'.part');tmp.write_bytes(data);os.replace(tmp,path)
    print(path.relative_to(out),report['size'],flush=True)
    return dict(asset=id,path=path.relative_to(out).as_posix(),url=info['url'],**report)
entries=[];assets=[];todo=[]
ct=api('assets?t=textures');cm=api('assets?t=models')
for aid in models+surfaces:
    model=aid in models;p=api('files/'+aid);m=(cm if model else ct)[aid]
    assets.append(dict(id=aid,provider='Poly Haven',page='https://polyhaven.com/a/'+aid,license='https://polyhaven.com/license',authors=m.get('authors',{}),category='model' if model else 'terrain',description=m.get('description','')))
    if model:
        f=p['gltf']['2k']['gltf'];folder=Path('Sources')/aid;entries.append((folder/(aid+'.gltf'),f,aid))
        if aid=='rock_moss_set_01': entries.append((folder/'textures'/(aid+'_arm_2k.jpg'),p['arm']['2k']['jpg'],aid))
        for name,sub in f['include'].items():
            dest=folder/unquote(name);assert dest.is_relative_to(folder) and '..' not in dest.parts
            entries.append((dest,sub,aid))
    else:
        for kind,name in [('Diffuse','albedo'),('nor_dx','normal_dx'),('Rough','roughness'),('AO','ao'),('Displacement','height')]:
            info=p[kind]['2k']['jpg'];entries.append((Path('Assets/Textures/Environment')/aid/(aid+'_'+name+'_2k.jpg'),info,aid))
for slug in ('scots-pine','norway-spruce','corrugated-sheet-barricade-fence'):
    aid=slug.replace('-','_');page='https://tevy.dev/models/'+slug; meta=json.loads(get(page+'.json'));assert meta['license']=='CC0-1.0' and meta['version']==1
    assets.append(dict(id=aid,provider='tevy',authors={'tevy':'Asset author'},page=page,license=page,category='model',description=meta['description']))
    for f in meta['files']:
        if 'barricade' in slug and f['lod']!=0:continue
        assert 0<=f['lod']<=2 and f['path'].startswith('/models/'+slug+'/v1/')
        entries.append((Path('Sources')/aid/('LOD%d.glb'%f['lod']),{'url':'https://tevy.dev'+f['path'],'size':f['bytes'],'sha256':f['sha256']},aid))
assets.append(dict(id='campfire_flame',provider='Wikimedia Commons',authors={'Thisik':'Original photograph'},page='https://commons.wikimedia.org/wiki/File:Fire_in_night.jpg',license='https://commons.wikimedia.org/wiki/File:Fire_in_night.jpg',category='vfx',description='A real wood fire at night, photograph by Thisik, dedicated to CC0 1.0.'))
entries.append((Path('Sources/campfire_flame/Fire_in_night.jpg'),dict(url='https://upload.wikimedia.org/wikipedia/commons/c/c0/Fire_in_night.jpg',size=1293193,sha256='2097e05ecbc98432dcbf019789563caa51a91c3d23b7cba6d99da8e23e9edef1',photo=True),'campfire_flame'))
with concurrent.futures.ThreadPoolExecutor(max_workers=5) as pool: rows=list(pool.map(download,entries))
for aid in models:
    folder=out/'Sources'/aid; g=json.loads((folder/(aid+'.gltf')).read_bytes())
    for b in g['buffers']: assert (folder/unquote(b['uri'])).stat().st_size==b['byteLength']
    for t in g.get('images',[]): assert (folder/unquote(t['uri'])).is_file()
    assert g['meshes'] and g['materials']
db={'license':credit,'assets':assets,'files':rows}
(out/'SOURCE_MANIFEST.json').write_text(json.dumps(db,ensure_ascii=False,indent=2),encoding='utf-8')
dst=out/'Assets/Models/Environment';dst.mkdir(parents=True,exist_ok=True)
lines=['Sector 17 | Forest roadside | CC0 asset credits',credit,'', 'Assets from Poly Haven (https://polyhaven.com/), tevy, and a CC0 photograph from Wikimedia Commons. Source downloads and SHA-256:', '']
for item in assets:
    lines.extend([item['id']+' - '+item['provider'],item['page'],'License: '+credit+' | '+item['license'],'Authors: '+', '.join(item.get('authors',{}))])
    for r in rows:
        if r['asset']==item['id']:lines.append('  '+r['path']+' | '+str(r['size'])+' bytes | '+r['sha256']+' | '+r['url'])
    lines.append('')
(dst/'ASSETS_CREDITS.txt').write_text('\n'.join(lines)+'\n',encoding='utf-8')
print('OK',len(assets),'assets',len(rows),'files',sum(r['size'] for r in rows),'bytes',flush=True)
