"""Metric Blender parts library. Dimensions in the design functions are millimetres.
All exported positions are metres. +Z up, -Y towards the label reader, +X to their right.
"""
import bpy,bmesh,numpy as np,sys,json,random,math,os
from math import sin,cos,tan,pi,tau,atan2,sqrt,radians,exp
from mathutils import Vector as V,Matrix as M,Euler,Quaternion,noise
from contextlib import contextmanager
from materials import src,root,textures,palette
labels=json.loads((src/'labels.json').read_text())
origin=(0,0,0)
def rot(r):return Euler(tuple(radians(x) for x in r),'XYZ').to_matrix().to_4x4()
def axis(a):
    if isinstance(a,str):return {'z':origin,'x':(0,90,0),'y':(90,0,0),'-z':(180,0,0),'-x':(0,-90,0),'-y':(-90,0,0)}[a]
    return a
def linear(x):return x/12.92 if x<.04045 else ((x+.055)/1.055)**2.4
def unit(p):return V(p).normalized()
def tangent(t):
    return unit((0,0,1) if abs(t.z)<.87 else (0,1,0)).cross(t).normalized()
def arc(r,a):return (r*cos(a),r*sin(a))
def ce(x,e):return math.copysign(abs(x)**e,x)
def blend(a,b,t):return V(a).lerp(V(b),t)
def mm_unity(p):return [round(-p[0]*.001,7),round(p[2]*.001,7),round(-p[1]*.001,7)]
def rgba(hexstr):return (*[linear(int(hexstr[i:i+2],16)/255) for i in (0,2,4)],1)
def material(key):
    s=palette[key]
    m=bpy.data.materials.get(s['name'])
    if m and m.get('S17_Coating'):return m
    m=bpy.data.materials.new(s['name'])
    m.use_nodes=True;m['S17_Coating']=True
    nodes=m.node_tree.nodes;wire=m.node_tree.links.new
    shader=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    shader.location=(420,160)
    next(n for n in nodes if n.type=='OUTPUT_MATERIAL').location=(740,160)
    tint=rgba(s['tint'])
    m.diffuse_color=(*tint[:3],s['alpha'])
    def sampler(suffix,y,non=True):
        base=textures/(s['tile']+'_'+suffix)
        file=base.with_suffix('.png')
        if not file.exists():file=base.with_suffix('.jpg')
        n=nodes.new('ShaderNodeTexImage');n.location=(-820,y)
        n.image=bpy.data.images.load(str(file),check_existing=True)
        if non:n.image.colorspace_settings.name='Non-Color'
        if suffix=='Mask':n.image.alpha_mode='CHANNEL_PACKED'
        return n
    base=sampler('Base',520,False);mask=sampler('Mask',90);nor=sampler('Normal',-330)
    product=nodes.new('ShaderNodeMixRGB');product.blend_type='MULTIPLY';product.location=(-190,470)
    product.inputs[0].default_value=1;product.inputs[2].default_value=tint
    wire(base.outputs[0],product.inputs[1]);wire(product.outputs[0],shader.inputs['Base Color'])
    channel=nodes.new('ShaderNodeSeparateColor');channel.location=(-470,110)
    wire(mask.outputs[0],channel.inputs[0])
    def mathnode(op,x,y,v):
        n=nodes.new('ShaderNodeMath');n.operation=op;n.location=(x,y);n.inputs[1].default_value=v
        return n
    metal=mathnode('MULTIPLY',-120,190,s['metal'])
    wire(channel.outputs[0],metal.inputs[0]);wire(metal.outputs[0],shader.inputs['Metallic'])
    rough=mathnode('MULTIPLY_ADD',-150,-40,s['smin']-s['smax']);rough.inputs[2].default_value=1-s['smin']
    wire(mask.outputs['Alpha'],rough.inputs[0]);wire(rough.outputs[0],shader.inputs['Roughness'])
    nm=nodes.new('ShaderNodeNormalMap');nm.location=(-175,-340);nm.inputs[0].default_value=s['normal']
    wire(nor.outputs[0],nm.inputs['Color']);wire(nm.outputs[0],shader.inputs['Normal'])
    shader.inputs['IOR'].default_value=s['ior']
    if s['alpha']<1:
        shader.inputs['Transmission Weight'].default_value=1-s['alpha']*.23
        shader.inputs['Coat Weight'].default_value=.16
    if s['glow']>0:
        shader.inputs['Emission Color'].default_value=tint;shader.inputs['Emission Strength'].default_value=s['glow']
    if s['tile'] in ('Canvas','Gauze','Hide'):shader.inputs['Sheen Weight'].default_value=.13
    return m

class Part:
    def __init__(self):
        self.vertices=[];self.faces=[];self.materials=[];self.bev=[];self.uvs=[];self.smooth=[]
    def add(self,vs,fs,material,bevel,uv,smooth):
        start=len(self.vertices)
        self.vertices.extend(vs)
        for i,face in enumerate(fs):
            self.faces.append(tuple(k+start for k in face))
            self.materials.append(material if isinstance(material,str) else material[i])
            self.bev.append(bevel)
            self.uvs.append(uv[i] if uv else None)
            self.smooth.append(smooth)
    def mesh(self,name):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.vertices,[],self.faces)
        mesh.update()
        keys=list(dict.fromkeys(self.materials))
        for key in keys:mesh.materials.append(material(key))
        uv=mesh.uv_layers.new(name='Surface')
        slots={key:i for i,key in enumerate(keys)}
        for i,p in enumerate(mesh.polygons):
            key=self.materials[i]
            p.material_index=slots[key];p.use_smooth=True
            custom=self.uvs[i]
            if custom is None:
                dim=palette[key]['scale']*1000
                n=p.normal;ax=max(range(3),key=lambda j:abs(n[j]))
                # Physical tiling of adjacent panels; intentional overlap of shared trims.
                u,v=[(1,2),(0,2),(0,1)][ax]
                sign=(1 if n[ax]>=0 else -1)*(-1 if ax==1 else 1)
                custom=[(.47+self.vertices[k][u]*sign/dim,.51+self.vertices[k][v]/dim) for k in p.vertices]
            for j,coord in zip(p.loop_indices,custom):uv.data[j].uv=coord
        bm=bmesh.new();bm.from_mesh(mesh)
        bm.faces.ensure_lookup_table()
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        weights=bm.edges.layers.float.new('bevel_weight_edge')
        for e in bm.edges:
            if len(e.link_faces)!=2: raise ValueError(f'Open edge {name} {e.verts[0].co} {len(e.link_faces)}')
            f=e.link_faces[0];idx=f.index
            angle=e.calc_face_angle(0.)
            if angle>.46 and self.bev[idx]>0:
                e[weights]=self.bev[idx]/15
            e.smooth=angle<.86 or self.smooth[idx] or e[weights]>0
        bm.to_mesh(mesh);bm.free()
        mesh.update()
        return mesh

class Build:
    def __init__(self,row,low=False):
        self.low=low
        self.row=row
        self.name=row['model']
        self.parts={};self.group='Shell';self.mat=M.Identity(4)
        self.points={'GripPoint':(0,0,0)}
        self.mass=.5;self.radius=.024;self.floor=(0,0,0)
        self.fit='palm';self.hold=(0,155,8)
        self.hands=0;self.note=''
        self.rng=random.Random(self.name)
    @contextmanager
    def at(self,p=origin,r=origin,part=None,scale=None):
        mat,group=self.mat,self.group
        self.mat=mat@M.Translation(V(p))@(r if isinstance(r,M) else rot(axis(r)))
        if scale is not None:self.mat=self.mat@M.Diagonal((*scale,1.))
        if part is not None:self.group=part
        try:yield self
        finally:self.mat,self.group=mat,group
    def mark(self,key,p):self.points[key]=tuple(self.mat@V(p))
    def grip(self,p=origin,radius=24,mass=.5,hold=None,fit='palm',floor=None,hands=0):
        self.mark('GripPoint',p)
        self.radius=radius/1000;self.mass=mass;self.fit=fit
        if floor:self.floor=floor
        if hold:self.hold=hold
        self.hands=hands/1000
    def raw(self,vs,fs,m,bev=0,uv=None,smooth=False):
        group=self.group
        if group=='Shell' and isinstance(m,str) and palette[m]['alpha']<1:
            group='Liquid' if m in ('Serum','Solution','Water','Fuel') else 'Glass'
        self.parts.setdefault(group,Part()).add([tuple(self.mat@V(v)) for v in vs],fs,m,bev,uv,smooth)
    def loft(self,loops,m,b=.0,close=False,smooth=False,sideuv=None,caps=None):
        n=len(loops[0]);count=len(loops);fs=[];uv=[]
        assert all(len(v)==n for v in loops)
        for j in range(count if close else count-1):
            t=(j+1)%count
            for i in range(n):
                u=(i+1)%n
                fs.append((j*n+i,j*n+u,t*n+u,t*n+i))
                uv.append(sideuv(j,i) if sideuv else None)
        if not close:
            last=(count-1)*n
            fs.extend([tuple(reversed(range(n))),tuple(range(last,last+n))])
            uv.extend([None,None] if caps is None else caps)
        self.raw([v for loop in loops for v in loop],fs,m,b,uv,smooth)
    def prism(self,poly,z0,z1,m,b=.3,smooth=False):
        self.loft([[(x,y,z) for x,y in poly] for z in (z0,z1)],m,b,smooth=smooth)
    def panel(self,poly,depth,m,b=.4,y=0):
        with self.at((0,y,0),(90,0,0)):self.prism(poly,-depth/2,depth/2,m,b)
    def plate(self,p,size,m,b=1.0,r=origin,rad=0):
        x,y,z=[a/2 for a in size]
        with self.at(p,r):
            self.prism(rounded(x*2,y*2,rad) if rad else [(-x,-y),(x,-y),(x,y),(-x,y)],-z,z,m,min(b,x*.94,y*.94,z*.94))
    def turned(self,p,profile,m,axis='z',n=48,b=0.15,loop=False,phase=0,smooth=False):
        if self.low and n>10:n=max(9,n//3)
        with self.at(p,axis):
            loops=[[(rad*cos(phase+i*tau/n),rad*sin(phase+i*tau/n),z) for i in range(n)] for rad,z in profile]
            denom=palette[m]['scale']*1000
            # Keep straight walls seamless and caps planar, including recessed shoulders.
            def mapped(j,i):
                r,z=profile[j];rr,zz=profile[(j+1)%len(profile)]
                if abs(zz-z)<abs(rr-r)*.7 or n<10:return None
                scale=max(.22,round((r+rr)*pi/denom,1))
                u=i/n*scale;v=(i+1)/n*scale
                return [(u,z/denom+.34),(v,z/denom+.34),(v,zz/denom+.34),(u,zz/denom+.34)]
            self.loft(loops,m,b,loop,smooth,sideuv=mapped)
    def drum(self,p,r,h,m,axis='z',b=.25,n=40,r2=None):
        self.turned(p,[(r,-h/2),(r if r2 is None else r2,h/2)],m,axis,n,min(b,r*.38,h*.44))
    def tube(self,p,outer,inner,h,m,axis='z',b=.26,n=48):
        assert outer>inner>0
        self.turned(p,[(outer,-h/2),(outer,h/2),(inner,h/2),(inner,-h/2)],m,axis,n,min(b,(outer-inner)*.43,h*.44),True)
    def rod(self,a,b,r,m,n=16,bev=.16,r2=None):
        av,bv=V(a),V(b);z=bv-av
        with self.at((av+bv)/2,z.to_track_quat('Z','Y').to_matrix().to_4x4()):
            self.drum(origin,r,z.length,m,b=bev,n=n,r2=r2)
    def ring(self,p,r,wire,m,axis='z',n=48,k=10,oval=1):
        if self.low:k=max(4,k//2)
        self.turned(p,[(r+wire*cos(tau*i/k),wire*oval*sin(tau*i/k)) for i in range(k)],m,axis,n,0,True,smooth=True)
    def stroke(self,points,r,m,n=10,loop=False,flat=1.):
        if self.low:n=max(4,n//2)
        pts=[V(p) for p in points];last=len(pts)-1
        axes=[]
        for i,p in enumerate(pts):
            prev=pts[(i-1)%len(pts)] if loop or i>0 else p
            nxt=pts[(i+1)%len(pts)] if loop or i<last else p
            axes.append(((nxt-p).normalized()+(p-prev).normalized()).normalized())
        x=tangent(axes[0]);loops=[]
        for j,(p,axis) in enumerate(zip(pts,axes)):
            x=(x-axis*x.dot(axis)).normalized()
            if x.length<.5:x=tangent(axis)
            y=axis.cross(x)
            radius=r if isinstance(r,(int,float)) else r[j]
            loops.append([p+radius*(cos(i*tau/n)*x+flat*sin(i*tau/n)*y) for i in range(n)])
        self.loft(loops,m,0,loop,True)
    def spiral(self,p,r,wire,h,turns,m,axis='z',n=20,k=7):
        with self.at(p,axis):
            count=round((max(10,n//2) if self.low else n)*turns)
            self.stroke([(*arc(r,tau*turns*i/count),h*(i/count-.5)) for i in range(count+1)],wire,m,k)
    def ball(self,p,radii,m,n=24,h=15,r=origin,deform=None,expo=1):
        if self.low:n,h=max(7,n//2),max(4,h//2)
        with self.at(p,r):
            loops=[]
            for j in range(h+1):
                phi=(j/h-.5)*(pi-.08)
                ring=[]
                for i in range(n):
                    a=i*tau/n
                    point=V((ce(cos(a)*cos(phi),expo)*radii[0],ce(sin(a)*cos(phi),expo)*radii[1],ce(sin(phi),expo)*radii[2]))
                    ring.append(deform(point,a,phi) if deform else point)
                loops.append(ring)
            self.loft(loops,m,smooth=True)
    def sticker(self,key,p,w,h,r=origin,t=.09,rad=0):
        m,u,v,sx,sy=labels[key]
        with self.at(p,r):
            outline=rounded(w,h,min(w,h)*.034 if not rad else rad,4)
            base=[(x,t/2,z) for x,z in outline];front=[(x,-t/2,z) for x,z in outline]
            mapping=[(u+sx*(.5+x/w),v+sy*(.5+z/h)) for x,z in outline]
            self.loft([base,front],m,caps=[list(reversed(mapping)),mapping])
    def band(self,key,p,r,h,width=1.83,rotation=0,n=52):
        if self.low:n=max(9,n//4)
        m,u,v,sx,sy=labels[key]
        with self.at(p,(0,0,rotation)):
            rings=[]
            for i in range(n+1):
                a=(i/n-.5)*width
                rings.append([(rr*sin(a),-rr*cos(a),z) for rr,z in [(r,-h/2),(r+.12,-h/2),(r+.12,h/2),(r,h/2)]])
            def mapping(j,i):
                us=u+j/n*sx;ue=u+(j+1)/n*sx
                if i==1:return [(us,v),(us,v+sy),(ue,v+sy),(ue,v)]
                return [(us,v),(us,v+.002),(ue,v+.002),(ue,v)]
            self.loft(rings,m,sideuv=mapping)
    def screw(self,p,r=2,m='Steel',axis='y',slot=True):
        with self.at(p,axis):
            self.turned(origin,[(r*.88,-r*.23),(r,0),(r,.22*r),(r*.72,.38*r)],m,n=16,b=.075)
            if slot and not self.low:
                self.plate((0,0,r*.39),(1.2*r,.21*r,.078*r),'Gasket',.05,(0,0,self.rng.uniform(-40,40)))
    def ribcap(self,p,r,h,m,axis='z',count=44):
        with self.at(p,axis):
            self.turned(origin,[(r*.93,-h/2),(r,-h*.43),(r,h*.34),(r*.96,h*.46),(r*.90,h*.5),(r*.78,h*.5),(r*.74,h*.45)],m,n=56,b=min(.24,h*.055))
            if self.low:return
            pts=[]
            for j in range(count):
                for f,rr in ((-.36,.99),(-.21,1.032),(.21,1.032),(.36,.99)):pts.append(arc(r*rr,tau*(j+f)/count))
            self.prism(pts,-h*.36,h*.33,m,0.07)
    def rivets(self,points,rad,m='Steel',axis='y'):
        for p in points:self.screw(p,rad,m,axis,False)
def rounded(w,d,r,k=6):
    r=min(r,w*.499,d*.499);x=w/2-r;y=d/2-r
    return [(cx+r*cos((j+i/k)*pi/2),cy+r*sin((j+i/k)*pi/2)) for j,(cx,cy) in enumerate([(x,y),(-x,y),(-x,-y),(x,-y)]) for i in range(k+1)]
def ellipse(w,d,n=36):return [(w*.5*cos(i*tau/n),d*.5*sin(i*tau/n)) for i in range(n)]
def bez(a,b,c,d,n=14):
    a,b,c,d=map(V,(a,b,c,d))
    return [(1-t)**3*a+3*t*(1-t)**2*b+3*t*t*(1-t)*c+t**3*d for t in (i/n for i in range(n+1))]
def chain(*curves):return [p for curve in curves for p in curve[:-1]]+[curves[-1][-1]]
def evenly(count):return [i*tau/count for i in range(count)]
