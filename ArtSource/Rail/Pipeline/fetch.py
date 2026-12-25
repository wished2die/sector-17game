import urllib.request,concurrent.futures,hashlib,struct,json,pathlib
root=pathlib.Path(__file__).parent;raw=root/'Raw';raw.mkdir(exist_ok=True)
sources=['diesel-locomotive','metro-train-car','rail-tank-wagon','flatbed-railcar']
def fetch(arg):
 name,lod=arg;url=f'https://tevy.dev/models/{name}/v1/lod{lod}.glb';p=raw/f'{name}-lod{lod}.glb'
 if not p.exists():
  with urllib.request.urlopen(urllib.request.Request(url,headers={'User-Agent':'Sector17 rail asset pipeline'}),timeout=45) as r:b=r.read()
  if len(b)<50000 or b[:4]!=b'glTF':raise ValueError((url,len(b)))
  p.write_bytes(b)
 else:b=p.read_bytes()
 data=json.loads(b[20:20+struct.unpack_from('<I',b,12)[0]])
 print(name,lod,len(b),len(data.get('images',[])),flush=True)
 return {'name':name,'lod':lod,'url':url,'bytes':len(b),'sha256':hashlib.sha256(b).hexdigest(),'license':'CC0 1.0','page':'https://tevy.dev/models/'+name}
with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
 files=list(pool.map(fetch,[(a,b) for a in sources for b in range(3)]))
(root/'SOURCES.json').write_text(json.dumps(files,indent=2))
