# Sector 17 / Rust architecture kit. Original geometry, real CC0 Poly Haven maps.
# Blender 4.5 LTS, meters, visual-only, no gameplay/collider changes.
import bpy, math, json, os, hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from itertools import product, combinations

ROOT=Path(__file__).resolve().parent
TEX=ROOT/"Textures"
OUTPUT=ROOT/"ExportRelease"
OUTPUT.mkdir(exist_ok=True)
MATERIALS={
 "CrackedConcrete":2.0,"DampConcreteMoss":3.0,"CorrugatedRust":2.0,
 "WeatheredPlanks":2.0,"RustSteel":2.0,"OldBrick":2.0
}
COLORS={"CrackedConcrete":(.43,.42,.39),"DampConcreteMoss":(.29,.32,.27),"CorrugatedRust":(.33,.22,.13),
 "WeatheredPlanks":(.36,.29,.21),"RustSteel":(.21,.17,.13),"OldBrick":(.42,.27,.19)}
MATERIAL_GUIDE={}
def mat(name):
    key="MAT_AR57_"+name
    m=bpy.data.materials.get(key)
    if m: return m
    m=bpy.data.materials.new(key);m.use_nodes=True;m.diffuse_color=(*COLORS[name],1)
    n=m.node_tree.nodes;l=m.node_tree.links;n.clear()
    out=n.new("ShaderNodeOutputMaterial");bs=n.new("ShaderNodeBsdfPrincipled")
    out.location=(400,0);bs.location=(100,0);l.new(bs.outputs["BSDF"],out.inputs["Surface"])
    uv=n.new("ShaderNodeTexCoord");uv.location=(-1050,100)
    for role,space,y in [("BaseColor","sRGB",340),("Mask","Non-Color",40),("NormalDX","Non-Color",-300)]:
        path=TEX/name/(name+"_"+role+".png")
        assert path.is_file(),path
        im=bpy.data.images.load(str(path),check_existing=True);im.colorspace_settings.name=space;im["kit_relative_path"]="../Textures/"+name+"/"+path.name
        tx=n.new("ShaderNodeTexImage");tx.name=role;tx.image=im;tx.extension="REPEAT";tx.location=(-780,y)
        l.new(uv.outputs["UV"],tx.inputs["Vector"])
        if role=="BaseColor":l.new(tx.outputs["Color"],bs.inputs["Base Color"])
        elif role=="Mask":
            sep=n.new("ShaderNodeSeparateColor");sep.location=(-510,45);l.new(tx.outputs["Color"],sep.inputs[0]);l.new(sep.outputs["Red"],bs.inputs["Metallic"])
            inv=n.new("ShaderNodeMath");inv.operation="SUBTRACT";inv.inputs[0].default_value=1;inv.location=(-200,60)
            l.new(tx.outputs["Alpha"],inv.inputs[1]);l.new(inv.outputs[0],bs.inputs["Roughness"])
        else:
            sep=n.new("ShaderNodeSeparateColor");sep.location=(-530,-270);l.new(tx.outputs["Color"],sep.inputs[0])
            inv=n.new("ShaderNodeMath");inv.operation="SUBTRACT";inv.inputs[0].default_value=1;inv.location=(-300,-330);l.new(sep.outputs["Green"],inv.inputs[1])
            comb=n.new("ShaderNodeCombineColor");comb.location=(-100,-290);l.new(sep.outputs["Red"],comb.inputs["Red"]);l.new(inv.outputs[0],comb.inputs["Green"]);l.new(sep.outputs["Blue"],comb.inputs["Blue"])
            nm=n.new("ShaderNodeNormalMap");nm.inputs["Strength"].default_value=.85;nm.location=(100,-280);l.new(comb.outputs["Color"],nm.inputs["Color"]);l.new(nm.outputs["Normal"],bs.inputs["Normal"])
    m["license"]="CC0 Poly Haven";m["tile_m"]=MATERIALS[name];m["normal_source"]="DirectX, preview G inversion to Blender +Y"
    MATERIAL_GUIDE[key]={"source":name,"tile_m":MATERIALS[name],"base":name+"_BaseColor.png","mask":name+"_Mask.png","normal":name+"_NormalDX.png"}
    return m

class Batch:
 def __init__(self):self.v=[];self.faces=[];self.mi=[];self.smooth=[];self.group=0;self.vgroup=[];self.corr_samples=3.5;self.roof_step=.045
 def poly(self,pts,material,center=None,smooth=False):
    vs=[Vector(p) for p in pts]
    if center is not None and len(vs)>=3:
      norm=(vs[1]-vs[0]).cross(vs[2]-vs[0]);mid=sum(vs,Vector())/len(vs)
      if norm.dot(mid-Vector(center))<0:vs.reverse()
    k=len(self.v);self.v.extend(vs);self.vgroup.extend([self.group]*len(vs));self.faces.append(tuple(range(k,k+len(vs))));self.mi.append(material);self.smooth.append(smooth)
 def quad(self,a,b,c,d,material,center=None):self.poly([a,b,c,d],material,center)
 def box(self,p,size,m,bevel=.012,ax=(1,0,0),ay=(0,1,0),az=(0,0,1)):
    self.group+=1
    p=Vector(p);A=[Vector(ax),Vector(ay),Vector(az)];h=[max(.001,f*.5) for f in size]
    b=max(0,min(bevel,min(h)*.35)); signs=list(product([-1,1],repeat=3))
    def point(a,s):
      return p+sum((A[j]*(s[j]*(h[j] if j==a else h[j]-b)) for j in range(3)),Vector())
    if b<.0005:
      for a in range(3):
       o=[j for j in range(3) if j!=a]
       for d in (-1,1):
        ps=[]
        for u,w in [(-1,-1),(1,-1),(1,1),(-1,1)]:
         s=[0,0,0];s[a]=d;s[o[0]]=u;s[o[1]]=w;ps.append(point(a,s))
        self.poly(ps,m,p)
      return
    # True 26-faced chamfered cuboid: broad faces, twelve bevel faces, eight corner caps.
    for a in range(3):
      o=[j for j in range(3) if j!=a]
      for d in (-1,1):
       ps=[]
       for u,w in [(-1,-1),(1,-1),(1,1),(-1,1)]:
        s=[0,0,0];s[a]=d;s[o[0]]=u;s[o[1]]=w;ps.append(point(a,s))
       self.poly(ps,m,p)
    for a,bax in combinations(range(3),2):
      j=3-a-bax
      for sa,sb in product([-1,1],repeat=2):
       s1=[0,0,0];s1[a]=sa;s1[bax]=sb;s1[j]=-1
       s2=s1.copy();s2[j]=1
       self.poly([point(a,s1),point(bax,s1),point(bax,s2),point(a,s2)],m,p)
    for s in signs:self.poly([point(a,s) for a in range(3)],m,p)
 def beam(self,a,b,w,d,m,bevel=.008):
    a=Vector(a);b=Vector(b);z=b-a
    if z.length<.0001:return
    q=z.to_track_quat("Z","Y")
    self.box((a+b)*.5,(w,d,z.length),m,bevel,q@Vector((1,0,0)),q@Vector((0,1,0)),z.normalized())
 def tube(self,pts,r,m,sides=8):
    self.group+=1
    pts=[Vector(p) for p in pts];rings=[]
    for i,p in enumerate(pts):
      tangent=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
      if abs(tangent.z)<.94:ref=Vector((0,0,1))
      else:ref=Vector((1,0,0))
      x=tangent.cross(ref).normalized();y=tangent.cross(x).normalized()
      rings.append([p+r*(math.cos(k*math.tau/sides)*x+math.sin(k*math.tau/sides)*y) for k in range(sides)])
    self.poly(rings[0],m,pts[1]);self.poly(rings[-1],m,pts[-2])
    for i in range(len(rings)-1):
      c=(pts[i]+pts[i+1])*.5
      for k in range(sides):j=(k+1)%sides;self.poly([rings[i][k],rings[i][j],rings[i+1][j],rings[i+1][k]],m,c,True)
 def bolt(self,p,n,r=.024,height=.012):
    p=Vector(p);n=Vector(n).normalized()
    self.tube([p,p+n*height],r,"RustSteel",6)
 def ibeam(self,a,b,w=.24,d=.32,t=.035,m="RustSteel"):
    a=Vector(a);b=Vector(b);z=(b-a).normalized();q=z.to_track_quat("Z","Y");x=q@Vector((1,0,0));y=q@Vector((0,1,0))
    c=(a+b)*.5;h=(b-a).length
    # Single closed extruded I-profile, clipped external flange corners.
    # This removes unseen overlapping flange/web faces and retains a real I silhouette.
    self.group+=1
    profile=[(-w/2,-d/2),(w/2,-d/2),(w/2,-d/2+t),(t/2,-d/2+t),(t/2,d/2-t),(w/2,d/2-t),(w/2,d/2),(-w/2,d/2),(-w/2,d/2-t),(-t/2,d/2-t),(-t/2,-d/2+t),(-w/2,-d/2+t)]
    pp=[]
    for i,p in enumerate(profile):
      v=Vector(p)
      if i in (0,1,6,7):
        prev=Vector(profile[(i-1)%len(profile)]);nxt=Vector(profile[(i+1)%len(profile)])
        cut=min(.006,t*.25)
        pp.extend([v+(prev-v).normalized()*cut,v+(nxt-v).normalized()*cut])
      else:pp.append(v)
    lower=[a+x*p.x+y*p.y for p in pp];upper=[b+x*p.x+y*p.y for p in pp]
    self.poly(lower[::-1],m);self.poly(upper,m)
    for k in range(len(pp)):
      j=(k+1)%len(pp);self.poly([lower[k],lower[j],upper[j],upper[k]],m)
 def cable(self,a,b,sag=.20,r=.013):
    a=Vector(a);b=Vector(b);points=[]
    for i in range(13):
      t=i/12;points.append(a.lerp(b,t)-Vector((0,0,4*sag*t*(1-t))))
    self.tube(points,r,"RustSteel",8)
 def sheet(self,a,b,z0,z1,m="CorrugatedRust",thick=.032,amplitude=.033,period=.18):
    self.group+=1
    a=Vector(a);b=Vector(b);d=b-a;length=d.length
    if length<.03 or z1-z0<.04:return
    u=d.normalized();normal=Vector((-u.y,u.x,0));N=max(2,math.ceil(length/(period/self.corr_samples)))
    rings=[]
    for k in range(N+1):
      t=k/N;ctr=a+t*d+normal*(amplitude*math.cos(t*length*math.tau/period))
      rings.append([Vector((ctr.x,ctr.y,z0))-normal*thick*.5,Vector((ctr.x,ctr.y,z1))-normal*thick*.5,
                    Vector((ctr.x,ctr.y,z1))+normal*thick*.5,Vector((ctr.x,ctr.y,z0))+normal*thick*.5])
    self.poly(rings[0],m,sum(rings[1],Vector())/4);self.poly(rings[-1],m,sum(rings[-2],Vector())/4)
    for k in range(N):
      center=(sum(rings[k],Vector())+sum(rings[k+1],Vector()))/8
      for j in range(4):self.poly([rings[k][j],rings[k][(j+1)%4],rings[k+1][(j+1)%4],rings[k+1][j]],m,center)
 def roof_sheet(self,x0,x1,y0,y1,zfun,phase=0):
    # Authored corrugated, jointed metal roofing; each strip follows the pitch.
    width=x1-x0;depth=y1-y0
    def roofz(x,y):
      try:return zfun(x,y)
      except TypeError:return zfun(x)
    count=max(1,math.ceil(width/.82))
    for k in range(count):
      self.group+=1
      xa=x0+width*k/count;xb=x0+width*(k+1)/count;N=max(2,math.ceil((xb-xa)/self.roof_step))
      top=[];bottom=[]
      for i in range(N+1):
       x=xa+(xb-xa)*i/N
       rib=.029*math.cos((x+phase)*math.tau/.18)
       z0=roofz(x,y0)+rib;z1=roofz(x,y1)+rib
       top.append([Vector((x,y0,z0)),Vector((x,y1,z1))]);bottom.append([Vector((x,y0,z0-.045)),Vector((x,y1,z1-.045))])
      for i in range(N):
       a,b=top[i],top[i+1];c,d=bottom[i],bottom[i+1]
       center=(a[0]+a[1]+b[0]+b[1]+c[0]+c[1]+d[0]+d[1])/8
       self.poly([a[0],b[0],b[1],a[1]],"CorrugatedRust",center)
       self.poly([c[0],d[0],d[1],c[1]],"CorrugatedRust",center)
       for j in (0,1):self.poly([a[j],b[j],d[j],c[j]],"CorrugatedRust",center)
      for i in (0,N):
       center=(top[1 if i==0 else N-1][0]+top[1 if i==0 else N-1][1])/2
       self.poly([top[i][0],top[i][1],bottom[i][1],bottom[i][0]],"CorrugatedRust",center)
      for y in (y0+.10,y1-.10):self.bolt((xa+.05,y,roofz(xa+.05,y)+.031),(0,0,1),.024,.012)
 def mesh(self,name,parent,col):
    # Deterministic vertex-index weld for shared equal coordinates. Each island remains hard surfaced.
    # This removes duplicate joints inside individually closed authored parts without collapsing silhouettes.
    mesh=bpy.data.meshes.new(name+"_Mesh")
    table={};welded=[];indices=[]
    for v,g in zip(self.v,self.vgroup):
      key=(g,)+tuple(round(float(a),6) for a in v)
      if key not in table:table[key]=len(welded);welded.append(v)
      indices.append(table[key])
    mesh.from_pydata(welded,[],[tuple(indices[j] for j in f) for f in self.faces]);mesh.update(calc_edges=True)
    assert not mesh.validate(verbose=False,clean_customdata=False),name+" invalid evaluated geometry"
    obj=bpy.data.objects.new(name,mesh);col.objects.link(obj);obj.parent=parent
    slots=list(dict.fromkeys(self.mi))
    for m in slots:mesh.materials.append(mat(m))
    uv=mesh.uv_layers.new(name="SurfaceUV");mesh.uv_layers.active=uv
    for p,m,sm in zip(mesh.polygons,self.mi,self.smooth):
      p.material_index=slots.index(m);p.use_smooth=sm
      absn=[abs(v) for v in p.normal];axis=max(range(3),key=lambda j:absn[j]);tile=MATERIALS[m]
      for k in p.loop_indices:
       v=mesh.vertices[mesh.loops[k].vertex_index].co
       q=(v.y,v.z) if axis==0 else ((v.x,v.z) if axis==1 else (v.x,v.y))
       uv.data[k].uv=(q[0]/tile,q[1]/tile)
    mesh.calc_loop_triangles()
    assert len(mesh.polygons)==len(self.faces)
    assert all(p.area>1e-10 for p in mesh.polygons),name+" degenerate polygon"
    return obj

class Shell:
 def __init__(self,name,w,d,h):
    self.name=name;self.w=w;self.d=d;self.h=h;self.geo=Batch();self.details=Batch();self.metal=Batch();self.roof=Batch();self.openings=[];self.modules=[]
 def wall(self,a,b,z0,z1,material,holes=(),kind="concrete",thick=.22,side=-1):
    a=Vector(a);b=Vector(b);u=(b-a).normalized();normal=Vector((-u.y,u.x,0));L=(b-a).length
    xs=sorted(set([0,L]+[max(0,min(L,x)) for c,w,lo,hi in holes for x in (c-w*.5,c+w*.5)]))
    zs=sorted(set([z0,z1]+[max(z0,min(z1,z)) for c,w,lo,hi in holes for z in (lo,hi)]))
    for c,w,lo,hi in holes:
      ctr=a+u*c
      self.openings.append({"width":w,"bottom":lo,"top":hi,"wall_center":[ctr.x,ctr.y],"direction":[normal.x,normal.y],"thickness":thick})
    for left,right in zip(xs,xs[1:]):
      for low,high in zip(zs,zs[1:]):
       xm=(left+right)*.5;zm=(low+high)*.5
       if any(abs(xm-c)<w*.5-.0001 and lo+.0001<zm<hi-.0001 for c,w,lo,hi in holes):continue
       if right-left<.01 or high-low<.01:continue
       # Concrete/wood are segmented so broad planes are not featureless placeholders.
       if kind=="sheet":
        pieces=max(1,math.ceil((right-left)/1.07))
        for p in range(pieces):
         l=left+(right-left)*p/pieces;r=left+(right-left)*(p+1)/pieces
         self.geo.sheet(a+u*(l+.004),a+u*(r-.004),low,high,material)
         for y in [low+.055,high-.065]:
          # Shared panel seam receives one rivet row, not duplicate neighbouring rows.
          for t in ((l+.045,r-.045) if p==pieces-1 else (l+.045,)):
           p0=a+u*t+normal*(side*.056)
           self.metal.bolt((p0.x,p0.y,y),normal*side,.019,.012)
       elif kind=="plank":
        rows=max(1,math.ceil((high-low)/.19))
        for j in range(rows):
         lo=low+(high-low)*j/rows;hi=low+(high-low)*(j+1)/rows
         length=right-left;N=max(1,math.ceil(length/2.1))
         for k in range(N):
          l=left+length*k/N;r=left+length*(k+1)/N
          mid=a+u*((l+r)/2)
          self.geo.box((mid.x,mid.y,(lo+hi)/2),(r-l-.004,thick,hi-lo-.004),material,.007,u,normal,(0,0,1))
          for t in (l+.06,r-.06):
           pt=a+u*t+normal*(side*(thick*.5+.002));self.metal.bolt((pt.x,pt.y,(lo+hi)*.5),normal*side,.010,.008)
       else:
        pieces=max(1,math.ceil((right-left)/1.08))
        for k in range(pieces):
         l=left+(right-left)*k/pieces;r=left+(right-left)*(k+1)/pieces
         mid=a+u*((l+r)/2)
         self.geo.box((mid.x,mid.y,(low+high)/2),(r-l-.003,thick,high-low),material,.009,u,normal,(0,0,1))
         # Thin weathered panel seam, only above surface, no new obstruction.
         if k>0 and high-low>.25:
          t=a+u*l+normal*(side*(thick*.5+.002))
          self.details.box((t.x,t.y,(low+high)*.5),(.016,.006,high-low-.04),"DampConcreteMoss",.001,u,normal,(0,0,1))
    # Frame trim lies outside opening, preserving the intended clear width and height.
    for c,w,lo,hi in holes:
      for s in (-1,1):
       p=a+u*(c+s*(w*.5+.045))
       self.metal.box((p.x,p.y,(lo+hi)*.5),(.09,thick+.08,hi-lo),"RustSteel",.009,u,normal,(0,0,1))
      p=a+u*c
      if hi<z1-.01:self.metal.box((p.x,p.y,hi+.046),(w+.18,thick+.08,.09),"RustSteel",.008,u,normal,(0,0,1))
      if lo>z0+.05:self.metal.box((p.x,p.y,lo-.045),(w+.18,thick+.13,.09),"RustSteel",.008,u,normal,(0,0,1))
      for s in (-1,1):
       for z in (lo+.18,hi-.18):
        p=a+u*(c+s*(w*.5+.05))+normal*(side*(thick*.5+.05));self.metal.bolt((p.x,p.y,z),normal*side,.023,.013)
 def walls(self,w,d,z0,z1,m,front=(),back=(),left=(),right=(),kind="concrete",thick=.22,center=(0,0)):
    x,y=center;w2=w/2-thick*.5;d2=d/2-thick*.5
    self.wall((x-w2,y-d2,0),(x+w2,y-d2,0),z0,z1,m,front,kind,thick,-1)
    self.wall((x+w2,y+d2,0),(x-w2,y+d2,0),z0,z1,m,back,kind,thick,-1)
    self.wall((x-w2,y+d2,0),(x-w2,y-d2,0),z0,z1,m,left,kind,thick,-1)
    self.wall((x+w2,y-d2,0),(x+w2,y+d2,0),z0,z1,m,right,kind,thick,-1)
 def slab(self,x0,x1,y0,y1,z,thick=.16,m="CrackedConcrete"):
    if x1-x0>.01 and y1-y0>.01:self.geo.box(((x0+x1)/2,(y0+y1)/2,z-thick/2),(x1-x0,y1-y0,thick),m,.01)
 def stair(self,x0,y0,z0,x1,y1,z1,width=1.05):
    a=Vector((x0,y0,z0));b=Vector((x1,y1,z1));h=z1-z0;delta=b-a;horizontal=Vector((delta.x,delta.y,0));length=horizontal.length
    u=horizontal.normalized();n=Vector((-u.y,u.x,0));steps=max(6,math.ceil(h/.175));rise=h/steps;run=length/steps
    for k in range(steps):
     center=a+u*((k+.5)*run);z=z0+(k+1)*rise-.04
     self.metal.box((center.x,center.y,z),(run+.015,width,.08),"RustSteel",.006,u,n,(0,0,1))
     # Welded nosings and drainage, not visually flat plastic steps.
     p=center-u*(run*.5-.02)
     self.metal.box((p.x,p.y,z+.052),(.035,width,.025),"RustSteel",.004,u,n,(0,0,1))
     for i in range(3):self.metal.bolt(Vector((center.x,center.y,z+.045))+n*((i-1)*width*.28),(0,0,1),.014,.008)
    for s in (-1,1):
     p=a+n*(s*(width*.5-.06));q=b+n*(s*(width*.5-.06));p.z+=.06;q.z+=.06
     self.metal.ibeam(p-Vector((0,0,.12)),q-Vector((0,0,.12)),.12,.18,.018)
     self.metal.tube([p+Vector((0,0,.9)),q+Vector((0,0,.9))],.025,"RustSteel",10)
     for k in range(0,steps+1,4):
      t=k/steps;pt=p.lerp(q,t);self.metal.tube([pt,pt+Vector((0,0,.9))],.019,"RustSteel",8)
 def vent(self,x,y,z,w=.68,h=.38,normal=(0,-1,0)):
    n=Vector(normal);u=Vector((-n.y,n.x,0));p=Vector((x,y,z))
    self.metal.box(p,(w,.075,h),"RustSteel",.012,u,n,(0,0,1))
    for j in range(7):
     q=p+n*.053+Vector((0,0,(-.5+(j+.5)/7)*h))
     self.metal.box(q,(w*.88,.06,.018),"RustSteel",.003,u,n,(0,0,1))
    for s in (-1,1):
     for t in (-1,1):self.metal.bolt(p+n*.053+u*(s*(w*.5-.055))+Vector((0,0,t*(h*.5-.04))),n,.018,.009)
 def drains(self,x,y,h):
    pts=[(x,y,h),(x,y,h-.28),(x+.11,y,h-.43),(x+.11,y,.35),(x+.32,y,.20)]
    self.metal.tube(pts,.055,"RustSteel",12)
    for j in range(1,math.floor(h)):
     self.metal.tube([(x+.11,y,j-.025),(x+.11,y,j+.025)],.067,"RustSteel",12)
 def roof_rim(self,w,d,z,center=(0,0)):
    x,y=center
    for s in (-1,1):
      self.metal.ibeam((x-w/2+.1,y+s*(d/2-.08),z),(x+w/2-.1,y+s*(d/2-.08),z),.14,.20,.02)
      self.metal.ibeam((x+s*(w/2-.08),y-d/2+.1,z),(x+s*(w/2-.08),y+d/2-.1,z),.14,.20,.02)
 def finish(self,col,root):
    objs=[]
    for key,b in [("Shell",self.geo),("Roof",self.roof),("Steelwork",self.metal),("Details",self.details)]:
      if b.faces:objs.append(b.mesh(self.name+"_"+key,root,col))
    return objs

def raid():
    s=Shell("rt_raidbase_2floor",12,10,6.65);b=s.geo
    # Ground slab, district-appropriate reinforced concrete with real front airlock.
    s.slab(-6,6,-5,5,0,.24,"DampConcreteMoss")
    s.walls(12,10,0,3.10,"CrackedConcrete",front=[(5.89,2.2,0,2.45),(2.3,1.35,1.05,2.05),(9.4,1.35,1.05,2.05)],
      back=[(5.89,1.18,0,2.17),(2.1,1.25,1.1,2.1)],right=[(4.89,1.3,1.05,2.05)],left=[(4.89,1.4,1.05,2.0)])
    s.walls(12,10,3.10,6.17,"CorrugatedRust",front=[(2.4,1.5,4.0,5.25),(9.4,1.5,4.0,5.25)],
      back=[(2.4,1.5,4.0,5.25),(9.4,1.4,4.0,5.25)],left=[(3.2,1.4,4.0,5.25)],right=[(6.4,1.4,4.0,5.25)],kind="sheet",thick=.15)
    # Two aligned open airlock portals and side partitions, as a named optional kit socket.
    for side in (-1,1):s.wall((side*1.35,-4.88,0),(side*1.35,-2.62,0),0,2.64,"DampConcreteMoss",(), "concrete",.18)
    s.wall((-1.35,-2.62,0),(1.35,-2.62,0),0,2.64,"CrackedConcrete",[(1.35,1.4,0,2.14)],"concrete",.20)
    s.slab(-1.45,1.45,-4.9,-2.56,2.68,.14,"RustSteel")
    # Upper floor deliberately leaves the stair opening clear.
    s.slab(-5.84,3.12,-4.84,4.84,3.1,.20)
    s.slab(3.12,5.84,-4.84,-.1,3.1,.20)
    s.slab(3.12,5.84,2.95,4.84,3.1,.20)
    s.stair(4.6,-.0,0,4.6,2.95,3.10,1.12)
    for x in (-5.77,0,5.77):
     for y in (-4.74,0,4.74):
      # Center entrance and side window openings must never gain a false column.
      if (abs(x)<.01 and abs(y)>4) or (abs(x)>5 and abs(y)<.01):continue
      s.metal.ibeam((x,y,.04),(x,y,6.2),.19,.25,.026)
    for z in (3.08,6.16):
      s.roof_rim(11.9,9.9,z)
    # A weathered belt and corner trims separate the two structural levels.
    for y in (-4.99,4.99):
      s.metal.box((0,y,3.10),(11.95,.055,.15),"RustSteel",.008)
    for x in (-5.99,5.99):
      s.metal.box((x,0,3.10),(.055,9.95,.15),"RustSteel",.008)
      for y in (-4.87,4.87):
       s.metal.box((x,y,4.62),(.055,.20,3.02),"RustSteel",.009)
    # Pitched roof meeting a raised ventilation tower; real standing corrugation.
    s.roof.roof_sheet(-5.99,0,-4.99,4.99,lambda x:6.25+.34*(1-abs(x)/6))
    s.roof.roof_sheet(0,5.99,-4.99,4.99,lambda x:6.25+.34*(1-abs(x)/6))
    s.roof.tube([(0,-4.99,6.63),(0,4.99,6.63)],.046,"RustSteel",10)
    for x in (-4.8,4.8):s.vent(x,-4.89,2.55,.76,.38);s.vent(x,4.89,5.78,.52,.33,(0,1,0))
    s.drains(-5.85,-4.86,6.20);s.drains(5.85,4.86,6.20)
    for x,y in [(-4.3,2.7),(1.8,3.1)]:
      b.box((x,y,6.36),(.9,.7,.25),"RustSteel",.022)
      s.metal.tube([(x,y,6.46),(x,y,6.83),(x+.20,y,6.83)],.105,"RustSteel",12)
    s.metal.cable((-5.7,-4.78,2.77),(5.7,-4.78,2.77),.31,.016)
    s.metal.cable((-5.7,4.78,5.87),(5.7,4.78,5.87),.34,.016)
    # Roof seam clips and panel-frame rivets (visible near camera, not decorative count padding).
    for x in [-5.7+k*.45 for k in range(26)]:
     for y in (-4.77,4.77):s.metal.bolt((x,y,6.25+.34*(1-abs(x)/6)+.036),(0,0,1),.025,.011)
    s.modules=["concrete wall segments","corrugated wall modules","open airlock","stair flight with separate deck aperture","standing-seam roof","vents/drains/cables"]
    return s

def warehouse():
    s=Shell("rt_warehouse_tower",16,12,8.6)
    s.geo.corr_samples=3.0;s.roof.roof_step=.060
    s.slab(-8,8,-6,6,0,.24,"CrackedConcrete")
    s.walls(16,12,0,1.38,"OldBrick",front=[(7.89,4.10,0,1.38),(2.0,1.16,0,1.38)],back=[(9.3,1.15,0,1.38)],thick=.23)
    s.walls(16,12,1.38,4.92,"CorrugatedRust",front=[(7.89,4.10,1.38,4.08),(2.0,1.16,1.38,2.22),(12.3,1.8,3.1,4.2)],
      back=[(9.3,1.15,1.38,2.22),(3.3,1.8,3.2,4.2)],left=[(4.3,1.8,3.1,4.2)],right=[(8.7,1.8,3.1,4.2)],kind="sheet",thick=.14)
    for x in (-7.66,-3.95,0,3.95,7.66):
     for y in (-5.74,5.74):
      # Loading bay / service and window voids take precedence over a symmetric grid.
      xs=(-2.48,2.48) if y<0 and abs(x)<.01 else ((5.70,) if y<0 and x==3.95 else ((-3.10,) if y>0 and x==-3.95 else (x,)))
      for px in xs:s.metal.ibeam((px,y,.05),(px,y,4.95),.27,.33,.033)
     s.metal.ibeam((x,-5.7,4.86),(x,0,5.62),.19,.32,.022)
     s.metal.ibeam((x,0,5.62),(x,5.7,4.86),.19,.32,.022)
     for y in (-5.66,5.66):
      s.metal.ibeam((x,y,4.8),(x,0,4.8),.13,.19,.018)
     for i in range(-2,3):
      y=i*1.8;s.metal.ibeam((x,y,4.78),(x,y+1.7*math.copysign(1,-y or 1),5.58-.7*abs(y)/6),.085,.14,.012)
    s.roof.roof_sheet(-7.98,7.98,-5.98,0,lambda x,y:5.63-.133*abs(y))
    # Across central ridge create pitched roof decks in two separate y strips.
    # Upper service tower interrupts roof within its exact footprint; keep its stair void.
    s.roof.roof_sheet(-7.98,2.0,0,5.98,lambda x,y:5.63-.133*abs(y))
    s.roof.roof_sheet(2.0,7.98,0,1.65,lambda x,y:5.63-.133*abs(y))
    s.roof.roof_sheet(6.5,7.98,1.65,5.98,lambda x,y:5.63-.133*abs(y))
    # Close gable under the sloped roof with individually fitted corrugated strips.
    for x in (-7.88,7.88):
      for k in range(30):
       y0=-5.85+11.7*k/30;y1=-5.85+11.7*(k+1)/30
       top=5.63-.133*max(abs(y0),abs(y1))
       if top>4.95:s.geo.sheet((x,y0,0),(x,y1,0),4.90,top,"CorrugatedRust",.032,.03,.18)
      for y in (-5.85,5.85):s.metal.beam((x,y,4.83),(x,0,5.61),.10,.14,"RustSteel")
    for x in (-7.7,7.7):s.drains(x,-5.85,4.94)
    # Service tower at rear, rooftop stairs and clear landings.
    tw,td,cx,cy=4.5,4.3,4.25,3.8
    s.walls(tw,td,5.15,8.10,"CorrugatedRust",front=[(2.17,1.10,5.15,7.29)],back=[(2.1,1.18,6.25,7.42)],left=[(2.1,1.2,6.2,7.32)],kind="sheet",thick=.15,center=(cx,cy))
    s.slab(2.05,3.25,1.66,5.94,5.15,.18,"RustSteel")
    s.slab(3.25,6.5,4.08,5.94,5.15,.18,"RustSteel")
    s.slab(2.07,6.45,1.65,5.95,8.14,.16,"RustSteel")
    s.stair(5.85,1.95,.05,5.85,4.95,2.63,1.10)
    s.stair(4.52,4.95,2.63,4.52,1.95,5.15,1.10)
    s.slab(4.0,6.44,4.50,5.58,2.63,.18,"RustSteel")
    for x in (2.12,6.36):
     for y in (1.72,5.85):s.metal.ibeam((x,y,0),(x,y,8.2),.20,.28,.02)
    s.roof.roof_sheet(2.01,6.5,1.67,5.95,lambda x:8.24)
    s.roof_rim(4.45,4.25,8.24,(cx,cy))
    for y in (-5.64,5.64):
     for x in [-7.3+i*.63 for i in range(24)]:
      s.metal.bolt((x,y,4.8),(0,math.copysign(1,y),0),.026,.018)
    # Conduit runs and structural steel hanging on real beams, not random floating curves.
    for x in (-6.7,-3.8,1.1):
     s.metal.tube([(x,-5.65,1.6),(x,-5.65,4.15),(x,0,4.35),(x,5.65,3.85)],.028,"RustSteel",10)
    for x in (-7.2,-4,-1,2,5.2):
     s.metal.cable((x,-5.7,4.62),(x,5.7,4.62),.17,.014)
    for x in (-5.8,5.8):s.vent(x,-5.88,4.48,1.08,.46)
    # Recessed meter cabinet and open equipment channel outside the entry.
    s.details.box((-5.15,-5.86,1.58),(.76,.11,1.10),"RustSteel",.03)
    for k in range(5):s.metal.tube([(-5.45+k*.145,-5.95,2.1),(-5.45+k*.145,-5.95,3.35)],.018,"RustSteel",8)
    s.modules=["brick/concrete lower wall","open loading portal","I-beam roof/tower grid","Corrugated roof deck with tower aperture","two-flight service stairs","conduits and cables"]
    return s

def shack():
    s=Shell("rt_wood_shack",6,5,3.68)
    s.slab(-3,3,-2.5,2.5,.04,.16,"DampConcreteMoss")
    s.walls(6,5,.04,2.78,"WeatheredPlanks",front=[(2.93,1.12,.04,2.13),(4.5,1.18,1.02,1.93)],back=[(2.92,1.32,1.05,1.98)],left=[(2.42,1.10,1.02,1.88)],kind="plank",thick=.14)
    for x in (-2.85,2.85):
     for y in (-2.36,2.36):s.details.box((x,y,1.39),(.15,.16,2.76),"WeatheredPlanks",.014)
    for j in range(24):
     y=-2.43+j*.205
     s.geo.box((0,y,.085),(5.68,.20,.085),"WeatheredPlanks",.008)
     for x in (-2.58,0,2.58):s.metal.bolt((x,y,.130),(0,0,1),.012,.006)
    # Gable with timber truss and corrugated roofing, intact silhouette.
    for y in [-2.4+i*.80 for i in range(7)]:
     s.details.beam((-2.94,y,2.61),(0,y,3.48),.14,.16,"WeatheredPlanks")
     s.details.beam((0,y,3.48),(2.94,y,2.61),.14,.16,"WeatheredPlanks")
     s.details.beam((-2.85,y,2.72),(2.85,y,2.72),.11,.12,"WeatheredPlanks")
    for sgn in (-1,1):
     y=sgn*2.39
     for k in range(17):
      x=-2.88+(k+.5)*5.76/17;h=.89*(1-abs(x)/2.94)
      if h>.02:s.details.box((x,y,2.78+h/2),(.335,.11,h),"WeatheredPlanks",.009)
    s.roof.roof_sheet(-2.99,0,-2.49,2.49,lambda x:3.64-.90*abs(x)/3)
    s.roof.roof_sheet(0,2.99,-2.49,2.49,lambda x:3.64-.90*abs(x)/3)
    s.roof.tube([(0,-2.49,3.69),(0,2.49,3.69)],.035,"RustSteel",8)
    s.drains(-2.9,-2.42,2.75)
    # Vent cap, patch plates, and exterior support cleats.
    s.vent(-1.55,2.42,2.31,.55,.31,(0,1,0))
    s.details.box((1.45,1.15,2.68),(.42,.42,.17),"RustSteel",.015)
    s.metal.tube([(1.45,1.15,2.69),(1.45,1.15,3.67)],.087,"RustSteel",12)
    s.metal.tube([(1.45,1.15,3.67),(1.45,1.15,3.73)],.15,"RustSteel",12)
    s.metal.cable((-2.77,-2.4,2.47),(2.77,-2.4,2.47),.13,.012)
    s.modules=["individual timber planks","real door/window holes","timber rafters and gable","corrugated roof/drain"]
    return s

def checkpoint():
    s=Shell("rt_roadside_checkpoint",8,5,3.78)
    # Guard hut left, open covered vehicle lane right. No gate/door leaf across the lane.
    s.slab(-4,-.64,-2.5,2.5,0,.19,"DampConcreteMoss")
    s.walls(3.35,4.56,0,.87,"OldBrick",front=[(1.58,.98,0,.87)],thick=.18,center=(-2.30,0))
    s.walls(3.35,4.56,.87,2.86,"CorrugatedRust",front=[(1.58,.98,.87,2.14)],right=[(2.19,1.15,1.07,2.01)],back=[(1.55,1.05,1.07,2.01)],kind="sheet",thick=.14,center=(-2.30,0))
    # Low booth roof, canopy independently on right. Columns do not occupy the clear passage.
    s.roof.roof_sheet(-3.99,-.62,-2.49,2.49,lambda x:3.0-.12*(x+3.99)/3.37)
    for x in (-.40,3.86):
     for y in (-2.28,2.28):
      s.metal.ibeam((x,y,.08),(x,y,3.45),.23,.27,.026)
      s.geo.box((x,y,.14),(.32,.33,.28),"CrackedConcrete",.018)
    for y in (-2.28,0,2.28):s.metal.ibeam((-.4,y,3.4),(3.86,y,3.45),.17,.27,.022)
    for x in (-.40,1.72,3.86):s.metal.ibeam((x,-2.35,3.43),(x,2.35,3.50),.15,.19,.018)
    s.roof.roof_sheet(-.58,3.98,-2.48,2.48,lambda x:3.7+.05*(x/4))
    # Sign backing and light housings sit above clearance; no false collision surface.
    s.details.box((1.68,-2.35,3.16),(3.40,.12,.48),"RustSteel",.018)
    for x in (.12,3.22):
      s.details.box((x,-2.43,3.15),(.22,.15,.23),"RustSteel",.018)
      s.metal.bolt((x,-2.54,3.15),(0,-1,0),.022,.010)
    s.drains(-3.85,-2.33,2.95);s.drains(3.85,2.34,3.56)
    s.metal.cable((-.46,-2.3,3.36),(3.86,-2.3,3.36),.065,.014)
    s.metal.cable((-3.75,-2.3,2.78),(-.74,-2.3,2.78),.13,.011)
    s.vent(-3.93,.55,2.44,.45,.32,(-1,0,0))
    # Weathered window protection bars outside opening width, avoid blocking central view.
    for y in (-.33,.33):
      s.metal.tube([(-.61,y,1.04),(-.61,y,2.03)],.016,"RustSteel",8)
    s.openings.append({"name":"clear covered lane","width":3.99,"bottom":0,"top":3.02,"wall_center":[1.72,-2.28],"direction":[0,1],"thickness":.25})
    s.modules=["open checkpoint lane","guard hut door/windows","elevated canopy","I-beam supports","roof/drain/sign"]
    return s

def cleanup_scene():
    # Entire process starts from factory scene and is exclusively for this task.
    for o in list(bpy.data.objects):bpy.data.objects.remove(o,do_unlink=True)
    for c in list(bpy.data.collections):bpy.data.collections.remove(c,do_unlink=True)
    for m in list(bpy.data.meshes):
      if m.users==0:bpy.data.meshes.remove(m)
def col(name):
    c=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(c);return c
def scene_setup():
    sc=bpy.context.scene
    sc.unit_settings.system="METRIC";sc.unit_settings.scale_length=1
    sc.render.engine="CYCLES";sc.cycles.samples=10;sc.cycles.use_denoising=True
    sc.cycles.device="CPU"
    sc.render.resolution_x=1100;sc.render.resolution_y=820;sc.render.resolution_percentage=100
    sc.render.image_settings.file_format="PNG"
    sc.world.use_nodes=True;sc.world.node_tree.nodes["Background"].inputs[0].default_value=(.105,.13,.16,1)
    sc.world.node_tree.nodes["Background"].inputs[1].default_value=.48
    sc.view_settings.view_transform="AgX"
def area(name,loc,at,power,size,color,collection):
    data=bpy.data.lights.new(name,"AREA");o=bpy.data.objects.new(name,data);collection.objects.link(o)
    o.location=loc;o.rotation_euler=(Vector(at)-o.location).to_track_quat("-Z","Y").to_euler();data.energy=power;data.shape="DISK";data.size=size;data.color=color
def preview(shell,c):
    sc=bpy.context.scene;ground=Batch()
    ground.box((0,0,-.17),(shell.w*2.8,shell.d*2.8,.12),"DampConcreteMoss",.01)
    g=ground.mesh("Studio_Ground",None,c)
    size=max(shell.w,shell.d)
    area("Sky_Soft",(size*.8,-size*.7,size*1.25),(0,0,shell.h*.4),1800*size,size*1.15,(1,.88,.72),c)
    area("Cool_Fill",(-size,-size*.2,size*.65),(0,0,shell.h*.45),900*size,size*.95,(.62,.76,1),c)
    area("Rim",(size*.1,size*.8,size*.85),(0,0,shell.h*.55),1300*size,size*.7,(.92,.94,1),c)
    camd=bpy.data.cameras.new("Preview_Camera");cam=bpy.data.objects.new("Preview_Camera",camd);c.objects.link(cam);sc.camera=cam
    cam.location=(size*1.18,-size*1.42,size*.90);target=Vector((0,0,shell.h*.42));cam.rotation_euler=(target-cam.location).to_track_quat("-Z","Y").to_euler()
    camd.type="ORTHO";camd.ortho_scale=size*2.05
    sc.render.filepath=str(OUTPUT/(shell.name+"_Preview.png"));bpy.ops.render.render(write_still=True)
    # Secondary eye-level shot for checking actual open door and close material grain.
    cam.location=(size*.55,-size*.93,max(2.2,shell.h*.27))
    cam.rotation_euler=(Vector((0,0,shell.h*.32))-cam.location).to_track_quat("-Z","Y").to_euler()
    camd.ortho_scale=size*1.68;sc.render.resolution_x=980;sc.render.resolution_y=680
    sc.render.filepath=str(OUTPUT/(shell.name+"_Close.png"));bpy.ops.render.render(write_still=True)
def verify(shell,objs):
    stats=[];allbounds=[];tris=0
    for o in objs:
      me=o.data;me.calc_loop_triangles();tris+=len(me.loop_triangles)
      allbounds.extend([Vector(c) for c in o.bound_box])
      assert len(me.uv_layers)==1 and me.uv_layers[0].name=="SurfaceUV"
      assert all(math.isfinite(pt.co.x) and math.isfinite(pt.co.y) and math.isfinite(pt.co.z) for pt in me.vertices)
      stats.append({"mesh":o.name,"triangles":len(me.loop_triangles),"vertices":len(me.vertices),
          "material_slots":[m.name for m in me.materials],"uv":"SurfaceUV","degenerate_faces":sum(p.area<1e-10 for p in me.polygons)})
    low=[min(v[i] for v in allbounds) for i in range(3)];high=[max(v[i] for v in allbounds) for i in range(3)]
    bvhs=[BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons]) for o in objs]
    probes=[]
    for door in shell.openings:
      n=Vector((door["direction"][0],door["direction"][1],0));c=Vector((door["wall_center"][0],door["wall_center"][1],(door["bottom"]+door["top"])*.5))
      thickness=door["thickness"];origin=c-n*(thickness*.5+.15);distance=thickness+.30
      hits=[h for h in (bvh.ray_cast(origin,n,distance) for bvh in bvhs) if h[0] is not None]
      probes.append({"center":list(c),"clear_center_ray":not hits})
    report={"name":shell.name,"door_center_probes":probes,"footprint_m":[shell.w,shell.d],"geometry_bounds_min":low,"geometry_bounds_max":high,
      "triangles":tris,"parts":stats,"openings":shell.openings,"modules":shell.modules,"pivot":"(0,0,0) footprint base","front":"Blender -Y","gameplay_collision":"NONE. Preserve original Unity colliders, doors, quests, nav. Match exact footprint/holes before any swap."}
    return report
def hash_file(path):
    return {"file":path.name,"bytes":path.stat().st_size,"sha256":hashlib.sha256(path.read_bytes()).hexdigest()}
reports=[]
for constructor in [raid,warehouse,shack,checkpoint]:
    cleanup_scene();scene_setup()
    sh=constructor();collection=col("COL_Geo_"+sh.name)
    root=bpy.data.objects.new(sh.name,None);collection.objects.link(root);root.empty_display_type="PLAIN_AXES";root.empty_display_size=.6
    root["visual_only"]=True;root["target_engine"]="Unity HDRP Lit; use existing gameplay/collision."
    objs=sh.finish(collection,root);report=verify(sh,objs)
    print("GEOMETRY",sh.name,report["triangles"],"triangles",report["geometry_bounds_min"],report["geometry_bounds_max"],flush=True)
    # Export only the authored visual objects, source stays editable and references licensed staged maps.
    bpy.ops.object.select_all(action="DESELECT")
    for o in [root]+objs:o.select_set(True)
    bpy.context.view_layer.objects.active=root
    # Each source uses a relocatable shared kit texture folder, not an absolute machine path.
    for im in bpy.data.images:
      if "kit_relative_path" in im:im.filepath="//"+im["kit_relative_path"]
    bpy.context.preferences.filepaths.save_version=0
    blend=OUTPUT/(sh.name+".blend");bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True,relative_remap=False)
    fbx=OUTPUT/(sh.name+".fbx")
    bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={"EMPTY","MESH"},
      apply_unit_scale=True,apply_scale_options="FBX_SCALE_ALL",axis_forward="-Z",axis_up="Y",
      use_mesh_modifiers=True,mesh_smooth_type="FACE",use_tspace=True,bake_anim=False,add_leaf_bones=False,path_mode="RELATIVE")
    report["fbx"]=hash_file(fbx);report["blend"]=hash_file(blend)
    reports.append(report)
    (OUTPUT/"manifest.json").write_text(json.dumps({"author":"Sector 17 custom architecture geometry","materials":MATERIAL_GUIDE,"shells":reports},indent=2),encoding="utf-8")
    print("EXPORTED",sh.name,flush=True)
print("ARCHITECTURE KIT COMPLETE",[(r["name"],r["triangles"]) for r in reports],flush=True)
if os.environ.get("S17_ARCH_PREVIEW","1")=="1":
    from types import SimpleNamespace
    for report in reports:
      bpy.ops.wm.open_mainfile(filepath=str(OUTPUT/(report["name"]+".blend")))
      sh=SimpleNamespace(name=report["name"],w=report["footprint_m"][0],d=report["footprint_m"][1],h=report["geometry_bounds_max"][2])
      preview(sh,col("COL_Review"))
      print("RENDERED",sh.name,flush=True)
