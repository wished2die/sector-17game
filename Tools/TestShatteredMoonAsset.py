"""CPU-only regression for Sector17's actual packed 3D moon. Python + numpy, no GPU."""
from pathlib import Path
import sys, hashlib, struct, json, math
import numpy as np
r=Path(sys.argv[1] if len(sys.argv)>1 else '.')/'Assets/Resources/Sector17/ShatteredMoon'
b=(r/'MoonGeometry.bytes').read_bytes();m=json.loads((r/'MoonManifest.json').read_text())
assert b[:4]==b'S17M';version,n,s,f,e,i=struct.unpack_from('<6I',b,4)
assert version==1 and len(b)==28+32*n+4*(s+f)+64*e+4*i
assert hashlib.sha256(b).hexdigest()==m['geometry_sha256']
points=np.frombuffer(b,dtype='<f4',count=8*n,offset=28).reshape(n,8)
rock=np.frombuffer(b,dtype='<u4',count=s+f,offset=28+32*n).reshape(-1,3)
energy=np.frombuffer(b,dtype='<f4',count=e*16,offset=28+32*n+4*(s+f)).reshape(e,16)
triangles=np.frombuffer(b,dtype='<u4',count=i,offset=28+32*n+4*(s+f)+64*e).reshape(-1,3)
assert (n,e,s//3,f//3,i//3)==tuple(m[k] for k in ('rock_vertices','energy_vertices','lunar_surface_tris','fracture_rubble_tris','energy_tris'))
assert rock.max()<n and triangles.max()<e and np.isfinite(points).all() and np.isfinite(energy).all()
assert np.allclose(np.linalg.norm(points[:,3:6],axis=1),1,atol=1e-4)
faces=points[rock,:3];cross=np.cross(faces[:,1]-faces[:,0],faces[:,2]-faces[:,0]);assert np.min(np.linalg.norm(cross,axis=1))>1e-8
assert np.all((energy[:,3]>=0)&(energy[:,3]<=1));assert np.all(np.isin(energy[:,5],[1,2,3]));assert np.all(np.isin(energy[:,6],np.arange(9)))
for q in range(4):
    p=energy[:,:3]+(energy[:,7+3*(q-1):10+3*(q-1)] if q else 0)
    face=p[triangles];area=np.linalg.norm(np.cross(face[:,1]-face[:,0],face[:,2]-face[:,0]),axis=1)
    assert np.isfinite(p).all() and np.linalg.norm(p,axis=1).max()<8 and np.min(area)>1e-9
    print('PLASMA pose',q,'faces',len(triangles),'max_radius',np.linalg.norm(p,axis=1).max(),'zero_area',int((area<1e-9).sum()))
u=energy[:,3];phase=energy[:,4];speed=energy[:,5]
def light(t):
    a=u-t*speed+phase;w=.5+.5*np.cos(a*2*math.pi);return w**3.2
assert np.max(np.abs(light(1)-light(0)))<1e-5 and np.max(np.abs(light(.25)-light(0)))>.4
# 0.104 independent packed mappings and static direction.
if (r/'MoonOrbits.bytes').exists():
    orb=(r/'MoonOrbits.bytes').read_bytes();assert orb[:4]==b'S17O'
    ov,vn,groups=struct.unpack_from('<3I',orb,4);assert ov==1 and vn==n and groups==m['orbital_shard_count']==81
    assert len(orb)==16+groups*12+n and hashlib.sha256(orb).hexdigest()==m['orbit_sha256']
    pivots=np.frombuffer(orb,dtype='<f4',count=groups*3,offset=16).reshape(groups,3)
    ids=np.frombuffer(orb,dtype='u1',count=n,offset=16+groups*12)
    assert ids.max()==groups and ids.min()==0 and np.isfinite(pivots).all()
    assert np.all(ids[rock[:s//3]]==0), 'main lunar exterior must never orbit'
    assert (ids>0).sum()>10000 and m['front_arc_anchor_error']<1e-6 and m['front_arc_strands']>=70
    assert m['right_roughness_after'] < m['right_roughness_before']*.20
    assert m['front_arc_max_motion']>.05
    print('ORBIT_IDS_PASS',groups,'moving vertices',int((ids>0).sum()),'fixed exterior',s//3,'front arcs',m['front_arc_strands'],'right sawtooth smoothing',m['right_roughness_after']/m['right_roughness_before'])
    distance=m.get('visual_0105',{}).get('distance',13.6)
    if 'visual_0105' in m:
        assert m['orbit_cycle_seconds']==1500 and m['visual_0105']['orbit_slowdown']==10
        assert 33.5<math.degrees(2*math.atan(4.65/distance))<35.5
        assert m['visual_0105']['night_energy_gain']<.82 and m['visual_0105']['night_stone_display_gain']<3.8
        # All geometry and IDs must remain the exact approved 0.104 data.
        assert m['geometry_sha256']=='d13d32fec271489f4b4bb5f5c0dab8f5529a4425f6ec1bdfb8751d563a77c9b7'
        assert m['orbit_sha256']=='edd4d16d1b339d4d16344e8be7f478c7aee6abfe98c60d33aa084fc845075562'
        assert m['visual_0105']['fixed_altitude_degrees']==27 and m['visual_0105']['outer_shape_cycle_seconds']==90
        groups=np.r_[0,np.flatnonzero(np.diff(energy[:,3])<-.5)+1,e];g=energy[groups[:-1]]
        external=g[np.isin(g[:,6],[5,6,8])];frac=lambda v:v-np.floor(v)
        life=frac(external[:,4]*7.179+external[:,6]*.137)<.42
        assert int(life.sum())==m['visual_0105']['lifecycle_strands']==59 and int((~life).sum())==m['visual_0105']['continuous_outer_strands']==93
        def smooth(a,b,x):
            v=np.clip((x-a)/(b-a),0,1);return v*v*(3-2*v)
        lifeU=np.linspace(0,1,1001)
        def envelope(phase):
            reveal=smooth(.022,.52,phase);release=smooth(.69,.975,phase)
            head=1-smooth(reveal-.052,reveal+.052,lifeU);tail=smooth(release-.052,release+.052,lifeU)
            return head*tail*smooth(0,.045,phase)*(1-smooth(.945,1,phase))
        areas=[float(envelope(t).mean()) for t in (0,.12,.28,.52,.65,.82,.96,1)]
        assert areas[0]==areas[-1]==0 and 0<areas[1]<areas[2]<areas[3] and areas[4]>.85 and areas[5]<areas[4] and areas[6]<areas[5]
        # All growing/erasing fronts are feathered rather than abruptly toggled.
        assert np.max(np.abs(envelope(.33)-envelope(.3305)))<.03
        print('OUTER_LIFECYCLE_PASS',int(life.sum()),'progressive',int((~life).sum()),'continuous','areas',np.round(areas,4).tolist(), '90s shape cycle')
    print('FIXED_EAST_ALTITUDE',m.get('visual_0105',{}).get('fixed_altitude_degrees',38),'Diameter',math.degrees(2*math.atan(4.65/distance)),'orbit sec',m['orbit_cycle_seconds'])
else:
    T=np.arange(1441)/1440; east=1.72*np.sin(2*math.pi*T);side=1.48*(1-np.cos(2*math.pi*T))
    direction=np.stack([east,np.ones_like(T),side],axis=1);direction/=np.linalg.norm(direction,axis=1)[:,None]
    assert direction[0,1]==1 and direction[-1,1]==1 and direction[:,1].min()>.25
print('MOON_ASSET_CPU_PASS bytes',len(b),'triangles',len(rock)+len(triangles),'role_count',len(np.unique(energy[:,6])),'zero_jump_pulse',float(np.max(np.abs(light(1)-light(0)))))
