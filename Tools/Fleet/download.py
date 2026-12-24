"""Download Poly Haven CC0 assets. Run with Python 3.12 from the project root."""
from pathlib import Path
import json, hashlib, subprocess, concurrent.futures
cache=Path('Logs/FleetSources')
textures=Path('Assets/Textures/Vehicles')
raw=Path('Assets/Models/Vehicles/Raw')
for d in [cache,textures,raw]:d.mkdir(exist_ok=True,parents=True)
def get(url,path,md5=None):
    if path.exists() and (not md5 or hashlib.md5(path.read_bytes()).hexdigest()==md5):return
    assert url.startswith(('https://api.polyhaven.com/','https://dl.polyhaven.org/'))
    temp=cache/(path.name+'.tmp')
    subprocess.run(['curl.exe','--retry','3','-fsSL','-A','Sector17Fleet/1.0','-o',str(temp),url],check=True)
    if md5:assert hashlib.md5(temp.read_bytes()).hexdigest()==md5
    temp.replace(path)
def fetch(name):
    meta=cache/(name+'.json')
    get('https://api.polyhaven.com/files/'+name,meta)
    info=json.loads(meta.read_bytes())
    if 'fbx' in info:
        m=info['fbx']['2k']['fbx']
        get(m['url'],raw/(name+'.fbx'),m['md5'])
    else:
        for key in ['Diffuse','nor_gl','Rough','AO','Metal']:
            if key not in info:continue
            item=info[key]['2k']['jpg']
            get(item['url'],textures/(name+'_'+key+'.jpg'),item['md5'])
    print(name,flush=True)
if __name__=='__main__':
    with concurrent.futures.ThreadPoolExecutor(5) as pool:
        list(pool.map(fetch,'rusty_painted_metal green_metal_rust rusty_metal_04 rubber_tiles denim_fabric metal_jerrycan_green old_tyre rusted_wheel_rim_01 Barrel_01 metal_toolbox'.split()))
