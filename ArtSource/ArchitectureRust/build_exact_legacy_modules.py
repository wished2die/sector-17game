"""Adapt actual .54 authored Blender sheet/roof modules to exact BuildSite collider envelopes.
Runtime bank uses normalized Unity vertices (not an imported root transform).
The editable Blender copy uses metres. No live project assets are touched by this tool.
"""
import ast, math, hashlib, struct, json, os, sys
from pathlib import Path
from itertools import product, combinations
import bpy, bmesh
from mathutils import Vector
ROOT=Path.cwd()
OUT=ROOT/"Logs/OvernightFinal/ArchitectureNext"
SOURCE=ROOT/"ArtSource/ArchitectureRust"
GEN=SOURCE/"build_architecture_kit.py"
SOURCE_SHA="085fd22e0b6dac139cc02c73fb0b345239a27384dd2d9466a60b446b2d0e3308"
def sha(p): return hashlib.sha256(Path(p).read_bytes()).hexdigest()
assert sha(GEN)==SOURCE_SHA,"Unexpected authored generator revision"
old=json.loads((ROOT/"Assets/Models/ArchitectureRust/manifest.json").read_text(encoding="utf-8-sig"))
for s in old["shells"]:
    fbx=ROOT/"Assets/Models/ArchitectureRust"/s["fbx"]["file"]
    assert fbx.stat().st_size==s["fbx"]["bytes"] and sha(fbx)==s["fbx"]["sha256"]
    blend=SOURCE/"ExportRelease"/s["blend"]["file"]
    assert blend.stat().st_size==s["blend"]["bytes"] and sha(blend)==s["blend"]["sha256"]
tree=ast.parse(GEN.read_text(encoding="utf-8-sig"))
# Execute only the known, tracked Batch class and PBR material helper. Never execute the
# original generator's global scene/exports; this loads the exact authored profile methods.
select=[n for n in tree.body if (isinstance(n,ast.ClassDef) and n.name=="Batch") or
        (isinstance(n,ast.FunctionDef) and n.name=="mat")]
assert len(select)==2
scope={"bpy":bpy,"math":math,"Vector":Vector,"product":product,"combinations":combinations,
       "TEX":SOURCE/"Textures","MATERIALS":{"CorrugatedRust":2.0},
       "COLORS":{"CorrugatedRust":(.33,.22,.13)},"MATERIAL_GUIDE":{}}
exec(compile(ast.Module(body=select,type_ignores=[]),str(GEN),"exec"),scope)
Batch=scope["Batch"]
def canonical_dims(axis,d):
    x,y,z=d
    return (x,y,z) if axis==0 else ((z,y,x) if axis==1 else (z,x,y))
def mapping(axis,v):
    u,vv,n=v
    return (u,vv,n) if axis==0 else ((n,vv,-u) if axis==1 else (vv,n,u))
def samples(axis,run,span):
    # Reuse actual source hull geometry, not an arbitrary re-created cosine. Extract
    # every generated ring centre from its two solid sheet faces; retain the sample pitch
    # and panel joins from the source geometry.
    b=Batch()
    if axis==2:
        b.roof_sheet(0,run,0,span,lambda x,y:0.0,phase=0)
        amp=.029
        candidate=[b.v[j] for f,m in zip(b.faces,b.mi) if m=="CorrugatedRust" for j in f]
        ordinate=2;offset=.045*.5
    else:
        b.sheet(Vector((0,0,0)),Vector((run,0,0)),0,span)
        amp=.033
        candidate=b.v;ordinate=1;offset=0
    by={}
    for p in candidate:
        x=round(float(p.x),6);by.setdefault(x,[]).append(float(p[ordinate]))
    xs=sorted(by)
    assert len(xs)>=4 and abs(xs[0])<2e-6 and abs(xs[-1]-run)<2e-5
    rr=[]
    for i,x in enumerate(xs):
        mid=(max(by[x])+min(by[x]))*.5+offset
        # The source profile is +/- amplitude. Compress total relief to amplitude and
        # turn it inwards from the original BoxCollider faces, so no geometry protrudes.
        tooth=max(0,min(1,(1-mid/amp)*.5))
        edge=min(1.,x/.09,(run-x)/.09)
        edge=max(0,edge);edge=edge*edge*(3-2*edge)
        recess=amp*tooth*edge
        if i==0 or i==len(xs)-1:recess=0.0
        rr.append(((-.5 if i==0 else .5 if i==len(xs)-1 else x/run-.5),recess))
    return rr,amp,len(candidate)
def normalize(v):
    ln=math.sqrt(sum(x*x for x in v));return tuple(x/ln for x in v)
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def bake(axis,d):
    run,span,thick=canonical_dims(axis,d)
    ss,amp,source_count=samples(axis,run,span)
    uu=[x for x,_ in ss];recess=[r for _,r in ss];nn=[.5-r/thick for r in recess]
    verts=[];indices=[]
    def add(p,n):
        uv=((p[0]+.5)*run/2,(p[1]+.5)*span/2)
        q=mapping(axis,p);no=mapping(axis,normalize(n))
        verts.append((*q,*no,*uv));return len(verts)-1
    def quad_ids(ids,normal):
        a,b,c,d=ids;v=[verts[i][:3] for i in ids]
        face=cross(sub(v[1],v[0]),sub(v[2],v[0]))
        if dot(face,mapping(axis,normal))<0:b,d=d,b
        indices.extend((a,b,c,a,c,d))
    def ring(nsign):
        result=[]
        for i,u in enumerate(uu):
            lo=max(0,i-1);hi=min(len(uu)-1,i+1)
            slope=(nn[hi]-nn[lo])/(uu[hi]-uu[lo])
            n=(-slope,0,nsign)
            result.append(tuple(add((u,v,nsign*nn[i]),n) for v in (-.5,.5)))
        return result
    for sign in (-1,1):
        r=ring(sign)
        for i in range(len(r)-1):
            quad_ids((r[i][0],r[i+1][0],r[i+1][1],r[i][1]),(0,0,sign))
    for vsign in (-1,1):
        r=[tuple(add((u,vsign*.5,sgn*n),(0,vsign,0)) for sgn in (-1,1)) for u,n in zip(uu,nn)]
        for i in range(len(r)-1):quad_ids((r[i][0],r[i+1][0],r[i+1][1],r[i][1]),(0,vsign,0))
    for usign,k in ((-1,0),(1,len(uu)-1)):
        ids=[add((uu[k],v,sgn*nn[k]),(usign,0,0)) for v,sgn in ((-.5,-1),(.5,-1),(.5,1),(-.5,1))]
        quad_ids(ids,(usign,0,0))
    assert len(verts)<65535 and len(indices)%3==0
    for i in range(0,len(indices),3):
        a,b,c=(verts[j][:3] for j in indices[i:i+3])
        assert dot(cross(sub(b,a),sub(c,a)),cross(sub(b,a),sub(c,a)))>1e-14
    assert all(abs(q)<=.500001 for v in verts for q in v[:3])
    assert all(abs(min(v[k] for v in verts)+.5)<1e-7 and abs(max(v[k] for v in verts)-.5)<1e-7 for k in range(3))
    assert max(recess)>.02 and max(recess)<=amp+1e-7
    return verts,indices,{"source_ring_vertices":source_count,"rings":len(ss),"triangle_count":len(indices)//3,
                           "render_vertices":len(verts),"max_recess_m":max(recess),"nominal_period_m":.18}
keys=set()
# Exact panel dimensions from ZoneWorld.BuildSite; both width classes, both factory
# and non-factory heights/depths, including theoretically unusual home/factory.
for width in (13.,17.):
    for depth,height in ((9.,3.9),(13.,5.)):
        for ax,sz in ((0,(width,height,.38)),(1,(.38,height,depth)),
                      (0,(width*.5-1.12,height,.36)),(2,(width*.53,.27,depth+.64)),
                      (0,(2.26,height-2.37,.36))):
            keys.add((ax,*(round(x*1000) for x in sz)))
keys=sorted(keys)
assert len(keys)==16,keys
# Clean only background scratch scene, not the user's running Blender document.
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene;sc.unit_settings.system="METRIC";sc.unit_settings.scale_length=1
col=bpy.data.collections.new("COL_Geo | source-adapted exact Site modules");sc.collection.children.link(col)
material=scope["mat"]("CorrugatedRust")
records=[];buffer=bytearray(b"S17PNL01")+struct.pack("<ii",1,len(keys))
max_tri_per_site=0
for serial,key in enumerate(keys):
    axis,*mm=key;d=tuple(i*.001 for i in mm);verts,tri,info=bake(axis,d)
    # Runtime geometry is unit envelope. Store position/normal/UV per split vertex.
    buffer+=struct.pack("<6i",axis,*mm,len(verts),len(tri))
    for v in verts:buffer+=struct.pack("<8f",*v)
    buffer+=struct.pack("<"+"I"*len(tri),*tri)
    # Real Blender source mesh in metres: weld render split-vertices on same coordinate,
    # convert Unity XYZ to Blender XZY, reverse winding for handedness.
    sequence=[];points=[];seen={}
    for v in verts:
        p=(v[0]*d[0],v[2]*d[2],v[1]*d[1]);k=tuple(round(q,8) for q in p)
        if k not in seen:seen[k]=len(points);points.append(p)
        sequence.append(seen[k])
    faces=[(sequence[tri[i]],sequence[tri[i+2]],sequence[tri[i+1]]) for i in range(0,len(tri),3)]
    name="SM_SiteModule_%d_%dx%dx%d"%key
    mesh=bpy.data.meshes.new(name+"_Mesh");mesh.from_pydata(points,[],faces);mesh.update(calc_edges=True)
    assert not mesh.validate(verbose=False,clean_customdata=False)
    bm=bmesh.new();bm.from_mesh(mesh)
    assert all(e.is_manifold for e in bm.edges),name
    assert all(f.calc_area()>1e-10 for f in bm.faces),name
    assert bm.calc_volume(signed=True)>0,name
    assert len(mesh.polygons)==info["triangle_count"]
    volume=bm.calc_volume();bm.free()
    mesh.materials.append(material)
    uv=mesh.uv_layers.new(name="SurfaceUV")
    for p in mesh.polygons:
        # Physical planar tiling; runtime uses the existing HDRP metre triplanar material.
        ax=max(range(3),key=lambda j:abs(p.normal[j]))
        for li in p.loop_indices:
            co=mesh.vertices[mesh.loops[li].vertex_index].co
            rr=[co[j]/2 for j in range(3) if j!=ax];uv.data[li].uv=rr
        p.use_smooth=False
    obj=bpy.data.objects.new(name,mesh);col.objects.link(obj)
    obj.location=(30*(serial%4),22*(serial//4),0)
    obj["unity_descriptor_mm"]=list(mm);obj["axis"]=axis
    obj["authored_source"]="ArtSource/ArchitectureRust/build_architecture_kit.py Batch.sheet/roof_sheet"
    obj["physics"]="Render only. Actual original BoxCollider untouched."
    info.update({"key":list(key),"dimensions_m":d,"blender_object":name,"welded_vertices":len(points),
                 "manifold":True,"volume_m3":volume,"bounds_unit":[[-.5,-.5,-.5],[.5,.5,.5]]})
    records.append(info)
bank=OUT/"LegacySitePanels.bytes";bank.write_bytes(buffer)
# Source file contains only these real geometry assets, no collision objects.
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"LegacySiteModules.blend"),compress=True)
for width in (13.,17.):
  for depth,height in ((9.,3.9),(13.,5.)):
    slots=[(0,width,height,.38),(1,.38,height,depth),(1,.38,height,depth),
           (0,width*.5-1.12,height,.36),(0,width*.5-1.12,height,.36),
           (2,width*.53,.27,depth+.64),(2,width*.53,.27,depth+.64),(0,2.26,height-2.37,.36)]
    m={tuple(q["key"]):q["triangle_count"] for q in records}
    max_tri_per_site=max(max_tri_per_site,sum(m[(s[0],*(round(v*1000) for v in s[1:]))] for s in slots))
manifest={"format":"S17PNL01/v1","source_recipe":str(GEN.relative_to(ROOT)),"source_recipe_sha256":sha(GEN),
          "verified_donor_sha256":{s["name"]:s["fbx"]["sha256"] for s in old["shells"]},
          "material":"existing CorrugatedRust CC0 Poly Haven PBR; no new textures",
          "axis":{"0":"wall face +/- Z","1":"wall face +/- X","2":"roof face +/- Y, ridges downslope X"},
          "runtime_mesh_bounds":"unit envelope; original localScale/rotation/collider/GO unchanged",
          "source_panel_profile":"sampled real source Batch.sheet / Batch.roof_sheet; source profile conformed inward; flush endpoints",
          "bank_bytes":bank.stat().st_size,"bank_sha256":sha(bank),"modules":records,
          "module_count":len(records),"total_triangle_count":sum(q["triangle_count"] for q in records),
          "max_triangles_one_site":max_tri_per_site,"source_blend_sha256":sha(OUT/"LegacySiteModules.blend")}
assert max_tri_per_site<16000,manifest
(OUT/"legacy-site-modules.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
print("S17 exact modular geometry:",len(records),"modules, triangles total",manifest["total_triangle_count"],
      "max building triangles",max_tri_per_site,"BANK SHA",manifest["bank_sha256"])