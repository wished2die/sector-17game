"""Blender roundtrip QA of every exported mesh (no live Unity Editor access)."""
import json,bpy,math
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parent
geom=json.loads((root/'MESH_REPORT.json').read_text());result=[]
for aid,group in geom.items():
 for f in group:
  bpy.ops.wm.read_factory_settings(use_empty=True)
  bpy.ops.import_scene.fbx(filepath=str(root/f['path']),use_custom_normals=True)
  obs=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert len(obs)==1
  o=obs[0];o.data.calc_loop_triangles();tris=len(o.data.loop_triangles)
  assert tris==f['triangleCount'] and o.data.uv_layers.active and len(o.data.uv_layers.active.data)>0
  corners=[o.matrix_world @ Vector(v) for v in o.bound_box]
  lo=[min(c[i] for c in corners) for i in range(3)];hi=[max(c[i] for c in corners) for i in range(3)]
  dims=[hi[0]-lo[0],hi[2]-lo[2],hi[1]-lo[1]]
  # Decimation may move the scanned bounds slightly, not the units or pivot.
  assert all(abs(a-b)<max(0.04,0.02*b) for a,b in zip(dims,f['dimensionsUnity'])),(aid,dims,f['dimensionsUnity'])
  assert abs(lo[2])<0.05 and all(math.isfinite(x) for v in o.data.vertices for x in v.co)
  assert all(v.normal.length>.70 for v in o.data.vertices),aid
  assert [s.material.name for s in o.material_slots]==f['materials'],(aid,[s.material.name for s in o.material_slots],f['materials'])
  result.append(dict(asset=f['path'],triangles=tris,uvChannels=len(o.data.uv_layers),materials=f['materials'],dimensions=dims,ground=lo[2]))
(root/'FBX_ROUNDTRIP.json').write_text(json.dumps(result,indent=2))
print('ROUNDTRIP_OK',len(result),'meshes',sum(x['triangles'] for x in result),'triangles')
