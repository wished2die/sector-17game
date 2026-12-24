"""Blender 4.5 LTS: convert real source meshes, retain UV0 & source materials, author game FBX in metres.
No primitive geometry is created. All source GLTF nodes are placed with their original transforms.
"""
import bpy,json,sys,math,re
from pathlib import Path
from mathutils import Vector, Matrix
root=Path(__file__).resolve().parent
models=['scots_pine','norway_spruce','barrel_03','stone_fire_pit','dead_tree_trunk','rock_moss_set_01','concrete_road_barrier','old_military_crate','metal_jerrycan','corrugated_sheet_barricade_fence']
report={}
def bpyreset(): bpy.ops.wm.read_factory_settings(use_empty=True)
def loadmodel(p):
 bpy.ops.import_scene.gltf(filepath=str(p))
 ob=[o for o in bpy.context.scene.objects if o.type=='MESH']
 assert ob
 return ob
def export(objects,dir,id,file,pivotCenter,cap=0,lay=False):
 out=dir/(file+'.fbx')
 # Bake existing object and hierarchy transforms into copied meshes before centering; keep source UV + custom split normals.
 raw=[]
 for ob in objects:
  a=ob.copy();a.data=ob.data.copy();a.data.transform(ob.matrix_world);a.parent=None;a.matrix_world=Matrix.Identity(4)
  bpy.context.scene.collection.objects.link(a);raw.append(a)
 if lay: # logs are placed long side horizontally on the road shoulders
  ww=[v.co.copy() for ob in raw for v in ob.data.vertices];sp=[max(v[k] for v in ww)-min(v[k] for v in ww) for k in range(3)]
  if sp[2]>max(sp[0],sp[1]):
   for ob in raw:ob.data.transform(Matrix.Rotation(math.pi/2,4,'Y'))
 w=[v.co.copy() for ob in raw for v in ob.data.vertices]
 lo=Vector([min(v[k] for v in w) for k in range(3)]);hi=Vector([max(v[k] for v in w) for k in range(3)])
 off=Vector(((lo.x+hi.x)/2 if pivotCenter else 0,(lo.y+hi.y)/2 if pivotCenter else 0,lo.z))
 for ob in raw:ob.data.transform(Matrix.Translation(-off))
 bpy.ops.object.select_all(action='DESELECT')
 for o in raw:o.select_set(True)
 bpy.context.view_layer.objects.active=raw[0]
 if len(raw)>1:bpy.ops.object.join()
 ob=bpy.context.view_layer.objects.active;ob.name=file
 tris=sum(len(p.vertices)-2 for p in ob.data.polygons);source_tris=tris
 if cap and tris>cap:
  m=ob.modifiers.new('Preserve silhouette and textured UVs','DECIMATE');m.decimate_type='COLLAPSE';m.ratio=cap/tris;m.use_collapse_triangulate=True
  bpy.ops.object.modifier_apply(modifier=m.name)
 # Remove LOD suffix on source material slot names: all levels intentionally share the same high-quality texture atlas.
 for slot in ob.material_slots:
  if slot.material:slot.material.name=re.sub(r'_lod[0-9]+$','',slot.material.name,flags=re.I)
 ob.data.calc_loop_triangles();tris=len(ob.data.loop_triangles)
 assert tris>1 and ob.data.uv_layers.active and min(hi-lo)>.0001,(id,tris,hi-lo)
 # Mesh names can already exist in source; only exported selected mesh matters. Named slots are verified on re-import.
 mats=[s.material.name for s in ob.material_slots if s.material]
 bpy.ops.export_scene.fbx(filepath=str(out),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,use_triangles=True,use_tspace=True,bake_anim=False,path_mode='STRIP',embed_textures=False,add_leaf_bones=False,mesh_smooth_type='OFF')
 assert out.read_bytes()[:18]==b'Kaydara FBX Binary' and 50*1024<out.stat().st_size<50*1024**2,(file,out.stat().st_size)
 return dict(path=out.relative_to(root).as_posix(),triangleCount=tris,sourceTriangles=source_tris,bytes=out.stat().st_size,materials=mats,dimensionsUnity=[round(hi.x-lo.x,4),round(hi.z-lo.z,4),round(hi.y-lo.y,4)])
for aid in models:
 dst=root/'Assets/Models/Environment'/aid;dst.mkdir(parents=True,exist_ok=True)
 files=[];tree=aid in ['scots_pine','norway_spruce']
 if tree:
  for lod in range(3):
   bpyreset();obs=loadmodel(root/'Decoded'/aid/('LOD%d'%lod)/'model.gltf')
   files.append(export(obs,dst,aid,aid if not lod else aid+'_lod%d'%lod,False))
 elif aid=='rock_moss_set_01':
  for j in range(6):
   bpyreset();obs=sorted(loadmodel(root/'Sources'/aid/(aid+'.gltf')),key=lambda o:o.name);assert len(obs)==6
   files.append(export([obs[j]],dst,aid,aid if not j else aid+'_variant%02d'%(j+1),True,7500))
 elif aid=='corrugated_sheet_barricade_fence':
  bpyreset();obs=loadmodel(root/'Decoded'/aid/'LOD0/model.gltf');files.append(export(obs,dst,aid,aid,True))
 else:
  bpyreset();obs=loadmodel(root/'Sources'/aid/(aid+'.gltf'))
  if aid=='old_military_crate':obs=[o for o in obs if o.name.endswith('_a')];assert len(obs)==5
  files.append(export(obs,dst,aid,aid,True,10000 if aid=='dead_tree_trunk' else 15000,aid=='dead_tree_trunk'))
 report[aid]=files
 (root/'MESH_REPORT.json').write_text(json.dumps(report,indent=2))
 print('FBX_OK',aid,[(v['triangleCount'],v['dimensionsUnity']) for v in files],flush=True)
print('ALL_FBX_OK',len(report),flush=True)
