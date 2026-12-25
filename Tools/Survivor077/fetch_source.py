"""Fetch the original, publisher-hosted CC0 Hiker (or verify/copy its existing cache).
The current game FBX is rebuilt from its previously imported, corrected Sector17 rest rig.
Keep the reference .glb outside Unity Assets to avoid importing the same 300k source twice."""
from pathlib import Path
import hashlib,shutil,tempfile,urllib.request
ROOT=Path(__file__).resolve().parents[2]
URL='https://grab3d.com/dl/hiker-rigged/hiker-rigged.glb'
EXPECTED='1235034c1d7224aeba9a51fe528bf80a19cd37ba67a8897a4a07d8781b96fbb1'
def valid(file):
 if not file.is_file() or file.stat().st_size!=14515332:return False
 d=file.read_bytes();return d[:4]==b'glTF' and hashlib.sha256(d).hexdigest()==EXPECTED
def main():
 target=ROOT/'ArtSource/Player/Raw/Grab3D-Hiker.glb'
 target.parent.mkdir(parents=True,exist_ok=True)
 if valid(target):print('Verified',target);return
 cache=ROOT/'Logs/RustPlayer/Staging/Sources/grab3d-hiker.glb'
 with tempfile.TemporaryDirectory(dir=target.parent) as tmp:
  p=Path(tmp)/'download.glb'
  if valid(cache):shutil.copyfile(cache,p)
  else:
   req=urllib.request.Request(URL,headers={'User-Agent':'Sector17 asset pipeline/0.077'})
   with urllib.request.urlopen(req,timeout=60) as response,p.open('wb') as out:shutil.copyfileobj(response,out)
  if not valid(p):raise ValueError('Asset changed or is not the licensed reference binary. Manually verify before replacing pin.')
  p.replace(target)
 print('Verified',target)
if __name__=='__main__':main()
