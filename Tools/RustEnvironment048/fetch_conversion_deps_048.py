"""Fetch only the 3 pinned public, non-runtime conversion dependencies into a local staging cache.
NPM tarball SHA-512 and Windows Pillow wheel SHA-256 are verified before files are read.
Use Python 3.12 x64 on Windows for this asset authoring recipe; no packages are installed globally.
"""
from pathlib import Path
import urllib.request,json,hashlib,base64,tarfile,io,zipfile
out=Path(__file__).resolve().parent/'ToolsCache';out.mkdir(parents=True,exist_ok=True)
for p,v,n in [('three','0.180.0',['basis_transcoder.js','basis_transcoder.wasm']),('meshoptimizer','0.22.0',['meshopt_decoder.js'])]:
 j=json.load(urllib.request.urlopen('https://registry.npmjs.org/'+p+'/'+v,timeout=30))['dist']
 if all((out/x).is_file() for x in n):continue
 b=urllib.request.urlopen(j['tarball'],timeout=60).read();assert j['integrity']=='sha512-'+base64.b64encode(hashlib.sha512(b).digest()).decode()
 with tarfile.open(fileobj=io.BytesIO(b),mode='r:gz') as f:
  for name in n:
   a=next(m for m in f if m.name.endswith('/'+name));out.joinpath(name).write_bytes(f.extractfile(a).read())
j=json.load(urllib.request.urlopen('https://pypi.org/pypi/Pillow/12.2.0/json',timeout=30))
wheel=next(x for x in j['urls'] if x['filename'].endswith('cp312-cp312-win_amd64.whl'))
data=urllib.request.urlopen(wheel['url'],timeout=60).read();assert hashlib.sha256(data).hexdigest()==wheel['digests']['sha256']
with zipfile.ZipFile(io.BytesIO(data)) as z:
 for name in z.namelist():
  if name.startswith('PIL/') and '..' not in Path(name).parts and not name.endswith('/'):
   dest=out/'pillow'/name;dest.parent.mkdir(parents=True,exist_ok=True);dest.write_bytes(z.read(name))
print('Toolchain sources verified.')
