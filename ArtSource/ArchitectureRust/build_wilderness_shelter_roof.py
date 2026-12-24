"""Extract the actual .54 authored Blender roof strips, sized to existing .35m shelter slats.
No live Assets writes. Source checks require matching project provenance."""
import ast, hashlib, json, math, struct
from pathlib import Path
from itertools import product, combinations
import bpy, bmesh
from mathutils import Vector
ROOT=Path.cwd()
OUT=ROOT/"Logs/OvernightFinal/ArchitectureNext2"
SRC=ROOT/"ArtSource/ArchitectureRust"
GEN=SRC/"build_architecture_kit.py"
def sha(p): return hashlib.sha256(Path(p).read_bytes()).hexdigest()
assert sha(GEN)=="085fd22e0b6dac139cc02c73fb0b345239a27384dd2d9466a60b446b2d0e3308"
manifest=json.loads((ROOT/"Assets/Models/ArchitectureRust/manifest.json").read_text(encoding="utf-8-sig"))
for s in manifest["shells"]:
    for k,path in (("fbx",ROOT/"Assets/Models/ArchitectureRust"),("blend",SRC/"ExportRelease")):
        p=path/s[k]["file"]; assert p.stat().st_size==s[k]["bytes"] and sha(p)==s[k]["sha256"],p
tree=ast.parse(GEN.read_text(encoding="utf-8-sig"))
selected=[n for n in tree.body if (isinstance(n,ast.ClassDef) and n.name=="Batch") or
    (isinstance(n,ast.FunctionDef) and n.name=="mat")]
assert len(selected)==2
scope={"bpy":bpy,"math":math,"Vector":Vector,"product":product,"combinations":combinations,"TEX":SRC/"Textures",
       "MATERIALS":{"CorrugatedRust":2.,"RustSteel":2.},"COLORS":{"CorrugatedRust":(.33,.22,.13),"RustSteel":(.21,.17,.13)},"MATERIAL_GUIDE":{}}
exec(compile(ast.Module(body=selected,type_ignores=[]),str(GEN),"exec"),scope)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene; sc.unit_settings.system="METRIC"; sc.unit_settings.scale_length=1
col=bpy.data.collections.new("COL_Geo | source-derived collapsed shelter roof");sc.collection.children.link(col)
batch=scope["Batch"]()
# Genuine source profile, period .18 m, actual surface and bolt caps authored by Batch.roof_sheet().
# Width is exact .35 m; length is normalized only along the ridge so ridge pitch never changes.
batch.roof_sheet(-.175,.175,-.75,.75,lambda x,y:0.)
obj=batch.mesh("SM_WildernessShelterCorrugatedSlat",None,col)
m=obj.data
mins=[min(v.co[k] for v in m.vertices) for k in range(3)]
maxs=[max(v.co[k] for v in m.vertices) for k in range(3)]
dims=(.35,1.5,.078)
for v in m.vertices:
    for k in range(3): v.co[k]=((v.co[k]-mins[k])/(maxs[k]-mins[k])-.5)*dims[k]
m.update(calc_edges=True); m.calc_loop_triangles()
bm=bmesh.new();bm.from_mesh(m)
assert all(e.is_manifold for e in bm.edges)
assert all(f.calc_area()>1e-10 for f in bm.faces)
assert bm.calc_volume(signed=True)>0
bm.free()
# Existing rust-steel bolt geometric islands use the same licensed corrugated finish in player's
# single additional submesh; keep true source material slots in editable Blender file.
verts=[]
for face in m.loop_triangles:
    for idx in (face.vertices[0],face.vertices[2],face.vertices[1]):
        p=m.vertices[idx].co
        verts.append((p.x/dims[0],p.z/dims[2],p.y/dims[1]))
assert all(abs(q)<=.500001 for p in verts for q in p)
assert all(abs(min(p[k] for p in verts)+.5)<1e-6 and abs(max(p[k] for p in verts)-.5)<1e-6 for k in range(3))
assert 80<=len(verts)//3<=250
for i in range(0,len(verts),3):
    a,b,c=map(Vector,verts[i:i+3]);assert (b-a).cross(c-a).length>1e-8
bank=OUT/"WildernessShelterRoof.bytes"
data=bytearray(b"S17WRF01")+struct.pack("<i",len(verts))
for p in verts:data+=struct.pack("<3f",*p)
bank.write_bytes(data)
obj["provenance"]="Existing .54 architecture kit Batch.roof_sheet; actual source closed roof & bolt geometry."
obj["envelope"]="0.35m wide, 0.078m thickness, 1.5m long reference. Exact seeded length is fitted by player."
obj["collision"]="Render only. All original shelter collision untouched."
bpy.ops.file.pack_all()
blend=OUT/"WildernessShelterRoof.blend"
bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True)
record={"format":"S17WRF01","source_recipe":GEN.name,"source_recipe_sha256":sha(GEN),
"donor_fbx_sha256":{s["name"]:s["fbx"]["sha256"] for s in manifest["shells"]},"unit_bounds":[[-.5,-.5,-.5],[.5,.5,.5]],
"physical_reference_m":[.35,.078,1.5],"nominal_rib_pitch_m":.18,"source_manifold":True,
"triangles_per_slat":len(verts)//3,"slats_per_shelter":9,"max_roof_triangles":9*len(verts)//3,
"bank_sha256":sha(bank),"bank_bytes":bank.stat().st_size,"blend_sha256":sha(blend),
"source_slots":[mat.name for mat in m.materials],"runtime_finish":"existing CorrugatedRust HDRP/Lit photographic CC0; one shared material slot"}
(OUT/"wilderness-shelter-roof.json").write_text(json.dumps(record,indent=2),encoding="utf-8")
print("ROOF_BANK_OK",record["triangles_per_slat"],record["bank_bytes"],record["bank_sha256"])