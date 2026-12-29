"""0.104: independent debris IDs and genuinely 3D front plasma arcs on approved V7 mesh.
Usage: python EnhanceShatteredMoon0104.py <0.103 packed asset folder> <destination asset folder>
Requires numpy; original main rock stays exact; only right horizontal plasma refined.
"""
from pathlib import Path
import hashlib, json, math, sys, struct
import numpy as np
base,out=map(Path,sys.argv[1:3]);out.mkdir(parents=True,exist_ok=True)
b=(base/'MoonGeometry.bytes').read_bytes();m=json.loads((base/'MoonManifest.json').read_text());assert hashlib.sha256(b).hexdigest()==m['geometry_sha256']
assert b[:4]==b'S17M';version,n,s,f,e,i=struct.unpack_from('<6I',b,4);assert version==1
stone=np.frombuffer(b,dtype='<f4',count=8*n,offset=28).reshape(n,8);so=28+32*n;si=np.frombuffer(b,dtype='<u4',count=s,offset=so);fi=np.frombuffer(b,dtype='<u4',count=f,offset=so+4*s);eo=so+4*(s+f);old_e=np.frombuffer(b,dtype='<f4',count=e*16,offset=eo).reshape(e,16);old_i=np.frombuffer(b,dtype='<u4',count=i,offset=eo+64*e)
assert len(b)==eo+64*e+4*i
# Fluid right cross-fissure plasma only: the source had repeated saw teeth.
# Resample every 3D centre-line by normalized curve coordinate, smooth fine
# zig-zags while preserving the original endpoints/actual crack shape, and
# rebuild its four animated states. All other V7 energy bytes remain intact.
old_e=old_e.copy();bound=np.r_[0,np.flatnonzero(np.diff(old_e[:,3])<-.5)+1,e];smoothed=[];rough_before=0.;rough_after=0.
for group,(lo,hi) in enumerate(zip(bound[:-1],bound[1:])):
 role=int(old_e[lo,6]);pos=old_e[lo:hi,:3];mid=pos.mean(axis=0);span=np.ptp(pos,axis=0)
 if role not in (2,3) or mid[0]<1.5 or abs(mid[1])>.75 or span[0]<2.7:continue
 ns=4;data=old_e[lo:hi];U=data[::ns,3];assert len(data)==len(U)*ns;u0=np.linspace(0,1,257);sigma=6.5;K=np.arange(-22,23);weight=np.exp(-.5*(K/sigma)**2);weight/=weight.sum();states=[]
 for q in range(4):
  p=(data[:,:3]+(data[:,7+3*(q-1):10+3*(q-1)] if q else 0)).reshape(-1,ns,3);center=p.mean(axis=1);dense=np.column_stack([np.interp(u0,U,center[:,k]) for k in range(3)]);soft=np.column_stack([np.convolve(np.pad(dense[:,k],(22,22),mode='edge'),weight,mode='valid') for k in range(3)]);soft[0]=dense[0];soft[-1]=dense[-1]
  # Retain exact endpoints; a slight forward taper prevents wall intersections.
  soft[:,2]-=.025*np.sin(np.pi*u0)**2
  new=np.column_stack([np.interp(U,u0,soft[:,k]) for k in range(3)]);new[0]=center[0];new[-1]=center[-1];states.append((p+new[:,None,:]-center[:,None,:]).reshape(-1,3));rough_before+=float(np.linalg.norm(np.diff(dense,n=2,axis=0),axis=1).sum());rough_after+=float(np.linalg.norm(np.diff(soft,n=2,axis=0),axis=1).sum())
 data[:,:3]=states[0];data[:,7:10]=states[1]-states[0];data[:,10:13]=states[2]-states[0];data[:,13:16]=states[3]-states[0];smoothed.append(group)
assert len(smoothed)==23 and rough_after<rough_before*.71,(len(smoothed),rough_before,rough_after)

# Exporter wrote each object consecutively into its material submesh. Everything
# after three main pieces occupies wall-index segment. Only the individually
# named ORBITAL shards get IDs; the main rock and internal rubble stay exact.
objs=m['rock_objects'];first=3;cursor=len(fi)-3*sum(x['triangles'] for x in objs[first:]);assert cursor>=0
ids=np.zeros(n,dtype=np.uint8);pivots=[];orb_names=[];claimed=set(np.unique(np.concatenate((si,fi[:cursor]))).tolist())
for ob in objs[first:]:
 count=3*ob['triangles'];idx=np.unique(fi[cursor:cursor+count]);cursor+=count
 if ob['name'].startswith('SM_OrbitalShard_'):
  assert not claimed.intersection(idx.tolist()),ob['name']; assert not ids[idx].any(); piv=stone[idx,:3].mean(axis=0);pivots.append(piv);orb_names.append(ob['name']);ids[idx]=len(pivots)
 else:assert not ids[idx].any(),ob['name']
 claimed.update(idx.tolist())
assert cursor==len(fi) and 30<=len(pivots)<255
orbit=out/'MoonOrbits.bytes';orbit.write_bytes(b'S17O'+struct.pack('<3I',1,n,len(pivots))+np.asarray(pivots,dtype='<f4').tobytes()+ids.tobytes())
# Projection onto actual exterior triangles, front is -Z in Unity mesh space.
# Exact barycentric ray intersections, not a 2D drawn overlay or approximate sphere.
tri=stone[si.reshape(-1,3),:3];a=tri[:,0,:2];v0=tri[:,1,:2]-a;v1=tri[:,2,:2]-a;den=v0[:,0]*v1[:,1]-v0[:,1]*v1[:,0]
valid=np.abs(den)>1e-8;inv=np.zeros_like(den);inv[valid]=1/den[valid]
front=stone[np.unique(si)];front=front[front[:,5]<-.15,:3]
def z_at(p):
 d=np.asarray(p)-a;u=(d[:,0]*v1[:,1]-d[:,1]*v1[:,0])*inv;v=(v0[:,0]*d[:,1]-v0[:,1]*d[:,0])*inv
 ok=valid&(u>=-1e-5)&(v>=-1e-5)&(u+v<=1.00001)
 if not ok.any():return np.nan
 z=tri[:,0,2]+u*(tri[:,1,2]-tri[:,0,2])+v*(tri[:,2,2]-tri[:,0,2]);return float(z[ok].min())
def anchor(p):
 z=z_at(p)
 if np.isfinite(z):return np.array([*p,z],float)
 j=np.argmin(((front[:,:2]-p)**2).sum(axis=1));return front[j].astype(float)
# Asymmetric grouped closed arches leading out of central fractures to terrain
# across the visible face. Multiple current fibers share each set of attachments.
pairs=[((-.72,2.50),(-2.87,2.45)),((.64,2.55),(2.75,2.70)),((-.78,1.42),(-3.48,.67)),((.72,1.05),(3.25,.78)),((-.55,.50),(-1.90,3.54)),((.73,.46),(1.90,3.28)),((-.62,-.48),(-3.47,-1.23)),((.79,-.56),(3.28,-1.48)),((-.87,-1.55),(-2.4,-3.18)),((.69,-1.71),(2.04,-3.22)),((-.57,-2.61),(-1.13,-3.84)),((.65,-2.22),(3.12,-2.18)),((-.83,.10),(-2.51,-2.31)),((.72,.10),(2.44,-2.66))]
rng=np.random.default_rng(104);N=43;sides=5;u=np.linspace(0,1,N);env=np.sin(np.pi*u);new_v=[];new_i=[];anchor_error=0.;surface_delta=0.;added=[]
def tube(path,radius):
 tangent=np.gradient(path,axis=0);tangent/=np.linalg.norm(tangent,axis=1)[:,None]
 ref=np.tile([0.,0.,1.],(len(path),1));U=np.cross(tangent,ref);low=np.linalg.norm(U,axis=1)<.05;U[low]=np.cross(tangent[low],[0.,1.,0.]);U/=np.linalg.norm(U,axis=1)[:,None];V=np.cross(tangent,U)
 a=np.arange(sides)*2*np.pi/sides
 return (path[:,None,:]+radius[:,None,None]*(U[:,None,:]*np.cos(a)[None,:,None]+V[:,None,:]*np.sin(a)[None,:,None])).reshape(-1,3)
for j,(lo,hi) in enumerate(pairs):
 A=anchor(np.array(lo));B=anchor(np.array(hi));d=B[:2]-A[:2];length=np.linalg.norm(d); assert length>.75
 sideways=np.array([-d[1],d[0]])/length; arch=(.28+.28*rng.random())*(1 if j%2 else -1); height=.28+.38*rng.random()+.09*length
 xy=A[:2][None,:]*(1-u[:,None])+B[:2][None,:]*u[:,None]+sideways[None,:]*(arch*env[:,None]);zz=np.array([z_at(p) for p in xy]);ok=np.flatnonzero(np.isfinite(zz));assert len(ok)>N*.5;zz=np.interp(np.arange(N),ok,zz[ok]);z_raw=zz.copy()
 # Keep surface-following lower bound while filtering sharp triangle switches.
 zz=np.minimum(zz,np.convolve(np.pad(zz,(3,3),mode='edge'),np.ones(7)/7,mode='valid'));z=zz-height*env**.72
 central=np.column_stack((xy,z));central[0]=A;central[-1]=B
 bundles=5 if j%3 else 6
 for k in range(bundles):
  ph=rng.random()*2*np.pi; wind=.04+.05*rng.random();koff=(k-(bundles-1)/2)*.036;role=5 if k==bundles//2 else 6 if k%2 else 8
  radius0=.0105 if role==5 else .0067 if role==6 else .0057; radii=radius0*(.5+.5*env**.4)
  states=[];centers=[]
  for step in range(5):
   t=(step%4)*np.pi/2;path=central.copy();wave=np.sin(u*2*np.pi*1.35+ph+t);spread=koff+wind*wave
   path[:,:2]+=sideways[None,:]*env[:,None]*(spread+.07*np.sin(u*2*np.pi-t+j))[:,None];path[:,2]-=env*(.05*np.sin(u*2*np.pi+ph-t)+.025*koff)
   path[0]=A;path[-1]=B;centers.append(path);states.append(tube(path,radii))
  assert np.max(np.abs(states[4]-states[0]))<1e-6
  anchor_error=max(anchor_error,float(np.max(np.abs(np.array(centers)[:,[0,-1]]-np.array([A,B])))))
  surface_delta=max(surface_delta,float(np.max(np.linalg.norm(centers[1]-centers[0],axis=1))))
  off=e+len(new_v);base_v=states[0];ds=[v-base_v for v in states[1:4]];phase=float(rng.random());speed=1 if (j+k)%3 else 2
  for v in range(len(base_v)):new_v.append((*base_v[v],float(u[v//sides]),phase,float(speed),float(role),*ds[0][v],*ds[1][v],*ds[2][v]))
  for v in range(N-1):
   for w in range(sides):
    a0=off+v*sides+w;b0=off+v*sides+(w+1)%sides;new_i.extend((a0,b0+sides,b0,a0,a0+sides,b0+sides))
  added.append({'group':j,'role':role,'start':A.tolist(),'end':B.tolist(),'motion_cycle_s':10})
assert anchor_error<1e-6 and surface_delta>.05
extra_v=np.array(new_v,dtype='<f4');extra_i=np.array(new_i,dtype='<u4');dest=out/'MoonGeometry.bytes'
# Preserve original rock and original energy bytes in exact order. Append new actual vertices/indices; only selected right horizontal
# V7 energy centre-lines change; all other existing V7 energy remains exact.
with dest.open('wb') as fp:
 fp.write(b'S17M'+struct.pack('<6I',1,n,s,f,e+len(extra_v),i+len(extra_i)));fp.write(b[28:eo]);fp.write(old_e.tobytes());fp.write(extra_v.tobytes());fp.write(old_i.tobytes());fp.write(extra_i.tobytes())
m.update({'base_0103_geometry_sha256':m['geometry_sha256'],'geometry_sha256':hashlib.sha256(dest.read_bytes()).hexdigest(),'geometry_bytes':dest.stat().st_size,'energy_vertices':e+len(extra_v),'energy_tris':(i+len(extra_i))//3,'orbital_shard_count':len(pivots),'orbit_sha256':hashlib.sha256(orbit.read_bytes()).hexdigest(),'orbit_bytes':orbit.stat().st_size,'orbit_cycle_seconds':150,'smoothed_right_fissure_groups':smoothed,'right_roughness_before':rough_before,'right_roughness_after':rough_after,'front_arc_bundles':len(pairs),'front_arc_strands':len(added),'front_arc_anchor_error':anchor_error,'front_arc_max_motion':surface_delta,'front_arc_witnesses':[x for x in added if x['role']==5],'draws':4})
(out/'MoonManifest.json').write_text(json.dumps(m,indent=2));print('MOON0104_EXPORT_PASS',len(pivots),'shards',int((ids>0).sum()),'orbital vertices',len(added),'front strands',len(extra_i)//3,'new triangles',anchor_error,'anchor error',surface_delta,'3D movement',dest.stat().st_size,'bytes',m['geometry_sha256'])
