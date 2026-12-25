"""Download original CC0 Poly Haven tiles into the ignored QA cache, not Assets."""
import subprocess,json,time,concurrent.futures,hashlib
from PIL import Image
from pathlib import Path
src=Path(__file__).resolve().parent
cache=src.parents[1]/'Build/ItemsQA/sources'
cache.mkdir(parents=True,exist_ok=True)
def get(url,path):
    if not url.startswith(('https://api.polyhaven.com/','https://dl.polyhaven.org/','https://dl.polyhaven.com/')): raise ValueError(url)
    if not path.exists():
        temp=path.with_suffix('.partial')
        subprocess.run(['curl.exe','--retry','3','--max-time','90','-fsSL','-A','Sector17Items/1.0 game surface import',url,'-o',str(temp)],check=True)
        temp.replace(path)
    return path.read_bytes()
def surface(asset):
    api=json.loads(get('https://api.polyhaven.com/files/'+asset,cache/(asset+'.json')))
    result={'asset':asset,'page':'https://polyhaven.com/a/'+asset,'license':'CC0-1.0','source':{}}
    for key in ['Diffuse','nor_gl','arm']:
        source=api[key]['2k']['jpg']
        path=cache/(asset+'_'+key+'.jpg')
        b=get(source['url'],path)
        with Image.open(path) as im: assert min(im.size)>=2048,(path,im.size)
        if 'md5' in source:assert hashlib.md5(b).hexdigest()==source['md5']
        result['source'][key]={'file':path.name,'url':source['url'],'sha256':hashlib.sha256(b).hexdigest()}
    print('CC0',asset,flush=True)
    return result
if __name__=='__main__':
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        results=list(pool.map(surface,'metal_plate_02 rusty_metal_02 rough_wood bark_brown_02 rough_linen brown_leather rock_face_03 fine_grained_wood cotton_jersey dark_rock rusty_painted_metal'.split()))
    (src/'sources.json').write_text(json.dumps(results,indent=2)+'\n')
