import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
r=Path(__file__).parent;d=r/'Delivery';report=json.loads((r/'REPORT.json').read_text())
def count(o):o.data.calc_loop_triangles();return len(o.data.loop_triangles)
def bounds(obs):
 pts=[o.matrix_world@v.co for o in obs for v in o.data.vertices];return [[float(fn(p[k] for p in pts)) for k in range(3)] for fn in (min,max)]
for lod,ratio in ((1,.40),(2,.13)):
 bpy.ops.wm.open_mainfile(filepath=str(d/'ArtSource/Rail/Workcart.blend'))
 obs=[o for o in bpy.context.scene.objects if o.type=='MESH'];orig=sum(count(o) for o in obs)
 for o in obs:
  n=count(o)
  if n<200:continue
  bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
  mod=o.modifiers.new('Rail distance LOD','DECIMATE');mod.ratio=ratio;mod.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=mod.name)
 t=sum(count(o) for o in obs);assert t<orig*.8
 bb=bounds(obs);names={m.name:m.name for o in obs for m in o.data.materials if m}
 bpy.ops.object.select_all(action='DESELECT')
 for o in bpy.context.scene.objects:o.select_set(True)
 p=d/'Assets/Models/Rail/Workcart'/f'Workcart_LOD{lod}.fbx'
 bpy.ops.export_scene.fbx(filepath=str(p),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_triangles=True,use_tspace=True,bake_anim=False,path_mode='STRIP',add_leaf_bones=False)
 parts=[{'name':o.name,'parent':o.parent.name if o.parent else None,'positionUnity':[round(o.matrix_world.translation.x,4),round(o.matrix_world.translation.z,4),round(-o.matrix_world.translation.y,4)],'triangles':count(o)} for o in obs]
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(p),use_anim=False)
 obs=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert sum(count(o) for o in obs)==t
 bb2=bounds(obs);assert max(abs(a-b) for A,B in zip(bb,bb2) for a,b in zip(A,B))<.002
 report['Workcart']['lods'].append(dict(lod=lod,fbx=p.relative_to(d).as_posix(),triangles=t,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),boundsBlender=bb2,extentUnity=[round(bb2[1][k]-bb2[0][k],4) for k in (0,2,1)],materials=names,parts=parts,maps=report['Workcart']['lods'][0]['maps'],derivedLOD=True,textureLOD=0))
 print('WORKCART_LOD',lod,t,flush=True)
(r/'REPORT.json').write_text(json.dumps(report,indent=2))
