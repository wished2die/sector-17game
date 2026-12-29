"""Reproducible Sector17 V7 celestial export: actual solid triangle meshes plus vertex.
No billboard, no Blender-runtime dependency. Normalized review scale retained.
Run using Blender 4.5: blender -b --python Tools/ExportShatteredMoon.py -- source.blend project-root
"""
import bpy,sys,struct,json,math,random,hashlib,shutil,zlib
from pathlib import Path
import numpy as np
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:]
source=Path(args[0]);project=Path(args[1]);out=project/'Assets/Resources/Sector17/ShatteredMoon'
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(source))
scene=bpy.context.scene
rock_names=['SM_ShatteredMoon_LeftMain','SM_ShatteredMoon_RightUpper','SM_ShatteredMoon_RightLower']
rocks=[bpy.data.objects[n] for n in rock_names]+list(bpy.data.collections['02_OrbitalShards'].objects)+list(bpy.data.collections['19_V7_InteriorFractureRubble'].objects)
def swap(v):return (float(v[0]),float(v[2]),float(v[1])) # Blender Z-up to Unity Y-up, front -Z.
rv=[];ri=[[],[]];rock_counts=[];lut={}
# Real material slots: 0 NASA lunar regolith, 1 fractured basalt/rubble.
for i,src in enumerate(rocks):
    work=src.copy();work.data=src.data.copy();scene.collection.objects.link(work)
    for m in list(work.modifiers):work.modifiers.remove(m)
    if i<3:
        mod=work.modifiers.new('SkyLOD preserving real fracture silhouette','DECIMATE');mod.decimate_type='COLLAPSE';mod.ratio=.50;mod.use_collapse_triangulate=True
    elif len(work.data.polygons)>180:
        mod=work.modifiers.new('Sky rubble detail','DECIMATE');mod.ratio=.65;mod.use_collapse_triangulate=True
    bpy.context.view_layer.update();D=bpy.context.evaluated_depsgraph_get();ev=work.evaluated_get(D);me=ev.to_mesh();me.calc_loop_triangles()
    uv=me.uv_layers.get('LunarAtlas');normals=me.corner_normals
    world=work.matrix_world;normal_matrix=world.to_3x3().inverted().transposed()
    for tri in me.loop_triangles:
        mat=0 if i<3 and tri.material_index==0 else 1
        for li in [tri.loops[0],tri.loops[2],tri.loops[1]]:
            loc=world@me.vertices[me.loops[li].vertex_index].co
            norm=(normal_matrix@normals[li].vector).normalized()
            tex=uv.data[li].uv if uv else (0,0)
            p=swap(loc);n=swap(norm);data=(*p,*n,float(tex[0]),float(tex[1]))
            key=tuple(round(x,6) for x in data)
            index=lut.get(key)
            if index is None:index=len(rv);rv.append(data);lut[key]=index
            ri[mat].append(index)
    rock_counts.append({'name':src.name,'triangles':len(me.loop_triangles),'source_faces':len(src.data.polygons)})
    ev.to_mesh_clear();bpy.data.objects.remove(work,do_unlink=True)
print('ROCK LOD',len(rv),len(ri[0])//3,len(ri[1])//3,flush=True)
# Energy as real, tiny tube geometry, grouped in ONE draw; gpu interpolation among
# four quarter-cycle states. Preserve V7 exact primary keyframe centerline shapes.
cols=['10_V5_ForkedLightningHotChannels','11_V5_DirectionalFlowStreaks','12_V5_ShortLivedElectricForks','13_V5_SubtleCrackChannels','14_V5_LocalIonHazeOnly','16_V6_SurfaceGeologicalBranches','17_V6_ClosedOuterMagneticStreams','18_V6_ClosedOuterArcLeaders']
energy=[(c,o) for c in cols for o in bpy.data.collections[c].objects if o.type=='MESH']
def sides(c,o):
    if c=='10_V5_ForkedLightningHotChannels':return 6
    if c=='14_V5_LocalIonHazeOnly':return 9
    return 5
def cat(c,o):
    if c in ['13_V5_SubtleCrackChannels','16_V6_SurfaceGeologicalBranches']:return 0 if ('MutedCrack' in o.name or '_Core' in o.name and 'weakFork' not in o.name) else 1
    if c=='10_V5_ForkedLightningHotChannels':return 2
    if c=='11_V5_DirectionalFlowStreaks':return 3
    if c=='12_V5_ShortLivedElectricForks':return 4
    if c=='18_V6_ClosedOuterArcLeaders':return 5
    if c=='17_V6_ClosedOuterMagneticStreams':return 6 if 'FineLavender' in o.data.materials[0].name or 'OuterFlow' in o.data.materials[0].name else 8
    return 7
# Read evaluated position arrays at true 1/4 milestones of the approved 10-second animation.
samples={}
for frame in [1,61,121,181,241]:
    scene.frame_set(frame);D=bpy.context.evaluated_depsgraph_get()
    for c,o in energy:
        ev=o.evaluated_get(D);me=ev.to_mesh()
        a=np.empty(len(me.vertices)*3,dtype=np.float32);me.vertices.foreach_get('co',a);ev.to_mesh_clear()
        side=sides(c,o);assert len(a)%(side*3)==0,(c,o.name,len(a),side)
        a=a.reshape(-1,side,3)
        samples.setdefault(o.name,[]).append(a)
print('ENERGY STATE SAMPLING',len(energy),flush=True)
def simplify(center,tol):
    # RDP across all four sampled 3D states; protect pulse length and both anchors.
    keep={0,center.shape[1]-1};stack=[(0,center.shape[1]-1)]
    while stack:
        a,b=stack.pop()
        if b<=a+1:continue
        middle=center[:,a+1:b,:];p=center[:,a:a+1,:];v=center[:,b:b+1,:]-p
        t=np.clip(((middle-p)*v).sum(axis=2)/(np.square(v).sum(axis=2)+1e-9),0,1)
        err=np.sqrt(np.square(middle-p-v*t[:,:,None]).sum(axis=2)).max(axis=0)
        # Keep max segment length even for straight paths so longitudinal pulse interpolation remains faithful.
        maxlen=float(np.linalg.norm(center[:,b,:]-center[:,a,:],axis=1).max())
        if err.max()>tol or maxlen>.18:
            k=a+1+int(err.argmax()) if err.max()>tol else (a+b)//2
            keep.add(k);stack.extend([(a,k),(k,b)])
    return sorted(keep)
def get_attr(o,name,default):
    a=o.data.attributes.get(name)
    return float(a.data[0].value) if a and len(a.data) else default
def mesh_state(center,radii,nsides):
    result=[]
    for i,p in enumerate(center):
        direction=center[min(i+1,len(center)-1)]-center[max(i-1,0)]
        dv=Vector(direction)
        if dv.length<1e-8:dv=Vector((1,0,0))
        dv.normalize();U=dv.cross(Vector((0,1,0)))
        if U.length<.05:U=dv.cross(Vector((1,0,0)))
        U.normalize();V=dv.cross(U).normalized()
        for j in range(nsides):
            ang=2*math.pi*j/nsides;v=Vector(p)+(U*math.cos(ang)+V*math.sin(ang))*float(radii[i])
            result.append(swap(v))
    return np.array(result,dtype=np.float32)
ev=[];ei=[];energy_counts={};max_error=0.;anchor_error=0
min_rad={0:.011,1:.007,2:.021,3:.009,4:.009,5:.014,6:.0075,7:.026,8:.0055}
for c,o in energy:
    k=cat(c,o);states=samples[o.name];data=np.array(states[:4]);center=data.mean(axis=2)
    seam=float(np.max(np.abs(states[4]-states[0])));assert seam<.00003,(o.name,seam)
    N=center.shape[1]
    tol=.011 if k in (0,2,5) else .018 if k!=7 else .027
    ix=simplify(center,tol)
    if len(ix)<3 and N>=3:ix=sorted(set(ix+[N//2]))
    if len(ix)<2:continue
    radius=np.linalg.norm(data[0]-center[0,:,None,:],axis=2).mean(axis=1)
    # Minimum angular width keeps the intended thin veins readable at normal gameplay pixel size.
    # Preserve the source relative taper, not a constant cable.
    u=np.array(ix)/(N-1)
    r=np.maximum(radius[ix],min_rad[k]*(.32+.68*np.sin(np.pi*u)**.38) if k not in (0,1) else min_rad[k])
    ns=4 if k!=7 else 5
    verts=[mesh_state(center[j,ix],r,ns) for j in range(4)]
    base=verts[0];delta=[a-base for a in verts[1:]]
    ph=get_attr(o,'pulse_phase',0);speed=round(get_attr(o,'pulse_speed',2)) if k in [5,6,8] else 1 if k in [0,1] else 2
    speed=max(1,min(3,speed))
    offset=len(ev)
    for i in range(len(base)):
        t=float(u[i//ns]);ev.append((*base[i],t,ph,float(speed),float(k),*delta[0][i],*delta[1][i],*delta[2][i]))
    for i in range(len(ix)-1):
        for j in range(ns):
            a=offset+i*ns+j;b=offset+i*ns+(j+1)%ns
            # Reversed winding after axis swap. All energy rendered double-sided.
            ei.extend((a,b+ns,b,a,a+ns,b+ns))
    energy_counts[str(k)]=energy_counts.get(str(k),0)+1
print('ENERGY LOD',len(ev),len(ei)//3,energy_counts,flush=True)
# Binary assets do not require a plugin or per-frame CPU allocations.
path=out/'MoonGeometry.bytes'
with open(path,'wb') as f:
    f.write(b'S17M');f.write(struct.pack('<6I',1,len(rv),len(ri[0]),len(ri[1]),len(ev),len(ei)))
    f.write(np.asarray(rv,dtype='<f4').tobytes());f.write(np.asarray(ri[0],dtype='<u4').tobytes());f.write(np.asarray(ri[1],dtype='<u4').tobytes())
    f.write(np.asarray(ev,dtype='<f4').tobytes());f.write(np.asarray(ei,dtype='<u4').tobytes())
# Authentic source public NASA maps: retain the color atlas and bake the grayscale DEM
# gradient into compact texture-space relief (OpenGL Y-up channels, Unity default linear).
texdir=source.parent/'textures'
shutil.copy2(texdir/'lroc_color_poles_4k.tif',out/'LunarAlbedo.tif')
h=bpy.data.images.get('ldem_16_uint.tif')
assert h and h.packed_file
w0,h0=h.size
a=np.empty(w0*h0*4,dtype=np.float32);h.pixels.foreach_get(a);a=a.reshape(h0,w0,4)
w,h=2048,1024
x=np.linspace(0,w0-1,w).astype(np.int32);y=np.linspace(0,h0-1,h).astype(np.int32);height=a[y[:,None],x[None,:],0];del a
gy,gx=np.gradient(height);nx=-gx*85.;ny=-gy*85.;nz=np.ones_like(nx)
d=np.sqrt(nx*nx+ny*ny+nz*nz);img=np.clip(np.stack((nx/d,ny/d,nz/d),axis=-1)*127.5+127.5,0,255).astype(np.uint8)
# PNG row order top first; Unity samples same original bottom-up UV.
def chunk(tag,b):return struct.pack('!I',len(b))+tag+b+struct.pack('!I',zlib.crc32(tag+b)&0xffffffff)
raw=b''.join(b'\0'+img[j].tobytes() for j in range(h-1,-1,-1))
with open(out/'LunarRelief.png','wb') as f:f.write(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('!IIBBBBB',w,h,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(raw,7))+chunk(b'IEND',b''))
manifest={'source_blend':source.name,'source_sha256':hashlib.sha256(source.read_bytes()).hexdigest(),'source_maps':'NASA SVS/Ernie Wright CGI Moon Kit; NASA LRO LROC WAC + LOLA. https://svs.gsfc.nasa.gov/4720','geometry_sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'version':1,'rock_vertices':len(rv),'lunar_surface_tris':len(ri[0])//3,'fracture_rubble_tris':len(ri[1])//3,'energy_vertices':len(ev),'energy_tris':len(ei)//3,'geometry_bytes':path.stat().st_size,'rock_objects':rock_counts,'energy_objects_by_role':energy_counts,'sampled_frames':[1,61,121,181,241],'cycle_seconds':10,'draws':3,'normal_resolution':[w,h],'albedo_resolution':[4096,2048],'actual_3d':True}
(out/'MoonManifest.json').write_text(json.dumps(manifest,indent=2));print('MOON EXPORT PASS',json.dumps({k:v for k,v in manifest.items() if k!='rock_objects'}),flush=True)
