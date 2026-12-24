"""Blender 4.5, run in a fresh background session. Design space X right, Y nose, Z up."""
import bpy,bmesh,json,sys,math,random
from math import sin,cos,pi,tau
from mathutils import Vector as V, Matrix
from pathlib import Path
root=Path(__file__).resolve().parents[2]
dest=root/'Assets/Models/Vehicles'
names='Buggy_2Mod Pickup_3Mod Sedan_Scrap Armored_RaidCar HeavyTruck_6x6 Camper_Van Muscle_Interceptor'.split()
# length, half-width, radius, axle centres, belt, roof, front/rear of glasshouse, windshield rake, seat
spec=[
(3.82,.86,.46,[1.26,-1.23],1.09,1.81,.58,-.87,.32,-.15),
(5.18,1,.455,[1.62,-1.6],1.32,2.13,.97,-.78,.35,.06),
(4.65,.91,.352,[1.41,-1.37],1.02,1.53,1.04,-1.43,.57,.04),
(5.02,1.13,.515,[1.57,-1.54],1.42,2.13,1.00,-1.79,.43,.01),
(7.84,1.21,.57,[2.65,-.99,-2.46],1.84,3.04,3.73,1.29,.24,2.6),
(5.72,1.02,.424,[1.81,-1.84],1.37,2.56,2.21,-2.78,.53,1.11),
(4.96,.98,.374,[1.52,-1.45],1.035,1.425,.82,-1.44,.52,-.13)]
S=(-1,1)
iron,black,paint,trim,red,glass,rubber,fabric,signal='Steel Frame Paint Rust Stop Glass Rubber Canvas Signal'.split()
def reset():
    global vertices,faces,slots,mats,art
    art={}
    vertices=[];faces=[];slots=[];mats=[]
def face(indices,m):
    if m not in mats:mats.append(m)
    faces.append(indices);slots.append(mats.index(m))
def loft(rows,m,loop=False):
    base=len(vertices);n=len(rows[0]);l=len(rows)
    for row in rows:vertices.extend(row)
    for j in range(l if loop else l-1):
        a=base+j*n;b=base+(j+1)%l*n
        for i in range(n):
            k=(i+1)%n;face([a+i,a+k,b+k,b+i],m)
    if not loop:
        face(list(range(base,base+n)),m);face(list(range(base+(l-1)*n,base+l*n)),m)
def box(m,p,d,a=0,axis='X'):
    mat=Matrix.Rotation(a,3,axis)
    x,y,z=[i/2 for i in d]
    loft([[V(p)+mat@V((i*x,j*y,k*z)) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]] for k in S],m)
def tube(m,a,b,r,n=10,r2=None):
    v=(V(b)-V(a)).normalized()
    u=v.orthogonal().normalized();w=v.cross(u)
    loft([[V(p)+radius*(cos(t*tau/n)*u+sin(t*tau/n)*w) for t in range(n)] for p,radius in [(a,r),(b,r2 or r)]],m)
def pipe(m,pts,r,n=10):
    for a,b in zip(pts,pts[1:]):tube(m,a,b,r,n)
def lathe(m,p,profile,n=48,axis=0):
    def point(dx,rad,a):
        x,y,z=dx,rad*cos(a),rad*sin(a)
        return V(p)+V([(x,y,z),(y,x,z),(y,z,x)][axis])
    loft([[point(x,r,t*tau/n) for x,r in profile] for t in range(n)],m,True)
def slab(m,poly,shift):
    loft([[V(v)+V(shift)*k for v in poly] for k in [0,1]],m)
def finish(name,p=(0,0,0),bevel=.006):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([(-(x-p[0]),-(y-p[1]),z-p[2]) for x,y,z in vertices],[],faces)
    for m in mats:
        key='Fleet_'+m
        mat=bpy.data.materials.get(key) or bpy.data.materials.new(key)
        mat.diffuse_color=colors.get(m,(.27,.25,.23,1))
        mesh.materials.append(mat)
    mesh.polygons.foreach_set('material_index',slots)
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    for f in bm.faces:f.smooth=True
    for e in bm.edges:e.smooth=e.calc_face_angle(0)<.85
    bm.to_mesh(mesh);bm.free()
    uv=mesh.uv_layers.new()
    for f in mesh.polygons:
        i=max(range(3),key=lambda j:abs(f.normal[j]))
        a,b=[(1,2),(0,2),(0,1)][i]
        scale=1.6 if mats[f.material_index] in (rubber,iron,fabric) else .62
        for l in f.loop_indices:
            v=mesh.vertices[mesh.loops[l].vertex_index].co
            uv.data[l].uv=art.get(mesh.loops[l].vertex_index,((v[a]+.274*v[b])*scale,(v[b]-.274*v[a])*scale))
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    o.location=(-p[0],-p[1],p[2])
    mod=o.modifiers.new('Rolled edges','BEVEL');mod.width=bevel;mod.segments=1;mod.angle_limit=2.78 if name.startswith("Wheel_") or name in ("SM_Fenders","SM_Cabin","SM_Jerrycan") else 1.62 if truck and name=="SM_Outfit" else 1.53 if name in ("SM_Engine","SM_Outfit","SM_Cockpit","SM_Lighting") else 1.72;mod.use_clamp_overlap=False;mod.harden_normals=True
    norm=o.modifiers.new('Panel normals','WEIGHTED_NORMAL');norm.keep_sharp=True
    objects.append(o);reset()
colors={black:(.044,.045,.04,1),rubber:(.024,.021,.019,1),paint:(.3,.14,.08,1),trim:(.24,.08,.04,1),glass:(.05,.12,.16,1),signal:(.95,.49,.11,1),red:(.7,.015,.006,1)}
def mix(a,b,u):return a+(b-a)*u
def clamp(x):return min(1,max(0,x))
def smooth(x):
    x=clamp(x);return x*x*(3-2*x)
def oval(w,h,r,n=4):
    r=min(r,w*.98,h*.98)
    return [(i*(w-r)+r*cos((k+j/n)*pi/2),l*(h-r)+r*sin((k+j/n)*pi/2))
        for k,(i,l) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]) for j in range(n+1)]
def panel(m,p,d,r,axis=1,n=3,tilt=0):
    a,b=[(1,2),(0,2),(0,1)][axis]
    def pt(x,y,z):
        v=V(p);v[a]+=x;v[b]+=y;v[axis]+=z+tilt*y;return v
    loft([[pt(x,y,z*d[axis]*.5) for x,y in oval(d[a]/2,d[b]/2,r,n)] for z in S],m)
def rod(m,pts,r,n=8,loop=False):
    # Transport a circular section along the centreline.
    pts=list(map(V,pts));rows=[]
    for i,p in enumerate(pts):
        d=(pts[(i+1)%len(pts)]-pts[i-1]) if loop or 0<i<len(pts)-1 else (pts[1]-p if i==0 else p-pts[i-1])
        d.normalize()
        u=d.orthogonal().normalized() if i==0 else (u-d*d.dot(u)).normalized()
        v=d.cross(u)
        rows.append([p+r*(cos(k*tau/n)*u+sin(k*tau/n)*v) for k in range(n)])
    loft(rows,m,loop)
def fillet(pts,rad=.08,n=3,closed=False):
    pts=list(map(V,pts));poly=[]
    for j,p in enumerate(pts):
        if not closed and j in [0,len(pts)-1]:poly.append(p);continue
        a,b=pts[j-1]-p,pts[(j+1)%len(pts)]-p
        a=a.normalized()*min(rad,a.length*.4);b=b.normalized()*min(rad,b.length*.4)
        poly.extend([p+a*(1-t/n)**2+b*(t/n)**2 for t in range(n+1)])
    return poly
def rail(m,pts,r,rad=.09,n=8):rod(m,fillet(pts,rad,4),r,n)
def wheel(s,y,label):
    w=(.382 if muscle and label=='R' else .349 if heavy or buggy else .305 if pickup else .263 if muscle or van else .238)
    x=s*track;p=(x,y,R)
    road=sedan or muscle or van
    n=48 if not truck else 36
    rim=.658 if muscle else .615 if sedan or van else .56 if truck else .528
    k=.979 if road else .935
    def ring(m,prof,num=n):lathe(m,p,[(s*w*u,R*r) for u,r in prof],num)
    def pt(u,r,a):return (x+s*w*u,y+R*r*cos(a),R+R*r*sin(a))
    half=[(.41,rim-.037),(.465,rim+.014),(.503,rim+.071),(.528,.792),(.518,.851),(.479,k-.035),(.402,k)]
    ring(rubber,[(-a,b) for a,b in half]+list(reversed(half)))
    ring(rubber,[(.519,.749),(.538,.757),(.538,.775),(.522,.783)])
    ring(rubber,[(-.519,.749),(-.538,.757),(-.538,.775),(-.522,.783)])
    ring(iron,[(-.419,rim),(.428,rim),(.482,rim+.01),(.49,rim-.019),(.448,rim-.041),(.18,rim-.063),(-.421,rim-.049)])
    ring(black,[(.20,rim-.041),(.227,rim-.063),(.18,.26),(.108,.286)],32)
    ring(iron if not raid else trim,[(.256,.312),(.401,.264),(.438,.151),(.325,.113),(.20,.29)],32)
    ring(iron,[(.414,rim-.055),(.437,rim-.045),(.454,rim-.069),(.417,rim-.075)])
    tube(black,pt(-.37,0,0),pt(.422,0,0),.267*R,24)
    tube(iron,pt(.398,0,0),pt(.50,0,0),R*.148,20,R*.126)
    tube(black,pt(.499,0,0),pt(.516,0,0),R*.091,16)
    bolts=10 if truck else 8 if heavy else 5 if road else 6
    for j in range(bolts):
        a=tau*j/bolts
        tube(black,pt(.34,.21,a),pt(.442,.21,a),R*.046,8)
        tube(iron,pt(.441,.21,a),pt(.495,.21,a),R*.031,6)
    count=5 if muscle else 7 if sedan else 10 if truck else 12 if raid else 8
    for j in range(count):
        a=tau*j/count
        # Pressed steel slots, or tapered cast spokes on the interceptor.
        prof=[(.24,.182),(.315,.30),(.21,rim-.093),(.215,rim-.055)]
        loft([[pt(t+u,r,a+sign*(.295 if muscle else .164 if sedan else .143)*(1.43-r)) for u,sign in [(0,-1),(.141,-1),(.141,1),(0,1)]] for t,r in prof],iron if not (raid or buggy) else trim)
    if heavy or buggy:
        for j in range(16):
            a=tau*j/16
            tube(iron,pt(.415,rim-.04,a),pt(.49,rim-.04,a),.0095,6)
    ticks=36 if road else 28 if truck else 32
    # Tread follows the tyre circumference. The blocks flare into the sidewall.
    for j in range(ticks):
        a=tau*j/ticks
        for sign in S:
            gap=.06 if road else .018
            def cleat(t,u,l,h,shear):
                c=a+t+(.058 if sign<0 else 0)
                shape=[(u,-.37),(u+.06,-.46),(l-.03,-.39),(l,.2),(l-.055,.42),(u+.014,.32)]
                loft([[pt(sign*f,rad-(max(0,f-.4)*.43),c+tau/ticks*v+f*shear*sign) for f,v in shape] for rad in (k-.013,h)],rubber)
            cleat(0,gap,.49,1,.074 if road else .168)
        if road:
            loft([[pt(u,d,a+tau/ticks*v) for u,v in [(-.05,-.4),(.05,-.37),(.05,.4),(-.05,.37)]] for d in (k-.006,.999)],rubber)
    if road:
        for sign in S:
            ring(rubber,[(sign*u,v) for u,v in [(.202,.975),(.207,1.001),(.229,1.001),(.234,.975)]])
    finish('Wheel_'+label+('R' if s>0 else 'L'),p,.0018)

def decal(p,w,h,tile,side=0):
    # 4 columns of full size gauges, 2 columns of long plates below.
    u,v,uw,vh=(tile%4/4,tile//4/4,.25,.25) if tile<8 else ((tile-8)%2/2,.50+(tile-8)//2/8,.50,.125)
    pts=[]
    for layer in (0,.002):
        for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]:
            dx,dy=[(a*w*.5,-layer),(-a*w*.5,layer),(layer,a*w*.5),(-layer,-a*w*.5)][side]
            art[len(vertices)+len(pts)]=(u+uw*(.5+.493*a),1-v-vh*(.5-.493*b))
            pts.append(V(p)+V((dx,dy,0.5*b*h)))
    loft([pts[:4],pts[4:]],'Instrument')
def frame():
    for s in S:
        box(black,(s*.51,0,R+.08),(.127,L-.18,.16))
        box(trim,(s*.51,0,R+.17),(.142,L-.25,.033))
        tube(iron,(s*.59,-H+.06,R-.04),(s*.59,H-.6,R-.04),.042,14)
    for y in ax:
        tube(black,(-track,y,R),(track,y,R),.087,16)
        tube(iron,(0,y-.16,R),(0,y+.17,R),.17,16)
        box(black,(0,y,R+.19),(1.38,.125,.095))
        for s in S:
            for j in S:
                tube(iron,(s*.41,y+j*.37,R+.03),(s*track,y,R-.065),.035)
            x=s*(track-.228)
            tube(black,(x,y,R),(x,y,R+.385),.039)
            pts=[(x+.077*cos(t*.62),y+.077*sin(t*.62),R+.025+t*.006) for t in range(55)]
            # single continuous helical spring
            loft([[(a+.013*cos(k*tau/6)*cos(t*.62),b+.013*cos(k*tau/6)*sin(t*.62),c+.013*sin(k*tau/6)) for k in range(6)] for t,(a,b,c) in enumerate(pts)],signal)
    tube(iron,(0,ax[-1],R),(0,ax[0],R),.061,16)
    tube(trim,(.59,-H+.46,R-.04),(.59,-H+1.14,R-.04),.098,24)
    tube(black,(.59,-H-.042,R-.04),(.59,-H+.08,R-.04),.045)
def sidewidth(y):
    f=clamp((abs(y)-H+.49)/.49)
    end=(.213 if sedan or van else .155 if muscle or pickup or truck else .095)*(1-(max(0,1-f*f))**.5)
    nip=.048 if sedan or muscle else .022
    return W-end-nip*(1-max(math.exp(-((y-b)/.74)**2) for b in ax))
def waist(y):
    end=clamp((y-F)/(H-F));rear=clamp((back-y)/(H+back))
    archrise=max(math.exp(-((y-a)/.68)**2) for a in ax)
    if truck:return B-.05*end
    if pickup:return B-.17*smooth(end)-.032*rear+.044*archrise
    if van:return B-.238*end-.054*end**3
    if raid:return B-.253*end+.054*archrise
    if muscle:return B+.088*archrise-.144*end**1.5-.036*rear+.079*smooth(-y)
    return B+.041*archrise-.157*end**1.8+.078*smooth(-y)-.104*rear**2
def arch(s,y):
    # Sectioned lip, rolled perimeter and inner wheel liner
    road=sedan or muscle
    outer=track+(.183 if buggy or heavy else .196 if muscle and y<0 else .166 if pickup else .141)
    clearance=.052 if road else .079
    width=.042 if road else .094
    rows=[]
    for i in range(33):
        a=-.235+i*(pi+.47)/32
        u=y+(R+clearance)*cos(a);h=sin(a)
        tip=outer+.015*h
        inset=tip-.105 if buggy or truck else min(tip-.053,sidewidth(u)-.035)
        profile=[(W-.276,0),(tip-.038,0),(tip-.013,.003),(tip,.016),(tip-.004,width*.62),(tip-.021,width*.83),(inset,width*1.23),(inset-.04,width*.91)]
        rows.append([(s*x,y+(R+clearance+rad)*cos(a),R+(R+clearance+rad)*h) for x,rad in profile])
    loft(rows,paint if road or pickup else black)
    if not road:
        for i in range(9):
            a=pi*i/8;b=y+(R+clearance+.036)*cos(a);c=R+(R+clearance+.036)*sin(a)
            tube(iron,(s*outer,b,c),(s*(outer+.026),b,c),.011,6)
    if not sedan and not muscle:box(rubber,(s*track,y-R-.151,R*.708),(.289,.025,.56*R),-.09)
def hull():
    for s in S:
        for y in ax:arch(s,y)
    if buggy:
        panel(black,(0,-.153,.519),(1.41,2.833,.104),.224,2)
        return
    road=sedan or muscle
    low=R-(.14 if road else .093)
    cut=R+(.064 if road else .10)
    ys=set()
    for i in range(43):ys.add(-H+L*i/42)
    for s in S:
        for i in [.004,.013,.03,.067,.12,.19,.28,.39]:ys.add(s*(H-i))
    for a in ax:
        for i in range(21):ys.add(a+cut*cos(pi*i/20))
        for s in S:ys.add(a+s*(cut+.022))
    stations=[]
    for y in sorted(ys):
        if abs(y)>H:continue
        if truck and y<back:continue
        if stations and abs(y-stations[-1])<.001:continue
        stations.append(y)
    if truck:stations.insert(0,back)
    for s in S:
        rows=[]
        for y in stations:
            z=low;w=sidewidth(y);b=waist(y)
            for a in ax:
                if abs(a-y)<=cut:z=max(z,R+math.sqrt(max(0,cut**2-(a-y)**2)))
            if truck:z=max(z,.734)
            if pickup and y>F:w-=.019
            if raid:z+=.023
            h=b-z
            # Rolled rocker, concave door skin, swage line, flared shoulder and hood return
            shoulder=min(.139,h*.35)
            skin=[(w-.223,z+.016),(w-.12,z),(w-.081,z+.012),(w-.054,z+.053*h),
                (w-.046,z+.13*h),(w-.031,z+.27*h),(w-.014,z+.63*h),(w-.005,b-shoulder-.034*h),
                (w,b-shoulder),(w-.003,b-shoulder*.81),(w-.016,b-shoulder*.47),
                (w-.038,b-shoulder*.209),(w-.077,b-shoulder*.069),(w-.141,b),(w-.215,b-.009)]
            rows.append([(s*x,y,v) for x,v in skin])
        loft(rows,paint)
        # Gaps between doors and seams in the pressed skin
        joins=[F-.12,seat-.529]+([back+.12] if sedan or van else [])
        if truck:joins=[1.436,3.535]
        if pickup:joins.append(back-.014)
        for y in joins:
            if y<-H+.13:continue
            base=low+.039
            for a in ax:
                if abs(y-a)<cut+.078:base=max(base,R+math.sqrt((cut+.078)**2-(a-y)**2))
            high=waist(y)
            if high<base+.055:continue
            pts=[]
            for j in range(10):
                u=j/9
                a=y+(.046 if j<2 else 0)*(1-4*u)
                x=sidewidth(a)-.045*(1-u)**2-.05*u**18
                pts.append((s*x,a,mix(base,high-.014,u)))
            rod(black,pts,.009,6)
        center=(ax[0]+ax[1])*.5
        span=ax[0]-ax[1]-2*cut-.196
        if not truck:
            panel(black,(s*(W-.074),center,low+.105),(.109,span,.139),.06,0)
            rod(iron,[(s*(W-.025),center+span*v,low+.16+abs(v)**4*.35) for v in [-.5,-.4,-.23,0,.23,.4,.5]],.016)
        if sedan or muscle or van:
            pts=[]
            for i in range(32):
                y=mix(-H+.136,H-.135,i/31)
                pts.append((s*(sidewidth(y)+.003),y,waist(y)-.131))
            rod(iron if muscle else black,pts,.015)
        for y in [seat-.281]+([back+.326] if sedan or van else []):
            z=waist(y)-.152;x=sidewidth(y)
            panel(black,(s*x,y,z),(.028,.24,.082),.039,0)
            panel(iron,(s*(x+.021),y,z+.007),(.042,.171,.025),.012,0)
    panel(black,(0,0,R+.035),(2*W-.417,L-.16,.167),.188,2)
    if not truck:
        for start,end in [(F-.02,H),(-H,back+.023)]:
            if end-start<.16 or pickup:continue
            rows=[]
            for i in range(19):
                v=i/18;y=mix(start,end,v)
                w=sidewidth(y)-.106
                roll=.073*(v if start>0 else 1-v)**12
                height=waist(y)+.012-roll
                crown=.096 if muscle or raid else .046
                top=[(x*w,y,height+crown*(1-x*x)+(.031 if abs(x)<.68 and (muscle or raid) else 0)) for x in [-1,-.971,-.90,-.76,-.699,-.642,-.599,-.36,0,.36,.599,.642,.699,.76,.9,.971,1]]
                rows.append(top+[(w,y,height-.064),(-w,y,height-.064)])
            loft(rows,paint)
    # End closures with radiused corners
    for s in S:
        z=waist(s*H)-.038
        base=low+.022
        panel(paint,(0,s*(H-.087),.5*(base+z)),(sidewidth(s*H)*2,.143,z-base),.129)
    panel(black,(0,F-.043,(B+R)/2),(1.79*W,.133,B-R),.069)
    panel(black,(0,back+.027,(B+R)/2),(1.77*W,.096,B-R),.084)
def cabin():
    if buggy:
        # Bent roll cage with swept hoops, diagonal gussets and high rear shock towers
        for s in S:
            rail(black,[(s*.592,1.723,.639),(s*.769,.753,.926),(s*.704,.206,1.739),(s*.665,-.715,1.84),(s*.717,-1.709,.706)],.054,.211,12)
            rail(paint,[(s*.70,1.784,.574),(s*.805,.612,1.051),(s*.871,-.567,.972),(s*.682,-1.618,.66)],.044,.138)
            rail(iron,[(s*.637,1.413,.547),(s*.793,.434,.521),(s*.832,-.691,.498),(s*.63,-1.32,.69)],.044)
            pipe(black,[(s*.76,.629,.984),(s*.838,-.45,.533),(s*.784,-.713,1.036),(s*.669,-.698,1.801)],.044)
            tube(trim,(s*.75,-.716,1.262),(s*.825,.319,.526),.04)
            slab(paint,[(s*.852,.617,.764),(s*.865,-.622,.81),(s*.842,-.693,.565),(s*.823,.441,.55)],(s*.022,0,0))
            tube(black,(s*.67,-.71,1.79),(-s*.771,-.71,.66),.038)
            tube(iron,(s*.711,.211,1.755),(-s*.667,-.674,1.809),.024)
            for y in [.346,-.525]:
                tube(iron,(s*.848,y,.703),(s*.89,y,.703),.019,6)
        for y,z,w in [(.626,.996,.773),(-.694,1.784,.69),(.211,1.734,.711),(-1.51,.76,.686)]:
            tube(black,(-w,y,z),(w,y,z),.045)
        panel(trim,(0,-.256,1.821),(1.282,.821,.034),.152,2)
    else:
        road=sedan or muscle
        bw=back+(.699 if sedan else .82 if muscle else .355 if raid else .132)
        fw=F-rake-(.093 if road else .019)
        peak=T-(.097 if road else .133)
        w=W-(.102 if road else .08);tw=w-(.146 if sedan else .125 if muscle else .115 if raid else .063)
        def xp(z):
            v=clamp((z-B)/(peak-B))
            return mix(w,tw,v)+.021*sin(v*pi)
        # Crown the roof both longitudinally and transversely.
        rows=[]
        for i in range(23):
            u=i/22; y=mix(bw-.051,fw+.066,u)
            c=.043*sin(pi*u);width=tw+.043*sin(pi*u)
            top=T-.036+c
            pro=[(0,top),(.42,top-.009),(.727,top-.021),(.89,top-.041),(.967,top-.064),(1,peak+.016),(1.003,peak-.018),(.92,peak-.028)]
            rows.append([(a*width,y,z) for a,z in [(-a,z) for a,z in reversed(pro[1:])]+pro])
        loft(rows,paint)
        # Wide compound-curved screen and rear glass with fitted seals.
        for end,cap,direction in [(F,fw,1),(back,bw,-1)]:
            def windshield(u,v):
                x=mix(w,tw,v)
                bow=(.118 if road else .082)*(1-u*u)
                return (u*x,mix(end,cap,v)+direction*bow*(1-.66*v),mix(B-.016,peak,v)+.026*v*(1-u*u))
            material=paint if direction<0 and (pickup or van or truck or raid) else glass
            rows=[]
            for j in range(17):
                u=j/8-1
                rows.append([windshield(u,k/4) for k in range(5)]+[V(windshield(u,k/4))+V((0,-direction*.012,0)) for k in range(4,-1,-1)])
            loft(rows,material)
            for v in [0,1]:
                rod(black,[windshield(j/8-1,v) for j in range(17)],.032)
            if direction>0:
                for s in S:
                    a=V(windshield(.485*s,.036))+V((0,.038,0))
                    b=V(windshield(.485*s-.192,.18))+V((0,.037,0))
                    tube(black,a,b,.012)
                    rod(black,[V(windshield(.485*s-.192+j*.068,.18+j*.009))+V((0,.039,0)) for j in range(-4,5)],.014)
            for s in S:
                bar=[windshield(s,t/6) for t in range(7)]
                rod(paint,bar,.056 if road else .074,12)
                rod(black,[(x*.948,y,z) for x,y,z in bar],.019)
        for s in S:
            lower=B+.025;upper=peak-.033
            post=seat-.474
            def pane(poly,mat,offset=0,seal=True):
                pts=[(s*(xp(z)+offset),y,z) for _,y,z in fillet([(0,a,b) for a,b in poly],.102,4,True)]
                slab(mat,pts,(-s*.023,0,0))
                if seal:rod(black,pts,.024,7,True)
            pane([(F,lower),(fw,upper),(bw,upper),(back,lower)],glass,-.024,False)
            # Deep C pillar, frames, inset glazing and B pillar
            if van:
                panel(paint,(s*(W-.121),.5*(post+back),.5*(B+peak)),(.19,post-back+.04,peak-B+.07),.096,0,4,-s*.035)
                pane([(post-.238,B+.291),(post-.238,upper-.147),(post-1.446,upper-.147),(post-1.446,B+.291)],'Solar',.114)
                for k in range(3):
                    panel(iron,(s*(W+.009),post-.851,upper-.253-.155*k),(.037,1.144,.032),.014,0)
                for k in range(6):
                    panel(black,(s*W,back+.611,upper-.357-k*.051),(.044,.593,.042),.018,0)
                panel(black,(s*(W+.012),-1.238,B-.085),(.022,2.911,.062),.025,0)
                panel(trim,(s*(W+.024),-1.233,B-.084),(.021,2.908,.026),.012,0)
            else:
                rearStart=post-.079
                if bw<rearStart-.217:
                    pane([(rearStart,lower),(rearStart-.048,upper),(bw+.197,upper),(back+.352,lower)],glass)
                    if sedan or muscle:
                        pane([(back+.342,lower-.031),(bw+.201,upper+.05),(bw-.031,upper+.06),(back-.052,lower-.032)],paint,.036,False)
                else:
                    pane([(post,lower-.028),(post,upper+.058),(bw,upper+.058),(back,lower-.039)],paint,.024,False)
            pane([(F-.087,lower),(fw-.06,upper),(post+.034,upper),(post+.034,lower)],glass)
            tube(black,(s*w,post,B),(s*tw,post,peak),.063)
            rod(iron if road else black,[(s*(w+.021),back,B+.009),(s*(w+.026),post,B+.007),(s*(w+.022),F,B+.003)],.025)
            rod(paint,[(s*(tw+.024),mix(bw,fw,k/12),peak+.012+.026*sin(pi*k/12)) for k in range(13)],.042)
            # The bases of the pillars meet a contoured sill
            loft([[(s*x,y,h) for x,h in [(w-.127,B-.033),(w-.124,B+.036),(w+.016,B+.041),(w+.057,B-.036),(w+.02,B-.073)]] for y in (back,post,F)],paint)
            if raid:
                for z,h in [(B+.09,.264),(T-.211,.31)]:
                    a=F-rake*clamp((z-B)/(peak-B))
                    b=back+.28*clamp((z-B)/(peak-B))
                    pane([(a+.021,z-h*.5),(a-.107,z+h*.5),(b+.072,z+h*.5),(b-.031,z-h*.5)],paint,.083,False)
                for k in range(11):
                    y=back+.313+k*.196
                    tube(black,(s*(w+.046),y,B+.186),(s*(tw+.079),y,T-.298),.02)
        if pickup or raid:
            for j in range(-6,7):
                tube(black,(j*.132,F+.177,B),(j*.112,fw+.138,peak),.016)
            for v in [0,.38,.77,1]:
                y=mix(F,fw,v)+.144;z=mix(B,peak,v)
                tube(iron,(-w,y,z),(w,y,z),.022)
                for s in S:tube(black,(s*w,y,z),(s*xp(z),y-.157,z),.026)
            if raid:
                for a,b in [(0,.36),(.687,1.03)]:
                    slab(paint,[(s*(xp(z)+.048),mix(F,fw,v)+.194,z) for s,v in [(-1,a),(1,a),(1,b),(-1,b)] for z in [mix(B,peak,v)]],(0,-.045,0))
        if truck:
            tube(black,(0,F+.102,B),(0,fw+.034,peak),.039)
    # Mirror shell, polished insert and arm
    for s in S:
        pos=F-(.327 if not buggy else .077)
        if buggy:tube(black,(s*.763,.56,.952),(s*.756,pos,1.128),.025)
        h=B+(.321 if truck else .135)
        reach=W+(.249 if truck or van else .171)
        rail(black,[(s*(W-.117),pos+.052,B+.017),(s*(W+.026),pos,B+.083),(s*reach,pos,h)],.024)
        size=(.201,.093,.37 if truck else .205 if van else .142)
        panel(black,(s*reach,pos,h),size,.052,1,5)
        panel(iron,(s*reach,pos-.049,h),(size[0]-.028,.019,size[2]-.023),.043)
def steer():
    p=V((-.4,seat+.352,B-(.081 if sedan or muscle else .042)))
    lathe(rubber,p,[(.019*cos(i*pi/5),.173+.019*sin(i*pi/5)) for i in range(10)],48,1)
    arms=[.714,-.714,1.981,-1.981] if heavy else [1.617,-1.617] if sedan or van else [0,1.786,-1.786]
    for a in arms:
        def pos(x,y,z):
            return p+V((sin(a)*z+cos(a)*x,y,-cos(a)*z+sin(a)*x))
        slab(iron,[pos(x,-.004,z) for x,z in [(-.042,.024),(-.021,.17),(.021,.17),(.042,.024)]],(0,.014,0))
        for t in [.086,.126]:tube(black,pos(0,-.007,t),pos(0,.001,t),.013,10)
    tube(black,p-V((0,.026,0)),p+V((0,.026,0)),.065,24)
    tube(iron,p-V((0,.031,0)),p-V((0,.025,0)),.047,24)
    tube(black,p-V((0,.034,0)),p-V((0,.03,0)),.039,24)
    for i in range(6):
        a=tau*i/6
        v=V((.053*cos(a),0,.053*sin(a)))+p
        tube(iron,v-V((0,.03,0)),v,.005,6)
    if sedan or van or truck or pickup:
        panel(black,p+V((0,-.018,0)),(.245,.063,.099),.047)
        panel(iron,p+V((0,-.052,0)),(.071,.011,.036),.013)
    else:
        tube(signal if buggy else trim,p-V((0,.037,0)),p-V((0,.034,0)),.028,20)
    for i,v in enumerate(vertices):vertices[i]=p+Matrix.Rotation(-.36,3,'X')@(V(v)-p)
    finish('Steering_Wheel',p,.0018)
def interior():
    road=sedan or muscle
    floor=R+.142
    z=B-(.312 if road else .386)
    for s in S:
        x=.4*s;y=seat-.035
        panel(black,(x,y+.1,(floor+z)/2),(.423,.417,max(.091,z-floor)),.087,2)
        panel(fabric,(x,y+.135,z),(.531,.517,.135),.114,2,5)
        # Bucket sections with a flared bolster on each shoulder
        pts=[]
        h=T-z-.256
        for a,w,d in [(0,.243,.104),(.21,.256,.134),(.39,.229,.077),(.64,.281,.125),(.78,.28,.126),(.97,.201,.066),(1,.159,.048)]:
            pts.append([(x+w*b,y-.072-a*.177+d*c,z+a*h) for b,c in [(-.99,-.29),(-1,.47),(-.946,.91),(-.82,1),(-.72,.862),(-.59,.48),(-.33,.331),(0,.31),(.33,.331),(.59,.48),(.72,.862),(.82,1),(.946,.91),(1,.47),(.99,-.29),(.67,-.71),(-.67,-.71)]])
        loft(pts,fabric)
        for t in S:
            rod(black,[r[3 if t<0 else 11] for r in pts],.007,6)
            tube(iron,(x+t*.074,y-.23,z+h-.09),(x+t*.074,y-.245,z+h+.112),.012,8)
            panel(black,(x+t*.23,y+.111,z+.065),(.094,.479,.106),.046,0,3)
            if buggy or raid or muscle:
                rod(signal if buggy else trim,[(x+t*.144,y-.248,z+h-.011),(x+t*.142,y-.124,z+h*.724),(x+t*.078,y+.057,z+.142),(x,y+.16,z+.084)],.026,7)
        panel(black,(x,y-.235,z+h+.078),(.285,.143,.181),.076,1,5)
        if not buggy:
            panel(black,(s*(W-.19),seat+.119,B-.236),(.098,.899,.409),.093,0)
            panel(fabric,(s*(W-.125-.135),seat+.117,B-.223),(.056,.728,.144),.064,0)
            rail(iron,[(s*(W-.241),seat+.159,B-.148),(s*(W-.328),seat+.13,B-.181),(s*(W-.308),seat-.104,B-.181)],.019)
    if sedan or raid:
        panel(fabric,(0,back+.287,z+.187),(1.389,.253,.454),.112,1)
        panel(fabric,(0,back+.455,z),(1.423,.524,.164),.147,2)
    d=seat+.572;top=B-(.015 if road else .003)
    depth=F-d+.07
    panel(black,(0,d+depth*.5,top-.152),(1.48 if buggy else 2*W-.254,depth,.287),.121,1,6)
    panel(fabric if sedan else paint if buggy or pickup or muscle else iron,(0,d-.009,top-.161),(1.397,.03,.044),.015)
    panel(black,(-.4,d-.025,top-.026),(.547,.164,.243),.109,1,6)
    panel(paint if buggy or pickup or muscle else iron if sedan or van else trim,(-.4,d-.106,top-.016),(.477,.018,.185),.083,1,6)
    for j in range(3):
        x=-.4+(j-1)*.142;r=.077 if j==1 else .054
        p=(x,d-.134,top-.012)
        lathe(iron,p,[(-.008,r),(-.006,r+.006),(.031,r+.01),(.031,r)],24,1)
        decal(p,2*r,2*r,j)
    for j in range(2):
        x=.264+j*.336
        panel(black,(x,d-.031,top-.065),(.302,.046,.104),.027)
        for a in range(4):box(iron,(x,d-.057,top-.094+.019*a),(.246,.013,.008))
    panel(black,(0,d-.024,top-.228),(.301,.128,.383),.068)
    decal((0,d-.093,top-.11),.253,.081,8)
    for j in range(4):
        x=-.091+j*.061
        tube(iron,(x,d-.126,top-.19),(x,d-.08,top-.19),.021,12)
        tube(black,(x,d-.133,top-.19),(x,d-.125,top-.19),.017,12)
    decal((0,d-.092,top-.273),.249,.063,9)
    tube(black,(-.4,d,top-.193),(-.4,seat+.359,B-(.081 if road else .042)),.048,16)
    rail(black,[(-.403,d-.134,top-.112),(-.574,d-.132,top-.066),(-.638,d-.174,top-.059)],.013)
    panel(black,(0,seat+.086,min(z,top-.42)),(.244,.693,.188),.098,2)
    z=min(z,top-.42)
    tube(rubber,(0,seat+.225,z+.091),(0,seat+.225,z+.161),.064,16,.021)
    tube(iron,(0,seat+.225,z+.16),(0,seat+.165,z+.32),.017)
    tube(black,(0,seat+.165,z+.303),(0,seat+.165,z+.349),.031,14,.044)
    if truck or van or raid:
        panel(black,(0,d-.031,top-.004),(.357,.064,.112),.029)
        for j in range(3):
            x=(j-1)*.113
            decal((x,d-.067,top-.004),.101,.101,3+j)
        for j in range(5):
            x=.155+j*.078
            panel(black,(x,d-.034,top-.217),(.067,.041,.088),.013)
            tube(signal if j==0 else iron,(x,d-.063,top-.218),(x,d-.099,top-.194),.011,8)
    if buggy or raid or pickup:
        rail(iron,[(.204,d,top-.161),(.297,d-.121,top-.132),(.61,d-.121,top-.132),(.668,d,top-.161)],.021)
    if buggy or muscle:
        for j in range(3):
            x=.036+j*.113
            tube(black,(x,d+.078,top+.035),(x,d-.035,top+.035),.062,20)
            decal((x,d-.041,top+.035),.097,.097,3+j)
    if sedan or van:
        panel(fabric,(.455,d-.021,top-.219),(.551,.053,.124),.047)
        panel(iron,(.455,d-.051,top-.192),(.112,.019,.027),.011)
    if pickup or truck or van:
        rail(black,[(.721,d,top-.219),(.701,d-.045,top-.237),(.701,d-.068,top-.379),(.641,d,top-.411)],.013)
    # Padded door cappings and a lower handbrake between the seats.
    if not buggy:
        for s in S:
            panel(fabric if sedan else black,(s*(W-.201),seat+.123,B-.079),(.152,.983,.132),.054,0)
            panel(iron,(s*(W-.29),seat+.312,B-.088),(.063,.186,.025),.012,0)
    rail(black,[(.091,seat-.149,z),(.094,seat-.061,z+.172),(.093,seat+.145,z+.202)],.021)
    tube(iron,(.093,seat+.142,z+.202),(.093,seat+.166,z+.204),.012)
    if not buggy:
        tube(black,(0,F-rake-.081,T-.109),(0,F-rake-.135,T-.187),.014)
        panel(black,(0,F-rake-.131,T-.18),(.234,.041,.092),.036)
        panel(iron,(0,F-rake-.154,T-.18),(.207,.012,.072),.026)
def front():
    road=sedan or muscle
    z=[.832,.922,.688,.924,1.281,.824,.721][names.index(current)]
    height=.279 if road else .726 if truck else .378
    w=.439 if buggy else .616 if truck else .46 if sedan or muscle else .509
    panel(black,(0,H-.037,z),(w*2,.167,height),.079)
    if not buggy:
        panel(black,(0,H-.075,z),(W*1.83,.169,.241 if road else .341),.083)
    # Curved wraparound pressings seat the optics in the wings.
    if not buggy:
        for end in S:
            shoulder=waist(end*H)
            low=R+.062
            top=shoulder-.071
            if end<0 and truck:top=1.113
            if end<0 and pickup:top=1.201
            span=W-.079
            rows=[]
            for j in range(35):
                u=j/17-1;v=abs(u)
                y=H+(.027 if end>0 else .015)-.018*v*v-.207*v**23
                h=top-.039*v**7
                profile=[(-.074,low),(-.009,low+.058),(.013,low+.131),(.014,h-.097),(.009,h-.043),(-.006,h-.017),(-.039,h),(-.192,h-.002),(-.251,low)]
                rows.append([(u*span,end*(y+d),a) for d,a in profile])
            loft(rows,paint)
            if end<0:
                panel(black,(0,-H-.043,low+.261),(1.386,.038,.071),.026)
        if sedan or van:
            for s in S:
                panel(black,(s*.716*W,H+.037,z),(.402,.056,.171),.038)
        if pickup or raid:
            for s in S:
                for i in range(-2,3):
                    x=s*W*.714+.052*i
                    tube(black,(x,H+.118,z-.123),(x,H+.118,z+.123),.008,6)
        for s in S:
            # Marker lamps along the front quarter.
            y=ax[0]+R+.174
            h=waist(y)-.196
            panel(black,(s*(sidewidth(y)-.006),y,h),(.039,.148,.061),.025,0,3)
            panel(signal,(s*(sidewidth(y)+.016),y,h),(.018,.114,.036),.017,0,3)
    else:
        # Fuel cell, straps, braided line and rear-mounted spare.
        panel(trim,(0,-1.339,.794),(1.042,.756,.358),.118,2,4)
        for s in S:
            panel(black,(s*.316,-1.339,.794),(.063,.779,.382),.064,0)
            rail(iron,[(s*.461,-1.616,.639),(s*.598,-1.398,1.075),(s*.694,-.778,.984)],.036)
            rail(black,[(s*.561,-1.894,.559),(s*.767,-1.886,.725),(s*.634,-1.618,.803)],.041)
            tube(black,(s*.658,-.715,1.765),(s*.624,-1.438,1.05),.036)
            for y in ax:
                for t in S:
                    a=y+t*.287
                    tube(iron,(s*.535,a,.665),(s*.725,a,.939),.026)
                    tube(black,(s*.739,a,.774),(s*.89,a,.96),.02)
        p=(0,-1.343,1.14)
        lathe(rubber,p,[(-.126,.21),(-.153,.325),(-.146,.382),(-.117,.431),(.118,.431),(.147,.378),(.152,.318),(.118,.212)],48,2)
        lathe(iron,p,[(-.094,.203),(.134,.234),(.132,.212),(.101,.199),(.063,.094),(.079,.027),(.028,.026),(.024,.18)],36,2)
        for j in range(32):
            a=tau*j/32
            box(rubber,(.429*cos(a),p[1]+.429*sin(a),1.14),(.049,.058,.218),a,'Z')
        for s in S:
            rail(trim,[(s*.464,-1.326,.899),(s*.426,-1.334,1.291),(0,-1.343,1.292)],.025)
        tube(iron,(0,p[1],1.19),(0,p[1],1.34),.036,6)
        for s in S:
            for j in range(3):
                x=s*(.516+j*.061)
                tube(black,(x,H+.148,z-.102),(x,H+.148,z+.104),.008,6)
    # Radiator flutes surrounded by a rolled metal reveal
    rod(iron,[(x,H+.057,z+h) for x,h in oval(w,height/2,.058)],.013,7,True)
    vertical=pickup or buggy or raid
    for i in range(-8,9) if vertical else range(-4,5):
        if vertical:box(iron,((w-.053)*i/8,H+.059,z),(.015,.033,height-.045))
        else:box(iron if truck or sedan or van else black,(0,H+.059,z+i*(height-.045)/8),(2*w-.068,.031,.023 if truck else .011))
    if not buggy:
        panel(black,(0,H+.016,z-.238),(w*1.71,.067,.111),.051)
        for t in S:box(iron,(0,H+.056,z-.238+t*.024),(w*1.59,.023,.009))
    for s in S:
        x=s*W*.724
        if buggy or pickup:
            rail(trim,[(s*.573,F,B-.041),(s*.598,H-.323,z+.179),(s*.572,H-.049,z-.186)],.042,.174)
        if sedan or van:
            panel(iron,(x,H+.041,z),(.379,.058,.157),.038)
            panel('Lamp',(x,H+.073,z),(.333,.018,.128),.03)
            for i in range(-6,7):box('Reflector',(x+i*.023,H+.088,z),(.005,.007,.117))
        else:
            for dx in ([-.106,.106] if muscle or truck else [0]):
                r=.101 if dx else .148
                q=x+dx
                tube(black,(q,H-.106,z),(q,H+.054,z),r*1.08,24)
                lathe(iron,(q,H+.066,z),[(-.036,r),(-.012,r*1.044),(.014,r),(.018,r*.91),(.01,r*.846),(-.021,r*.788)],28,1)
                tube('Lamp',(q,H+.061,z),(q,H+.084,z),r*.873,24,r*.767)
                for k in range(-3,4):
                    v=.203*k;h=r*math.sqrt(.546-v*v)
                    tube('Reflector',(q+r*v,H+.084,z-h),(q+r*v,H+.084,z+h),.0025,5)
        panel(signal,(s*(W-.127),H+.037,z-(.117 if road else .181)),(.139,.052,.044),.015)
        rear=.756 if road else R+.308
        if buggy:tube(black,(s*.504,-H+.214,R+.122),(s*.643,-H,rear),.032)
        panel(black,(s*.703*W,-H+.011,rear),(.412,.092,.158),.047)
        panel(red,(s*.723*W,-H-.042,rear),(.247,.045,.112),.031)
        panel(signal,(s*(.723*W-.174),-H-.046,rear),(.062,.04,.109),.022)
    # Wrap-around bumper irons
    for end in S:
        a=R+.043 if road else R+.081
        w=W-.011
        if buggy:
            rail(black,[(s*w,end*H,a) for s in S],.059)
        else:
            panel(black if not muscle else iron,(0,end*(H-.073),a),(2*w,.39,.166 if road else .204),.183,2,6)
            rail(iron,[(x*w,end*(H+t),a+.029) for x,t in [(-1,-.162),(-.959,.026),(-.862,.129),(.862,.129),(.959,.026),(1,-.162)]],.021,.096)
        panel(iron,(0,end*(H+.135),a),(.442,.044,.127),.017)
        decal((0,end*(H+.16),a),.42,.112,10+int(raid or truck),int(end>0))
    if pickup or buggy or raid or truck:
        a=R+.071
        rail(black,[(-.578,H+.127,a),(-.561,H+.214,z+.239),(.561,H+.214,z+.239),(.578,H+.127,a)],.039,.212,10)
        for s in S:
            rail(black,[(s*.568,H+.164,z+.174),(s*.961,H+.181,z+.139),(s*.997,H+.16,z-.158),(s*.568,H+.124,z-.158)],.027,.149)
        if pickup:
            tube(black,(-.292,H+.188,.693),(.292,H+.188,.693),.117,18)
            for i in range(-6,7):
                x=.022*i
                tube(iron,(x,H+.188,.693),(x+.013,H+.188,.693),.126,14)
            rail(signal,[(0,H+.302,.691),(0,H+.372,.626),(0,H+.367,.538),(0,H+.286,.557)],.021)
    if raid:
        for s in S:
            slab(trim,[(0,H+.684,.257),(s*1.27,H+.263,.257),(s*1.21,H+.196,.767),(0,H+.512,.767)],(0,-.091,0))
            for i in range(6):
                x=s*(.11+i*.21);y=H+.677-i*.068
                slab(black,[(x,y+.067,.213),(x,y+.067,.326),(x,y-.138,.832),(x,y-.236,.77),(x,y-.082,.21)],(s*.047,0,0))
                tube(iron,(x,y-.076,.46),(x,y,.46),.024,6)
            rail(black,[(s*.786,.43,T-.113),(s*.786,.41,T+.089),(s*.786,-1.333,T+.089),(s*.786,-1.351,T-.117)],.043)
        for k in range(5):tube(iron,(-.786,.376-k*.413,T+.089),(.786,.376-k*.413,T+.089),.024)
    if sedan or muscle:
        for s in S:
            for j in range(7):
                y=F+.17+j*.044
                panel(black,(s*.407,y,waist(y)+(.119 if muscle else .049)),(.223,.037,.036),.013,2,2)
def motor():
    y=1.27 if buggy else 1.72
    z=.97 if buggy else 1.236 if pickup else 1.121
    box(black,(0,y,z-.19),(.589,.81,.45))
    for s in S:
        box(trim,(s*.243,y,z),(.247,.801,.25),s*.456,'Y')
        box(iron,(s*.278,y,z+.124),(.227,.846,.075),s*.456,'Y')
        for i in range(3 if not muscle else 4):
            a=y-.29+.198*i
            pipe(iron,[(s*.279,a,z),(s*.465,a,z-.119),(s*.467,a-.092,z-.26),(s*.411,y-.464,z-.341)],.043)
            pipe(black,[(s*.325,a,z+.149),(s*.183,a,z+.213),(0,y,z+.128)],.015)
        tube(iron,(s*.115,y-.278,z+.169),(s*.115,y+.215,z+.169),.09,16)
    for h in [z-.179,z+.083]:
        tube(iron,(0,y+.41,h),(0,y+.49,h),.113,18)
        tube(black,(0,y+.49,h),(0,y+.524,h),.086,18)
    if muscle:
        box(black,(0,y-.084,z+.169),(.51,.562,.176))
        for i in range(-4,5):box(iron,(0,y-.09+i*.051,z+.203),(.532,.021,.129))
        for j in range(-1,2):
            tube(iron,(j*.147,y+.036,z+.318),(j*.147,y+.326,z+.318),.079,18)
            tube(black,(j*.147,y+.326,z+.318),(j*.147,y+.334,z+.318),.062,18)
        for s in S:
            for h in [.331,.429]:
                tube(iron,(s*(W+.05),.902,h),(s*(W+.05),-.911,h),.054,18)
                tube(black,(s*(W+.05),-.911,h),(s*(W+.05),-.934,h),.042,18)
def kit():
    if sedan:
        rail(black,[(-.493,H+.094,.363),(-.49,H+.194,.831),(.49,H+.194,.831),(.493,H+.094,.363)],.034,.169,10)
        rail(iron,[(-.869,H-.056,.474),(-.842,H+.17,.481),(-.681,H+.224,.509),(.681,H+.224,.509),(.842,H+.17,.481),(.869,H-.056,.474)],.026,.117)
        for s in S:
            tube(trim,(s*.317,H+.147,.352),(s*.342,H+.198,.532),.029)
            for i,coords in enumerate([[(-.863,.487),(-.783,.826),(-.556,.807),(-.511,.69),(-.539,.455)], [(-.448,.471),(-.362,.546),(.219,.543),(.319,.375),(-.432,.394)]]):
                def locate(y,h,extra=0):
                    return (s*(sidewidth(y)-.014+(h-.4)*.051+extra),y,h)
                plate=[locate(y,h) for y,h in coords]
                slab(trim,plate,(-s*.041,0,0))
                for a,b in zip(plate,plate[1:]+plate[:1]):
                    rod(iron,[V(a).lerp(V(b),j/15)+V((s*(.004+.003*(j%2)),0,.003*sin(j*4))) for j in range(16)],.009,5)
    if pickup:
        # Open engine compartment with radiused fender returns.
        for s in S:
            rows=[]
            for j in range(18):
                y=mix(F-.03,H-.035,j/17);z=waist(y)
                rows.append([(s*x,y,z+u) for x,u in [(.49,-.148),(.49,-.026),(.512,.014),(.582,.016),(sidewidth(y)-.12,.002),(sidewidth(y)-.132,-.104)]])
            loft(rows,paint)
            rail(black,[(s*.426,1.077,1.227),(s*.431,1.184,1.329),(s*.494,2.139,1.134),(s*.489,2.321,.991)],.037)
            for i in range(5):
                x=s*.367;y=1.376+i*.17
                tube(iron,(x,y,1.234),(x,y,1.39),.015,6)
            rail(rubber,[(s*.148,1.54,1.353),(s*.218,1.828,1.471),(s*.339,2.212,1.241),(s*.266,2.34,1.088)],.034,.127)
        panel(black,(0,2.343,.969),(1.046,.134,.514),.053)
        for j in range(17):
            box(iron,((j-8)*.056,2.343,1.224),(.022,.139,.028))
        tube(black,(0,1.564,1.303),(0,1.564,1.472),.211,28)
        tube(iron,(0,1.564,1.467),(0,1.564,1.503),.217,28,.182)
        tube(black,(0,1.564,1.503),(0,1.564,1.526),.023,6)
    if raid:
        for s in S:
            for i in range(8):
                y=-1.349+.277*i
                for z in [B+.105,T-.256]:
                    x=s*(W-.009-.113*(z-B)/.58)
                    tube(iron,(x-s*.06,y,z),(x+s*.048,y,z),.021,6)
            for i in range(5):
                y=1.182+.263*i
                x=s*.701
                z=waist(y)+.071
                panel(trim,(x,y,z),(.15,.309,.031),.038,2,2,-.154)
                tube(iron,(x,y,z+.004),(x,y,z+.041),.026,6)
    if pickup or truck:
        end=back-.09;start=-H+.058;y=(start+end)/2;d=end-start;z=1.06 if truck else .797
        box(trim,(0,y,z),(W*1.94,d,.099))
        for s in S:
            for i in range(3):
                box(paint,(s*(W-.048),y,z+.123+i*.158),(.085,d,.145))
            for i in range(7 if truck else 4):
                box(iron,(s*(W+.011),start+.047+(d-.094)*i/(6 if truck else 3),z+.256),(.068,.063,.544))
        for a in [start,end]:box(paint,(0,a,z+.255),(1.916*W,.066,.511))
        if truck:
            for s in S:
                tube(black,(s*.948,1.104,.794),(s*.948,1.104,3.346),.081,18)
                tube(iron,(s*.948,1.104,1.509),(s*.948,1.104,2.77),.112,18)
                box(black,(s*1.025,1.692,.931),(.343,.726,.642))
                for h in [.615,.874,1.133]:
                    box(iron,(s*1.145,1.676,h),(.262,.648,.069))
                tube(iron,(s*.916,-.23,.686),(s*.916,1.039,.686),.309,24)
                for pos in [.006,.773]:
                    lathe(black,(s*.916,pos,.686),[(-.052,.302),(.052,.302),(.052,.327),(-.052,.327)],20,1)
            box(black,(0,F-.175,T-.093),(2.38,.547,.074),-.097)
            for x in [-.63,-.315,0,.315,.63]:
                box(signal,(x,F+.109,T-.074),(.146,.063,.071))
            lathe(iron,(0,y,z+.865),[(-2.218,.08),(-2.218,.562),(-2.124,.74),(-1.912,.813),(1.912,.813),(2.124,.74),(2.218,.562),(2.218,.08)],48,1)
            tube(black,(0,start+.128,z+.865),(0,end-.128,z+.865),.168)
            for a in [-1.76,-.728,.728,1.76]:
                lathe(trim,(0,y+a,z+.865),[(-.052,.795),(-.052,.855),(.052,.855),(.052,.795)],40,1)
            tube(black,(0,y,z+1.635),(0,y,z+1.761),.31,24)
        else:
            for j in range(2):
                x=-.459+j*.876
                box(trim,(x,-1.466,1.235),(.751,.747,.67))
                for side in S:
                    box(black,(x+side*.222,-1.466,1.235),(.056,.774,.714))
                for k in range(4):box(iron,(x,-1.466+(k-1.5)*.16,1.576),(.739,.022,.028))
    if sedan:
        for s in S:
            # Brackets supporting the salvaged roof rack
            for y in [-.646,.327]:
                rail(iron,[(s*.656,y,T-.105),(s*.608,y,T+.078),(s*.465,y,T+.093)],.019)
        panel(trim,(0,-.335,T+.211),(.907,.559,.211),.087,2)
        for s in S:
            rail(black,[(s*.311,-.651,T+.076),(s*.311,-.625,T+.328),(s*.311,-.036,T+.328),(s*.311,-.007,T+.071)],.021)
    if van or sedan:
        z=T+.092;mid=-.548 if van else -.165;d=3.98 if van else 1.075
        for s in S:
            rail(black,[(s*.56,mid+d/2,T-.129),(s*.56,mid+d/2,z+.061),(s*.56,mid-d/2,z+.061),(s*.56,mid-d/2,T-.119)],.025)
        for i in range(9):tube(iron,(-.729,mid+d*(i/8-.5),z),(.729,mid+d*(i/8-.5),z),.021)
        if van:
            for k in S:
                box('Solar',(0,mid+k*.933,z+.049),(1.313,1.797,.064))
                for j in range(9):box(iron,((j-4)*.163,mid+k*.933,z+.087),(.011,1.801,.009))
                for j in range(7):box(iron,(0,mid+k*.933+(j-3)*.297,z+.088),(1.318,.013,.012))
                tube(iron,(.51+k*.228,-H-.117,.54),(.51+k*.228,-H-.117,z+.05),.027)
                tube(black,(k*.695,1.392,T-.074),(k*.841,1.221,T+.84),.011)
                for one in [.74,2.14]:tube(iron,(.51+k*.228,-H-.117,one),(.51+k*.228,-H+.134,one),.022)
            for j in range(9):tube(iron,(.28,-H-.117,.65+j*.241),(.74,-H-.117,.65+j*.241),.021)
            for i in range(4):
                x=(i-1.5)*.35
                tube(black,(x,1.368,z),(x,1.65,z),.106,16)
                tube('Lamp',(x,1.65,z),(x,1.669,z),.085,16)
    if truck:
        for s in S:
            for i in range(5):
                panel(signal if i%2 else red,(s*W,-3.546+i*.213,1.345),(.026,.193,.08),.016,0,2)
            decal((s*.82,y,1.994),.791,.202,12,2 if s>0 else 3)
        for a in [-.322,.322]:
            rail(iron,[(a,-H,.811),(a,-H-.177,.815),(a,-H-.177,2.639),(a,-3.13,2.646),(a,-3.05,2.48)],.025)
        for a in range(8):tube(iron,(-.322,-H-.176,.926+a*.232),(.322,-H-.176,.926+a*.232),.017)
    if raid or pickup or van:
        for s in S:
            n=4 if raid else 1
            for i in range(n):
                y=-.635+i*.421 if raid else -.255 if pickup else .766
                h=.592 if raid else .306
                w=.426 if raid else .667
                x=s*(W-.002+.012*(i%2));z=B-.25-h*.5
                panel(trim if i==1 or pickup else paint,(x,y,z),(.093,w,h),.055,0,3,-.03*s)
                for t in S:
                    for k in S:
                        a=y+(w*.5-.043)*k;b=z+(h*.5-.047)*t
                        tube(iron,(x,a,b),(x+s*.065,a,b),.016,6)
                if i==0:decal((x+s*.054,y,z),w*.74,w*.19,13 if van else 14,2 if s>0 else 3)
def jerrycan():
    bpy.ops.import_scene.fbx(filepath=str(dest/'Raw/metal_jerrycan_green.fbx'),use_image_search=False)
    obs=list(bpy.context.selected_objects)
    meshes=[o for o in obs if o.type=='MESH']
    src=max(meshes,key=lambda o:len(o.data.vertices))
    pts=[src.matrix_world@v.co for v in src.data.vertices]
    lo=V([min(v[i] for v in pts) for i in range(3)])
    hi=V([max(v[i] for v in pts) for i in range(3)])
    for v in pts:
        x,y,z=(v-(lo+hi)/2)*(.53/max(hi-lo))
        vertices.append((x+.4,y-2.116,z+1.23))
    for f in src.data.polygons:face(list(f.vertices),signal)
    for o in obs:bpy.data.objects.remove(o,do_unlink=True)
def build(idx,preview=False):
    global current
    current=names[idx]
    global L,W,R,ax,B,T,F,back,rake,seat,H,track,buggy,pickup,sedan,raid,truck,van,muscle,heavy,objects
    L,W,R,ax,B,T,F,back,rake,seat=spec[idx];H=L/2
    buggy,pickup,sedan,raid,truck,van,muscle=[idx==i for i in range(7)]
    heavy=raid or truck;track=W+(.063 if buggy else -.052)
    objects=[];reset()
    for s in S:
        for y,label in zip(ax,'FMR' if truck else 'FR'):wheel(s,y,label)
    steer()
    frame();finish('SM_RunningGear',bevel=.002)
    hull();finish('SM_Fenders',bevel=.006)
    cabin();finish('SM_Cabin',bevel=.003)
    interior();finish('SM_Cockpit',bevel=.002)
    front();finish('SM_Lighting',bevel=.003)
    if pickup or buggy or muscle:motor();finish('SM_Engine',bevel=.003)
    kit()
    if vertices:finish('SM_Outfit',bevel=.002)
    if pickup:
        jerrycan();finish('SM_Jerrycan',bevel=.00065)
    bpy.context.view_layer.update()
    deps=bpy.context.evaluated_depsgraph_get()
    sizes={}
    for o in objects:
        mesh=o.evaluated_get(deps).data
        mesh.calc_loop_triangles()
        sizes[o.name]=len(mesh.loop_triangles)
        bm=bmesh.new();bm.from_mesh(mesh)
        assert all(e.is_manifold for e in bm.edges),o.name
        bm.free()
        if 'Wheel' in o.name:
            for axis in range(3):
                coords=[v.co[axis] for v in mesh.vertices]
                assert abs(max(coords)+min(coords))<.00002,(o.name,axis,min(coords),max(coords))
        assert mesh.uv_layers and min(o.scale)>.999 and max(o.scale)<1.001
        assert all(math.isfinite(x) for v in mesh.vertices for x in v.co)
    total=sum(sizes.values())
    print('FLEET',idx,total,sizes,flush=True)
    if preview:return objects
    if not 35000<=total<=85000:raise ValueError((idx,total))
    if not preview:
        bpy.ops.object.select_all(action='DESELECT')
        for o in objects:o.select_set(True)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.ops.export_scene.fbx(filepath=str(dest/('Rust_'+names[idx]+'.fbx')),use_selection=True,use_mesh_modifiers=True,use_triangles=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
    for o in objects:bpy.data.objects.remove(o,do_unlink=True)
if __name__=='__main__':
    assert bpy.app.background
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for i in range(7):build(i)
