"""Rebuild Sector 17 tactical survivor from the licensed live Grab3D Hiker base.
Run from the Unity project root with Blender 4.5: blender -b -t 1 -P Tools/Survivor077/build_survivor.py
Non-destructive: only newly named 077 outputs, never changes the legacy FBX, .meta or prefab."""
import bpy,bmesh,numpy as np,math,json,os,sys,hashlib
from pathlib import Path
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
R=Path.cwd();src=R/'Assets/Models/Player'; tx=R/'Assets/Textures/Player';work=R/'Logs/Survivor077';art=R/'ArtSource/Player'; out=src/'RustSurvivor.fbx'
for d in (tx,work,art): d.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
bpy.ops.import_scene.fbx(filepath=str(src/'Survivor.fbx'),use_anim=False,use_custom_normals=True)
arm=next(o for o in sc.objects if o.type=='ARMATURE')
# Rebuild from the watertight original publisher GLB, not the previously reduced legacy FBX.
old_body=bpy.data.objects['Survivor_Body'];old_head=bpy.data.objects['Survivor_Head']
base_original=old_body.data.materials[0];head_original=old_head.data.materials[0]
bpy.data.objects.remove(old_body,do_unlink=True);bpy.data.objects.remove(old_head,do_unlink=True)
bpy.ops.import_scene.gltf(filepath=str(R/'ArtSource/Player/Raw/Grab3D-Hiker.glb'),bone_heuristic='TEMPERANCE')
raw_arm=next(o for o in sc.objects if o.type=='ARMATURE' and o!=arm)
body=next(o for o in sc.objects if o.type=='MESH')
# Retain the game's exact existing neutral rig and bind coordinates.
M=body.matrix_world.copy();body.parent=arm;body.matrix_world=M
for mod in body.modifiers:
 if mod.type=='ARMATURE':mod.object=arm
bpy.data.objects.remove(raw_arm,do_unlink=True)
arm.data.pose_position='REST';bpy.context.view_layer.update()
def active(ob):
 bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
# Source scan's duplicated UV vertices are welded at 0.15 mm in metre-space.
active(body);bm=bmesh.new();bm.from_mesh(body.data);bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.015);bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]);bm.to_mesh(body.data);bm.free()
# Only the non-hand surfaces can collapse in this pass. Finger anatomy retains source resolution.
vg=body.vertex_groups.new(name='SurfaceBudget')
for v in body.data.vertices:
 p=body.matrix_world@v.co; protect=abs(p.x)>.423 and p.z<.99
 vg.add([v.index],0 if protect else 1,'REPLACE')
mod=body.modifiers.new('Game topology, preserve hands','DECIMATE');mod.ratio=.166;mod.use_collapse_triangulate=True;mod.vertex_group=vg.name;mod.vertex_group_factor=1
while body.modifiers.find(mod.name)>0:bpy.ops.object.modifier_move_up(modifier=mod.name)
bpy.ops.object.modifier_apply(modifier=mod.name);
if body.vertex_groups.get('SurfaceBudget'):body.vertex_groups.remove(body.vertex_groups['SurfaceBudget'])
body.data.materials.clear();body.data.materials.append(base_original);body.data.materials.append(head_original)
# Correct source backpack skin, then split the actual head and body along the same existing anatomical seam.
gm={g.index:g.name for g in body.vertex_groups}
for v in body.data.vertices:
 p=body.matrix_world@v.co
 if p.y>.095 and p.z>1.45:
  moved=0.
  for n in ('Head','head_end','headfront','neck'):
   g=body.vertex_groups[n];w=next((x.weight for x in v.groups if x.group==g.index),0)
   if w>0:g.remove([v.index]);moved+=w
  if moved:
   g=body.vertex_groups['Spine'];w=next((x.weight for x in v.groups if x.group==g.index),0);g.add([v.index],min(1,w+moved),'REPLACE')
for f in body.data.polygons:
 vs=[body.data.vertices[i] for i in f.vertices];p=sum((body.matrix_world@v.co for v in vs),Vector())/len(vs)
 wh=sum(sum(g.weight for g in v.groups if gm[g.group] in ['Head','neck','head_end','headfront']) for v in vs)/len(vs)
 f.material_index=1 if p.z>=1.525 and p.y<.095 and abs(p.x)<.155 and (wh>.18 or p.z>1.62) else 0
 f.use_smooth=True
active(body);bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.separate(type='MATERIAL');bpy.ops.object.mode_set(mode='OBJECT')
mes=[o for o in sc.objects if o.type=='MESH'];assert len(mes)==2
for o in mes:
 fmax=max((sum(1 for f in o.data.polygons if f.material_index==i),i) for i in range(len(o.data.materials)))[1]
 if o.data.materials[fmax]==head_original:head=o;o.name='Head_Mesh'
 else:body=o;o.name='Body_Mesh'
 material=o.data.materials[fmax];o.data.materials.clear();o.data.materials.append(material)
 for f in o.data.polygons:f.material_index=0
 # Verify the hand surface before any split between clothing and hand.
 print('RAW_REDUCED',o.name,len(o.data.polygons),flush=True)
active(body)
# Tailored edges are cut into the scanned skin before splitting materials, avoiding polygonal sawtooth hems.
bm=bmesh.new();bm.from_mesh(body.data)
for pivot,normal in [((0,0,.953),(0,0,1)),((0,0,.853),(0,0,1)),((0,-.122,.809),(0,-.27,1))]:
 chosen=[f for f in bm.faces if all(abs((body.matrix_world@v.co).x)>.40 for v in f.verts)]
 edges=set(e for f in chosen for e in f.edges);verts=set(v for e in edges for v in e.verts)
 bmesh.ops.bisect_plane(bm,geom=chosen+list(edges)+list(verts),dist=.000001,plane_co=body.matrix_world.inverted()@Vector(pivot),plane_no=(body.matrix_world.to_3x3().transposed()@Vector(normal)).normalized())
bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3]);bm.to_mesh(body.data);bm.free()
P=[body.matrix_world@v.co for v in body.data.vertices];tri=[f.vertices[:] for f in body.data.polygons];bvh=BVHTree.FromPolygons(P,tri,all_triangles=True); kd=KDTree(len(P))
for i,p in enumerate(P):kd.insert(p,i)
kd.balance()
def front(x,z,origin=-.55):
 p,n,i,dist=bvh.ray_cast(Vector((x,origin,z)),Vector((0,1,0)),1.0);return p.y if p else -.17
def srcmat(name,dye=False):
 mat=bpy.data.materials[name];mat.use_nodes=True;nt=mat.node_tree;nt.nodes.clear();bs=nt.nodes.new('ShaderNodeBsdfPrincipled');ot=nt.nodes.new('ShaderNodeOutputMaterial');nt.links.new(bs.outputs[0],ot.inputs[0])
 def im(name,cs):
  im=bpy.data.images.load(str(name),check_existing=True);im.colorspace_settings.name=cs;n=nt.nodes.new('ShaderNodeTexImage');n.image=im;return n
 n=im(tx/'RustSurvivor_DyedAlbedo.png' if dye else src/'rig_basecolor.jpg','sRGB');nt.links.new(n.outputs['Color'],bs.inputs['Base Color'])
 n=im(src/'rig_normal.jpg','Non-Color');nm=nt.nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=1.2;nt.links.new(n.outputs['Color'],nm.inputs['Color']);nt.links.new(nm.outputs[0],bs.inputs['Normal']);bs.inputs['Roughness'].default_value=.70
 return mat
def dye():
 img=bpy.data.images.load(str(src/'rig_basecolor.jpg'),check_existing=True);w,h=img.size
 arr=np.empty(w*h*4,np.float32);img.pixels.foreach_get(arr);a=arr.reshape((-1,4));r,g,b=[a[:,i].copy() for i in range(3)]
 # Scan-texture dye in linear space: target the source red textile chroma. Luminance folds and textile grain survive.
 mix=np.clip((r/(g+1e-5)-1.9)/1.4,0,1)*np.clip((2.-g/(b+1e-5))/.75,0,1)*np.clip((r-.018)/.05,0,1)
 l=.45*r+.42*g+.13*b
 for i,v in enumerate((.33,.415,.295)):a[:,i]=a[:,i]*(1-mix)+l*v*mix
 dest=bpy.data.images.new('RustSurvivor_DyedAlbedo',width=w,height=h,alpha=False);dest.pixels.foreach_set(arr);dest.filepath_raw=str(tx/'RustSurvivor_DyedAlbedo.png');dest.file_format='PNG';dest.save();bpy.data.images.remove(dest)
dye();base=srcmat('Survivor_PBR',True);srcmat('Survivor_Head_PBR')
matnames=['Canvas077','Leather077','Hardware077']; gear={}
def gear_mat(name):
 m=bpy.data.materials.new(name);m.use_nodes=True;nt=m.node_tree;bs=nt.nodes.get('Principled BSDF');base=tx/'Raw/Tactical077'
 for suffix,role in [('BaseColor.jpg','base'),('NormalGL.jpg','norm'),('MaskMap.png','mask')]:
  path=base/(name+'_'+suffix);assert path.is_file(),path
  i=bpy.data.images.load(str(path),check_existing=True);i.colorspace_settings.name='sRGB' if role=='base' else 'Non-Color'
  n=nt.nodes.new('ShaderNodeTexImage');n.image=i
  if role=='base':nt.links.new(n.outputs['Color'],bs.inputs['Base Color'])
  elif role=='norm':
   nm=nt.nodes.new('ShaderNodeNormalMap');nt.links.new(n.outputs['Color'],nm.inputs['Color']);nt.links.new(nm.outputs[0],bs.inputs['Normal'])
  else:
   sep=nt.nodes.new('ShaderNodeSeparateColor');nt.links.new(n.outputs['Color'],sep.inputs['Color']);nt.links.new(sep.outputs[0],bs.inputs['Metallic'])
   inv=nt.nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1.;nt.links.new(n.outputs['Alpha'],inv.inputs[1]);nt.links.new(inv.outputs[0],bs.inputs['Roughness']);i.alpha_mode='CHANNEL_PACKED'
 return m
for nm in matnames:gear[nm]=gear_mat(nm)
# The licensed base has ten individual fingers but no phalanges. Measure each fingertip and fit centerlines in the source A-pose.
arr=np.array([list(p) for p in P]);chains={};inv=arm.matrix_world.inverted()
active(arm);bpy.ops.object.mode_set(mode='EDIT')
for side,s in [('Left',1),('Right',-1)]:
 for digit,yr,rz,ry,rx in [('Thumb',-.194,.902,-.143,.493),('Index',-.163,.849,-.148,.541),('Middle',-.134,.851,-.124,.551),('Ring',-.103,.844,-.100,.545),('Little',-.073,.833,-.075,.537)]:
  pts=arr[(s*arr[:,0]>.485)&(abs(arr[:,1]-yr)<.011)];tip=pts[pts[:,2].argmin()];start=np.array([s*rx,ry,rz]);joints=[]
  for t in (0,.44,.74,1):
   q=(1-t)*start+t*tip
   if t not in (0,1):
    cloud=arr[(s*arr[:,0]>.48)&(abs(arr[:,2]-q[2])<.006)&(abs(arr[:,1]-q[1])<.013)]
    if len(cloud)>4:q[:2]=np.median(cloud[:,:2],axis=0)
   joints.append(Vector(q))
  names=[];par=arm.data.edit_bones[side+'Hand']
  for j,part in enumerate(['Proximal','Intermediate','Distal']):
   n=side+digit+part;b=arm.data.edit_bones.new(n);b.head=inv@joints[j];b.tail=inv@joints[j+1];b.parent=par;b.use_connect=j>0;b.align_roll(arm.matrix_world.to_3x3().inverted()@Vector((s,0,0)));par=b;names.append(n)
  chains[side+digit]=(joints,names)
bpy.ops.object.mode_set(mode='OBJECT')
for j,ns in chains.values():
 for n in ns: body.vertex_groups.new(name=n)
def clamp(x,a=0,b=1):return min(b,max(a,x))
def finger(p):
 side='Left' if p.x>0 else 'Right';options=[]
 for k,(js,ns) in chains.items():
  if not k.startswith(side):continue
  # distance to extended line above knuckles only for candidate selection; fades into the hand group.
  for i in range(3):
   a,b=js[i:i+2];d=b-a;t=(p-a).dot(d)/d.length_squared;t=clamp(t,-.6 if i==0 else 0,1)
   dist=(p-(a+d*t)).length_squared;options.append((dist,k,i,t))
 _,k,i,t=min(options);return k,i,t
# Geodesic skinning on connected hand topology. Unlike spatial closest-bone selection, adjacent fingers
# cannot steal each other's skin simply because they touch in the source A-pose.
import heapq
adj=[[] for p in P]
for e in body.data.edges:
 i,j=e.vertices;d=(P[i]-P[j]).length;adj[i].append((j,d));adj[j].append((i,d))
def ss(t):t=clamp(t);return t*t*(3-2*t)
original=[[(body.vertex_groups[g.group].name,g.weight) for g in v.groups] for v in body.data.vertices]
for side,sign in [('Left',1),('Right',-1)]:
 domain={i for i,p in enumerate(P) if sign*p.x>.415 and p.z<.982}
 names=[k for k in chains if k.startswith(side)];dist={}
 for k in names:
  tip=chains[k][0][-1];seeds=sorted(domain,key=lambda i:(P[i]-tip).length_squared)[:3]
  D={i:float('inf') for i in domain};q=[]
  for i in seeds:D[i]=(P[i]-tip).length;heapq.heappush(q,(D[i],i))
  while q:
   d,i=heapq.heappop(q)
   if d>D[i]+1e-10:continue
   for j,w in adj[i]:
    if j in D and d+w<D[j]:D[j]=d+w;heapq.heappush(q,(D[j],j))
  dist[k]=D
 slots=[side+'Hand']+[n for k in names for n in chains[k][1]]
 W={}
 for i in domain:
  p=P[i];choices=[]
  for k in names:
   js,ns=chains[k];d=dist[k][i]
   if not math.isfinite(d):continue
   # Compare remaining distance to the fingertip with the anatomical finger length.
   seg=[(js[j+1]-js[j]).length for j in range(3)];length=sum(seg)
   prog=length-d
   score=prog-.15*abs((p-js[0]).dot(Vector((1,0,0))))
   choices.append((score,k,prog,seg))
  if not choices:continue
  score,k,prog,seg=max(choices)
  # Hard ownership exists only distal to the web; extension into the palm is smooth.
  spread=.016 if k.endswith('Thumb') else .013
  fw=ss((prog+spread)/(spread+.010))
  if p.z>.920:fw*=ss((.953-p.z)/.033)
  if fw<.0001 and p.z>.91:continue
  weights=np.zeros(len(slots),dtype=np.float64);weights[0]=1-fw
  centers=[seg[0]*.45,seg[0]+seg[1]*.45,seg[0]+seg[1]+seg[2]*.55]
  if prog<=centers[0]:a,b,u=0,0,0.
  elif prog>=centers[-1]:a,b,u=2,2,0.
  else:
   a=0 if prog<=centers[1] else 1;b=a+1;u=ss((prog-centers[a])/(centers[b]-centers[a]))
  j=slots.index(chains[k][1][a]);weights[j]+=fw*(1-u)
  j=slots.index(chains[k][1][b]);weights[j]+=fw*u
  W[i]=weights
 # Smooth group transitions by topology-aware Laplacian diffusion, not across Euclidean gaps.
 # Palm/wrist anchors are preserved outside this domain. Fingertips retain actual dominant distal weights.
 for _ in range(6):
  NW={}
  for i,v in W.items():
   p=P[i];neigh=[(W[j],1./max(d,.002)) for j,d in adj[i] if j in W]
   if not neigh: NW[i]=v;continue
   mean=sum((x*w for x,w in neigh),np.zeros_like(v))/sum(w for x,w in neigh)
   NW[i]=v*.40+mean*.60
  W=NW
 # Cap each vertex to four normalized influences, preserving genuine wrist blending above the joint.
 for i,w in W.items():
  p=P[i];v=body.data.vertices[i];factor=ss((.953-p.z)/.041)
  if factor<.0001:continue
  merged={n:ww*(1-factor) for n,ww in original[i]}
  for n,a in zip(slots,w):merged[n]=merged.get(n,0)+factor*float(a)
  weights=sorted(merged.items(),key=lambda x:-x[1])[:4];total=sum(ww for n,ww in weights)
  for g in list(v.groups):body.vertex_groups[g.group].remove([i])
  for n,ww in weights:
   if ww>1e-5:body.vertex_groups[n].add([i],ww/total,'REPLACE')
# Split true arms at raglan seam; do not duplicate visible geometry. Assign actual fingerless leather glove faces up to proximal sections.
active(body);body.data.materials.append(base.copy()); am=body.data.materials[-1];am.name='ArmSplitTemp';body.data.materials.append(gear['Leather077'])
for f in body.data.polygons:
 vs=[body.data.vertices[i] for i in f.vertices];p=sum((P[v.index] for v in vs),Vector())/len(vs)
 groups=sum(sum(g.weight for g in v.groups if any(x in body.vertex_groups[g.group].name for x in ('Arm','Hand','Thumb','Index','Middle','Ring','Little'))) for v in vs)/len(vs)
 if (groups>.48 and abs(p.x)>.17) or (abs(p.x)>.31 and p.z>.67):
  f.material_index=1
  if abs(p.x)>.44 and .78<p.z<.953:
   k,i,t=finger(p)
   if p.z>(.853 if k.endswith('Thumb') else .809+.27*(p.y+.122)):
    f.material_index=2
    for li in f.loop_indices:
     q=P[body.data.loops[li].vertex_index];body.data.uv_layers.active.data[li].uv=((q.y+q.x*.44)*4,q.z*4)
bm=bmesh.new();bm.from_mesh(body.data)
for f in bm.faces:f.select=f.material_index>0
bm.to_mesh(body.data);bm.free()
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_mode(type='FACE');bpy.ops.mesh.separate(type='SELECTED');bpy.ops.object.mode_set(mode='OBJECT')
arms=next(o for o in sc.objects if o.type=='MESH' and o not in (body,head));arms.name='Arms_Mesh';arms.data.name='Arms_Mesh'
for o in (body,arms):
 for f in o.data.polygons:
  if f.material_index==1:f.material_index=0
# Rounded soft-goods patterns, sampled directly against actual body surface. Build a single skinned accessory buffer per owner.
class Batch:
 def __init__(self):self.v=[];self.f=[];self.mat=[];self.w=[];self.uv=[]
 def vert(self,p,w):self.v.append(Vector(p));self.w.append(w);return len(self.v)-1
 def face(self,ids,m):self.f.append(tuple(ids));self.mat.append(matnames.index(m))
 def output(self,owner):
  if not self.v:return
  inv=owner.matrix_world.inverted();me=bpy.data.meshes.new(owner.name+'_Equipment');me.from_pydata([inv@p for p in self.v],[],self.f);me.update()
  ob=bpy.data.objects.new(me.name,me);sc.collection.objects.link(ob);ob.matrix_world=owner.matrix_world.copy()
  for nm in matnames:me.materials.append(gear[nm])
  uv=me.uv_layers.new(name='UVMap')
  for f,ma in zip(me.polygons,self.mat):
   f.material_index=ma;f.use_smooth=True;n=f.normal;axis=max(range(3),key=lambda j:abs(n[j]));a,b=((1,2),(0,2),(0,1))[axis]
   for li in f.loop_indices:
    p=self.v[me.loops[li].vertex_index];uv.data[li].uv=(p[a]*3.,p[b]*3.)
  for i,(p,w) in enumerate(zip(self.v,self.w)):
   if isinstance(w,str):groups=[(w,1)]
   else:
    _,j,_=kd.find(p);orig=body_weights[j];groups=orig
   for name,val in groups:
    g=ob.vertex_groups.get(name) or ob.vertex_groups.new(name=name);g.add([i],val,'REPLACE')
  if owner.name=='Arms_Mesh':
   bm=bmesh.new();bm.from_mesh(ob.data);bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]);bm.to_mesh(ob.data);bm.free()
  active(owner);ob.select_set(True);bpy.ops.object.join()
def nativeweights():
 # body split reindexed vertices. Recover weights for gear from closest retained body or arm geometry.
 lookup=KDTree(sum(len(o.data.vertices) for o in [body,arms]));weights=[];i=0
 for o in [body,arms]:
  for v in o.data.vertices:
   lookup.insert(o.matrix_world@v.co,i);weights.append([(o.vertex_groups[g.group].name,g.weight) for g in v.groups]);i+=1
 lookup.balance();return [weights[lookup.find(p)[1]] for p in P]
body_weights=nativeweights();B=Batch();A=Batch()
def tube(batch,points,rad,m,w=None,sides=6,closed=False):
 pts=[Vector(p) for p in points];rings=[]
 for i,p in enumerate(pts):
  if closed:d=pts[(i+1)%len(pts)]-pts[i-1]
  else:d=pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]
  d.normalize();ref=Vector((0,1,0)) if abs(d.y)<.9 else Vector((1,0,0));u=d.cross(ref).normalized();v=d.cross(u).normalized()
  rings.append([batch.vert(p+rad*(u*math.cos(2*math.pi*j/sides)+v*math.sin(2*math.pi*j/sides)),w) for j in range(sides)])
 for i in range(len(rings) if closed else len(rings)-1):
  a,b=rings[i],rings[(i+1)%len(rings)]
  for j in range(sides):batch.face([a[j],a[(j+1)%sides],b[(j+1)%sides],b[j]],m)
 if not closed:batch.face(rings[0][::-1],m);batch.face(rings[-1],m)
def rect(cx,cz,ww,hh,r,n=3):
 x=ww*.5;y=hh*.5;r=min(r,x*.8,y*.8);ps=[]
 for a,dx,dz in [(0,1,1),(90,-1,1),(180,-1,-1),(270,1,-1)]:
  for t in np.linspace(a,a+90,n+1):
   th=math.radians(t);ps.append((cx+dx*(x-r)+r*math.cos(th),cz+dz*(y-r)+r*math.sin(th)))
 return ps
def patch(batch,cx,cz,ww,hh,r,depth,baseoff,m,w=None,basefn=front,crest=0):
 ps=rect(cx,cz,ww,hh,r);rings=[]
 for scale,off in [(1,0),(1,.65),(.93,.97),(.70,1.04)]:
  rr=[]
  for x,z in ps:
   x=cx+scale*(x-cx);z=cz+scale*(z-cz);y=basefn(x,z)-baseoff-depth*off
   rr.append(batch.vert((x,y,z),w))
  rings.append(rr)
 for a,b in zip(rings,rings[1:]):
  for j in range(len(a)):batch.face((a[j],a[(j+1)%len(a)],b[(j+1)%len(a)],b[j]),m)
 center=batch.vert((cx,basefn(cx,cz)-baseoff-depth*(1.04+crest),cz),w)
 for j in range(len(ps)):batch.face((rings[-1][j],rings[-1][(j+1)%len(ps)],center),m)
def ribbon(batch,path,width,off,mat,w=None):
 pts=[Vector((x,0,z)) for x,z in path];rings=[]
 for i,p in enumerate(pts):
  d=pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)];d.normalize();g=Vector((d.z,0,-d.x));row=[]
  for t in (-.5,-.4,0,.4,.5):
   q=p+width*t*g;q.y=front(q.x,q.z)-off-.002*(1-2*abs(t));row.append(batch.vert(q,w))
  rings.append(row)
 for a,b in zip(rings,rings[1:]):
  for j in range(4):batch.face([a[j],a[j+1],b[j+1],b[j]],mat)
def frontline(batch,xz,off,r,mat,w=None,closed=False):tube(batch,[(x,front(x,z)-off,z) for x,z in xz],r,mat,w,6,closed)
# Front carrier follows scan folds; convex panel subdivided vertically/horizontally with bevelled perimeter and binding.
levels=[(1.075,.132),(1.095,.177),(1.17,.191),(1.29,.186),(1.35,.157),(1.397,.115)]
rows=[]
for z,width in levels:
 row=[]
 for t in np.linspace(-1,1,13):
  x=width*t;row.append(B.vert((x,front(x,z)-.014-.007*(1-t*t),z),None))
 rows.append(row)
for a,b in zip(rows,rows[1:]):
 for i in range(len(a)-1):B.face([a[i],a[i+1],b[i+1],b[i]],'Canvas077')
outline=[(-w,z) for z,w in levels]+[(w,z) for z,w in reversed(levels)]
frontline(B,outline,.017,.0048,'Leather077',closed=True)
for sign in (-1,1):
 ribbon(B,[(sign*x,z) for x,z in [(.123,1.31),(.133,1.364),(.135,1.414),(.115,1.457),(.096,1.475)]],.048,.023,'Canvas077')
 patch(B,sign*.134,1.372,.044,.032,.006,.003,.026,'Hardware077')
 patch(B,sign*.134,1.372,.030,.017,.004,.002,.030,'Leather077')
# PALS webbing (separate loops with tucks at edges), four cargo utility pouches and folded closures.
for z in [1.209,1.249,1.29]:
 for i in range(-3,4):
  cx=i*.043;path=[(cx-.019,z),(cx-.014,z+.001),(cx,z+.0014),(cx+.014,z+.001),(cx+.019,z)]
  ribbon(B,path,.010,.025,'Canvas077')
for i,cx in enumerate([-.125,-.045,.040,.123]):
 z=1.16+(.009 if i in (0,3) else 0);w=.074 if i in (0,3) else .079
 patch(B,cx,z,w,.135,.014,.033,.024,'Canvas077',crest=.13)
 patch(B,cx,z+.034,w*.99,.058,.012,.014,.057,'Leather077')
 patch(B,cx,z+.018,.015,.022,.004,.003,.070,'Hardware077')
# Belt strap, matte buckle, hip-side flask with short screw cap and carabiner.
ribbon(B,[(-.181,1.030),(-.14,1.025),(-.07,1.02),(0,1.019),(.07,1.02),(.14,1.025),(.181,1.03)],.034,.012,'Leather077','Hips')
patch(B,0,1.019,.062,.041,.007,.006,.015,'Hardware077','Hips')
patch(B,0,1.019,.043,.023,.004,.003,.022,'Leather077','Hips')
def ellipse(batch,levels,sides,m,w):
 rings=[]
 for x,y,z,rx,ry in levels:
  rings.append([batch.vert((x+rx*math.cos(2*math.pi*j/sides),y+ry*math.sin(2*math.pi*j/sides),z),w) for j in range(sides)])
 for a,b in zip(rings,rings[1:]):
  for j in range(sides):batch.face((a[j],a[(j+1)%sides],b[(j+1)%sides],b[j]),m)
 batch.face(rings[0][::-1],m);batch.face(rings[-1],m)
ellipse(B,[(.202,-.081,z,rx,ry) for z,rx,ry in [(.80,.018,.025),(.807,.030,.039),(.823,.036,.048),(.922,.035,.048),(.941,.032,.041),(.955,.019,.025),(.96,.012,.014)]],18,'Hardware077','Hips')
ellipse(B,[(.202,-.081,z,.014,.015) for z in (.958,.972)],14,'Leather077','Hips')
ellipse(B,[(.202,-.081,z,.037,.049) for z in (.837,.849,.899,.910)],18,'Canvas077','Hips')
cp=rect(-.16,1.002,.032,.057,.014,5)
frontline(B,cp,.026,.004,'Hardware077','Hips',True)
# Hard bent kneecaps with rubber edge rings, protective ridges and webbing. Shoelaces conform to actual boot geometry.
for s,side in [(1,'Left'),(-1,'Right')]:
 cx=s*.148;z=.508
 patch(B,cx,z,.108,.146,.034,.014,.009,'Leather077',side+'Leg',crest=.3)
 patch(B,cx,z,.091,.119,.027,.014,.021,'Hardware077',side+'Leg',crest=.24)
 for zo in (-.028,0,.028):frontline(B,[(cx+t,z+zo+.006*(1-(t/.032)**2)) for t in np.linspace(-.032,.032,7)],.038,.0027,'Leather077',side+'Leg')
 # Cross-lace rows placed using downward surface rays into actual boot uppers.
 def top(x,y):
  p,*_=bvh.ray_cast(Vector((x,y,.218)),Vector((0,0,-1)),.22);return p.z if p else .12
 for row in range(4):
  y0=-.229+row*.023;y1=y0+.022;xx=s*(.198-row*.004)
  for dir in (-1,1):
   pp=[]
   for t in np.linspace(0,1,5):
    x=xx+dir*.025*(1-2*t);y=y0+(y1-y0)*t;pp.append((x,y,top(x,y)+.0035+.002*math.sin(math.pi*t)))
   tube(B,pp,.0024,'Canvas077',side+'Foot',5)
 # Glove back-of-hand protection explicitly fitted to lateral shell, plus four raised knuckle ridges.
 def palm(y,z):
  p,*_=bvh.ray_cast(Vector((s*.7,y,z)),Vector((-s,0,0)),.25);return p.x if p else s*.535
 def pad(y,z,wy,hz,r,d):
  pts=rect(y,z,wy,hz,r,3);rings=[]
  for sca,h in [(1,.001),(.96,d*.7),(.78,d)]:
   ring=[]
   for yy,zz in pts:
    yy=y+(yy-y)*sca;zz=z+(zz-z)*sca;ring.append(A.vert((palm(yy,zz)+s*h,yy,zz),None))
   rings.append(ring)
  for a,b in zip(rings,rings[1:]):
   for j in range(len(a)):A.face((a[j],a[(j+1)%len(a)],b[(j+1)%len(a)],b[j]),'Leather077')
  A.face(rings[0][::-1],'Leather077')
  A.face(rings[-1],'Leather077')
 pad(-.098,.892,.053,.064,.013,.0048)
 for yy in (-.143,-.122,-.099,-.078):pad(yy,.853,.016,.018,.006,.0044)
# Join matching material slots while retaining each rigged body independent.
B.output(body);A.output(arms)
def compact(o):
 slots=list(o.data.materials);used=sorted(set(f.material_index for f in o.data.polygons));uniq=[]
 for idx in used:
  if slots[idx] not in uniq:uniq.append(slots[idx])
 ids=[uniq.index(slots[f.material_index]) for f in o.data.polygons];o.data.materials.clear()
 for m in uniq:o.data.materials.append(m)
 for p,i in zip(o.data.polygons,ids):p.material_index=i
 o.data.calc_loop_triangles()
for o in (body,head,arms):compact(o)
sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.render.threads_mode='FIXED';sc.render.threads=1
arm.data.pose_position='POSE'
for pb in arm.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update()
# Point external images at tracked textures relative to .blend. Source scene never appears as second Unity asset.
bpy.context.preferences.filepaths.save_version=0
for im in bpy.data.images:
 if not im.users or not im.filepath:continue
 p=Path(bpy.path.abspath(im.filepath));
 if p.is_file(): im.filepath='//'+os.path.relpath(str(p),str(art)).replace(os.sep,'/')
bpy.ops.wm.save_as_mainfile(filepath=str(art/'RustSurvivor.blend'),compress=True,relative_remap=False)
active(arm)
for o in (body,head,arms):o.select_set(True)
tmp=work/'RustSurvivor.candidate.fbx'
bpy.ops.export_scene.fbx(filepath=str(tmp),use_selection=True,object_types={'ARMATURE','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_mesh_modifiers=True,use_triangles=True,use_tspace=True,bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
# A fresh scene round-trip is the source of all reported measurements.
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(tmp),use_anim=False)
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert {o.name for o in meshes}=={'Arms_Mesh','Head_Mesh','Body_Mesh'}
assert len(rig.data.bones)==54
report={'source':'https://grab3d.com/models/characters/hiker/','baseLicense':'CC0 1.0, AI-assisted source disclosed by publisher; see MODEL_LICENSE.txt','sourceSha256':hashlib.sha256((R/'ArtSource/Player/Raw/Grab3D-Hiker.glb').read_bytes()).hexdigest(),'rigDonorSha256':hashlib.sha256((src/'Survivor.fbx').read_bytes()).hexdigest(),'scaleMeters':1,'meshes':{},'fingerBoneWeights':{},'modelHumanMap':json.loads((src/'SurvivorManifest.json').read_text())['modelHumanMap']}
allpts=[];ntris=0
for o in meshes:
 o.data.calc_loop_triangles();p=[o.matrix_world@v.co for v in o.data.vertices];allpts+=p;ntris+=len(o.data.loop_triangles)
 assert o.data.uv_layers.active and all(v.groups for v in o.data.vertices),o.name
 report['meshes'][o.name]={'triangles':len(o.data.loop_triangles),'materials':[m.name for m in o.data.materials]}
 if o.name=='Arms_Mesh':
  for k,(js,ns) in chains.items():
   for n in ns:
    gi=o.vertex_groups[n].index;c=sum(1 for v in o.data.vertices if any(g.group==gi and g.weight>.1 for g in v.groups));assert c>0,n
    report['fingerBoneWeights'][n]=c;report['modelHumanMap'][n]=n
assert 30000<=ntris<=60000,ntris
height=max(p.z for p in allpts)-min(p.z for p in allpts);assert abs(height-1.8)<.002,height
# Move each distal/intermediate/proximal separately and confirm a skinned hand vertex moves; restore all transforms.
hand=bpy.data.objects['Arms_Mesh'];dg=bpy.context.evaluated_depsgraph_get()
def get_pose():
 eo=hand.evaluated_get(dg);mesh=eo.to_mesh()
 a=np.array([tuple(eo.matrix_world@v.co) for v in mesh.vertices]);eo.to_mesh_clear();return a
rest=get_pose();motion={}
for k,(js,ns) in chains.items():
 for n in ns:
  pb=rig.pose.bones[n];pb.rotation_mode='XYZ';pb.rotation_euler.x=.27;bpy.context.view_layer.update();delta=np.linalg.norm(get_pose()-rest,axis=1);motion[n]=round(float(delta.max()),6);assert motion[n]>.001,(n,motion[n]);pb.rotation_euler.x=0;bpy.context.view_layer.update()
report.update({'bones':54,'triangles':ntris,'heightMeters':height,'bounds':[[round(fn(p[i] for p in allpts),5) for i in range(3)] for fn in (min,max)],'fingerPoseMaxDisplacementMeters':motion,'fbxSha256':hashlib.sha256(tmp.read_bytes()).hexdigest()})
out.write_bytes(tmp.read_bytes());(src/'RustSurvivorManifest.json').write_text(json.dumps(report,indent=2));print('RUST_SURVIVOR_OK',json.dumps({k:report[k] for k in ['heightMeters','triangles','meshes','bones','bounds']}),flush=True)
