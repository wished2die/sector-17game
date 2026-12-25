import pathlib,shutil,json,hashlib
r=pathlib.Path(__file__).parent;d=r/'Delivery';a=d/'ArtSource/Rail';a.mkdir(parents=True,exist_ok=True)
def write(p,x):p.write_text(json.dumps(x,indent=2),encoding='utf-8')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
raw=a/'Raw';raw.mkdir(exist_ok=True)
sources=[x for x in json.loads((r/'SOURCES.json').read_text()) if x['url'].startswith('https://tevy.dev/')]
for x in sources:
 p=r/'Raw'/f"{x['name']}-lod{x['lod']}.glb";assert sha(p)==x['sha256']
 shutil.copyfile(p,raw/p.name)
write(a/'SOURCES.json',sources)
# Stage-only obsolete first pass texture layout moved aside, never delete live files.
for p in (d/'Assets/Textures/Rail').glob('*/*.png'):
 dest=r/'LegacyFirstPass'/p.parent.name/p.name;dest.parent.mkdir(parents=True,exist_ok=True)
 if not dest.exists():shutil.move(p,dest)
 else:raise RuntimeError('Unexpected duplicate obsolete stage '+str(p))
report=json.loads((r/'REPORT.json').read_text())
factors={}
for name,obj in report.items():
 src=obj['source'];factors[name]={}
 for row in obj['lods']:
  lod=row['lod'];actual=0 if name=='Workcart' else lod;p=r/'Decoded'/src/f'LOD{actual}'/'model.gltf'
  data=json.loads(p.read_text());factors[name][str(lod)]={m['name']:m for m in data['materials']}
  row['sourceSha256']=next(x['sha256'] for x in sources if x['name']==src and x['lod']==actual)
  row['textureLOD']=actual
  if name=='Workcart':row['bogieSourceSha256']=next(x['sha256'] for x in sources if x['name']=='flatbed-railcar' and x['lod']==0)
  mesh=d/row['fbx'];assert sha(mesh)==row['sha256']
  # Actual source geometry and texture paths; each author LOD uses its own atlas.
  row['textureDirectory']=f'Assets/Textures/Rail/{name}/LOD{actual}'
  if name=='Workcart':row['bogieTextureDirectory']='Assets/Textures/Rail/Workcart_Bogie/LOD0'
  fs=list((d/row['textureDirectory']).glob('*.png'));assert len(fs)>=2
  row['textureFiles']=[{'path':x.relative_to(d).as_posix(),'sha256':sha(x),'bytes':x.stat().st_size} for x in fs]
write(a/'MATERIAL_FACTORS.json',factors);write(a/'REPORT.json',report)
shutil.copyfile(r/'INTERIOR_QA.json',a/'INTERIOR_QA.json')
pipe=a/'Pipeline';pipe.mkdir(exist_ok=True)
for nm in ['fetch.py','decode.cjs','build_trains.py','workcart_lods.py','check_interiors.py','check_seat.py','cab_probe.py','finalize.py']:
 shutil.copyfile(r/nm,pipe/nm)
pdir=a/'Previews';pdir.mkdir(exist_ok=True)
for p in sorted((r/'Previews').glob('*.png')):
 shutil.copyfile(p,pdir/p.name)
entries=[{'path':p.relative_to(d).as_posix(),'sha256':sha(p),'bytes':p.stat().st_size,'expectedLive':'ABSENT'} for p in sorted(d.rglob('*')) if p.is_file()]
# Absolute containment asserted before evaluating the actual workspace against the guard.
project=r.parents[1].resolve()
for e in entries:
 p=(project/e['path']).resolve();assert p.is_relative_to(project) and not p.exists(),str(p)
write(r/'DELIVERY_MANIFEST.json',entries)
write(r/'REPORT.json',report)
print('VERIFIED',len(entries),'files',sum(e['bytes'] for e in entries),'bytes',sum(len(o['lods']) for o in report.values()),'roundtrip FBXs')
