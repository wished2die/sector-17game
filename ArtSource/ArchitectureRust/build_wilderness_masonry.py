"""Extract actual .54 authored masonry wall panels, fit exact seeded ruin envelopes.
Only writes staging files. All original authored Blend/FBX pairs verified."""
import ast, hashlib, json, math, struct
from pathlib import Path
from itertools import product, combinations
import bpy,bmesh
from mathutils import Vector
ROOT=Path.cwd()
OUT=ROOT/"Logs/OvernightFinal/ArchitectureNext3"
SRC=ROOT/"ArtSource/ArchitectureRust"
GEN=SRC/"build_architecture_kit.py"
def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
assert sha(GEN)=="085fd22e0b6dac139cc02c73fb0b345239a27384dd2d9466a60b446b2d0e3308"
manifest=json.loads((ROOT/"Assets/Models/ArchitectureRust/manifest.json").read_text(encoding="utf-8-sig"))
for s in manifest["shells"]:
    for k,path in (("fbx",ROOT/"Assets/Models/ArchitectureRust"),("blend",SRC/"ExportRelease")):
        p=path/s[k]["file"];assert p.stat().st_size==s[k]["bytes"] and sha(p)==s[k]["sha256"],p
tree=ast.parse(GEN.read_text(encoding="utf-8-sig"))
selected=[n for n in tree.body if (isinstance(n,ast.ClassDef) and n.name in ("Batch","Shell")) or (isinstance(n,ast.FunctionDef) and n.name=="mat")]
assert len(selected)==3
scope={"bpy":bpy,"math":math,"Vector":Vector,"product":product,"combinations":combinations,"TEX":SRC/"Textures",
       "MATERIALS":{"CrackedConcrete":2.,"DampConcreteMoss":3.,"OldBrick":2.},
       "COLORS":{"CrackedConcrete":(.43,.42,.39),"DampConcreteMoss":(.29,.32,.27),"OldBrick":(.42,.27,.19)},"MATERIAL_GUIDE":{}}
exec(compile(ast.Module(body=selected,type_ignores=[]),str(GEN),"exec"),scope)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene;sc.unit_settings.system="METRIC";sc.unit_settings.scale_length=1
col=bpy.data.collections.new("COL_Geo | source-adapted rural masonry");sc.collection.children.link(col)
data=bytearray(b"S17MAS01")+struct.pack("<i",2)
records=[]
for idx,(name,dimensions,material) in enumerate((
   ("SM_RuralWall",(.74,.36,1.5),"CrackedConcrete"),
   ("SM_RuralExposedBrick",(.28,.36,.105),"OldBrick"))):
    x,y,z=dimensions
    shell=scope["Shell"](name,x,y,z)
    # Exact original authored shell method: closed 26-face beveled wall panel, not Unity cube.
    # This one contiguous panel never includes threshold/window geometry.
    shell.wall(Vector((-x/2,0,0)),Vector((x/2,0,0)),-z/2,z/2,material,(),kind="concrete",thick=y)
    obj=shell.geo.mesh(name,None,col);m=obj.data
    mins=[min(v.co[k] for v in m.vertices) for k in range(3)]
    maxs=[max(v.co[k] for v in m.vertices) for k in range(3)]
    for v in m.vertices:
        for k in range(3):v.co[k]=((v.co[k]-mins[k])/(maxs[k]-mins[k])-.5)*dimensions[k]
    m.update(calc_edges=True);m.calc_loop_triangles()
    bm=bmesh.new();bm.from_mesh(m)
    assert all(e.is_manifold for e in bm.edges)
    assert all(f.calc_area()>1e-10 for f in bm.faces)
    assert bm.calc_volume(signed=True)>0
    bm.free()
    uv=m.uv_layers.active
    for face in m.polygons:
        axis=max(range(3),key=lambda j:abs(face.normal[j]))
        for li in face.loop_indices:
            p=m.vertices[m.loops[li].vertex_index].co
            uv.data[li].uv=tuple(p[k]/scope["MATERIALS"][material] for k in range(3) if k!=axis)
    if idx==0:m.materials.append(scope["mat"]("DampConcreteMoss")) # alternative farm finish
    verts=[]
    for tri in m.loop_triangles:
        for i in (tri.vertices[0],tri.vertices[2],tri.vertices[1]):
            p=m.vertices[i].co;verts.append((p.x/x,p.z/z,p.y/y))
    assert len(verts)==132 and len(m.polygons)==26
    for i in range(0,len(verts),3):
        a,b,c=map(Vector,verts[i:i+3]);assert (b-a).cross(c-a).length>1e-8
    for k in range(3):
        assert abs(min(p[k] for p in verts)+.5)<1e-6 and abs(max(p[k] for p in verts)-.5)<1e-6
    assert all(abs(q)<=.500001 for p in verts for q in p)
    data+=struct.pack("<i",len(verts))
    for p in verts:data+=struct.pack("<3f",*p)
    obj.location=(idx*1.1,0,0)
    obj["provenance"]="SHA-verified .54 Blender architecture kit Shell.wall / Batch.box actual chamfer geometry"
    obj["usage"]="Within each original irregular seeded masonry box only; render only."
    records.append({"name":name,"triangles":len(verts)//3,"unit_bounds":[[-.5,-.5,-.5],[.5,.5,.5]],
        "reference_dimensions_m_unity":[x,z,y],"source_manifold":True,"faces":len(m.polygons),
        "materials":[mat.name for mat in m.materials],"source_bevel_m":.009})
bank=OUT/"WildernessMasonry.bytes";bank.write_bytes(data)
bpy.ops.file.pack_all()
blend=OUT/"WildernessMasonry.blend";bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True)
record={"format":"S17MAS01","source_recipe":GEN.name,"source_recipe_sha256":sha(GEN),
"donor_fbx_sha256":{s["name"]:s["fbx"]["sha256"] for s in manifest["shells"]},"modules":records,
"bank_sha256":sha(bank),"bank_bytes":bank.stat().st_size,"blend_sha256":sha(blend),
"runtime_finish":"Existing CC0 Poly Haven 2K CrackedConcrete (cottage), DampConcreteMoss (farm), OldBrick (exposed courses)",
"scope":"Only existing wall segments + their exposed crowns/courses, no foundation, floor, ramp, rafters, chimney or rubble."}
(OUT/"wilderness-masonry.json").write_text(json.dumps(record,indent=2),encoding="utf-8")
print("MASONRY_BANK_OK",record["bank_bytes"],record["bank_sha256"],"modules",len(records))