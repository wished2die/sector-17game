import bpy,bmesh,json
from pathlib import Path
from mathutils import Vector
r=Path(__file__).parent
for p in [Path('Assets/Models/Player/Survivor.fbx'),Path('Assets/Models/Player/RustSurvivor.fbx'),Path('ArtSource/Player/Raw/Grab3D-Hiker.glb')]:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 if p.suffix=='.glb':bpy.ops.import_scene.gltf(filepath=str(p.resolve()))
 else:bpy.ops.import_scene.fbx(filepath=str(p.resolve()),use_anim=False)
 for o in bpy.context.scene.objects:
  if o.type!='MESH' or 'Head' in o.name:continue
  bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.transform(bm,matrix=o.matrix_world,verts=bm.verts[:]);bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.0002);bm.normal_update()
  edges=[e for e in bm.edges if e.is_boundary and all(abs(v.co.x)>.435 and v.co.z<.96 for v in e.verts)];non=[e for e in bm.edges if not e.is_manifold and all(abs(v.co.x)>.435 and v.co.z<.96 for v in e.verts)];group=[]
  while edges:
   q=[edges.pop()];out=[];seen=set()
   while q:
    e=q.pop();out.append(e)
    for v in e.verts:
     if v in seen:continue
     seen.add(v)
     for g in v.link_edges:
      if g in edges:edges.remove(g);q.append(g)
   if seen:
    lo=[min(v.co[k] for v in seen) for k in range(3)];hi=[max(v.co[k] for v in seen) for k in range(3)];group.append((len(out),[round(x,4) for x in lo],[round(x,4) for x in hi]))
  print(p.name,o.name,'boundary groups',len(group),'nonmanifold edges',len(non),sorted(group,reverse=True)[:5],flush=True);bm.free()
