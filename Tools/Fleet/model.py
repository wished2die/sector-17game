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
    global vertices,faces,slots,mats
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
            uv.data[l].uv=((v[a]+.274*v[b])*scale,(v[b]-.274*v[a])*scale)
    o=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(o)
    o.location=(-p[0],-p[1],p[2])
    mod=o.modifiers.new('Rolled edges','BEVEL');mod.width=bevel;mod.segments=1;mod.angle_limit=.94;mod.use_clamp_overlap=False;mod.harden_normals=True
    norm=o.modifiers.new('Panel normals','WEIGHTED_NORMAL');norm.keep_sharp=True
    objects.append(o);reset()
colors={black:(.044,.045,.04,1),rubber:(.024,.021,.019,1),paint:(.3,.14,.08,1),trim:(.24,.08,.04,1),glass:(.05,.12,.16,1),signal:(.95,.49,.11,1),red:(.7,.015,.006,1)}
def wheel(s,y,label):
    w=(.38 if muscle and label=='R' else .32 if heavy or buggy else .275 if pickup or van else .235)
    x=s*track;p=(x,y,R)
    def ring(m,prof,n=40):lathe(m,p,[(s*w*u,R*r) for u,r in prof],n)
    ring(rubber,[(-.39,.53),(-.49,.62),(-.525,.76),(-.47,.90),(-.38,.954),(.38,.954),(.47,.90),(.52,.76),(.49,.62),(.39,.53)],48)
    ring(iron,[(-.44,.56),(.47,.56),(.48,.53),(.42,.49),(-.44,.49)])
    ring(black,[(.34,.50),(.28,.29),(.24,.28),(.28,.50)])
    ring(rubber,[(.5,.69),(.525,.69),(.525,.715),(.5,.71)])
    def hub(m,u,v,r,n=24):tube(m,(x+s*w*u,y,R),(x+s*w*v,y,R),r*R,n)
    hub(black,-.32,.2,.435);hub(iron,.21,.38,.32);hub(trim,.38,.5,.229);hub(black,.49,.525,.15)
    for i in range(8):
        a=tau*i/8
        for rad,size,m,off in [(.39,.064,black,.36),(.264,.031,iron,.435)]:
            yy=y+R*rad*cos(a);z=R+R*rad*sin(a)
            tube(m,(x+s*w*(off-.11),yy,z),(x+s*w*off,yy,z),size*R,6 if rad<.3 else 10)
    for i in range(30 if not truck else 26):
        a=tau*i/(30 if not truck else 26)
        for side in S:
            b=a+.036*side;d=.975*R
            box(rubber,(x+w*.226*side,y+d*cos(b),R+d*sin(b)),(.46*w,.055*R,R*(.118 if not muscle else .158)),b)
    finish('Wheel_'+label+('R' if s>0 else 'L'),p,.002)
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
def arch(s,y):
    # pressed channel hugging the tyre
    outer=W+.095;inner=W-.20
    rows=[]
    for i in range(25):
        a=-.21+i*(pi+.42)/24
        rows.append([(s*x,y+rad*cos(a),R+rad*sin(a)) for x,rad in [(inner,R+.071),(outer,R+.071),(outer,R+.139),(outer-.043,R+.158),(inner,R+.158)]])
    loft(rows,black if heavy or buggy else paint)
    for i in range(9):
        a=pi*i/8;b=y+(R+.102)*cos(a);c=R+(R+.102)*sin(a)
        tube(iron,(s*outer,b,c),(s*(outer+.014),b,c),.014,6)
    box(rubber,(s*track,y-R-.153,R*.68),(.29,.033,.53*R))
def hull():
    # longitudinal sections with real wheel cutouts on outer shells
    ends=[-H]+sorted(ax)+[H]
    sections=[]
    for a,b in zip(ends,ends[1:]):
        lo=a+(R+.102 if a in ax else 0);hi=b-(R+.102 if b in ax else 0)
        if hi>lo:sections.extend([(lo,R-.056),(hi,R-.056)])
        if b in ax:
            for j in range(1,16):
                t=pi-j*pi/16
                sections.append((b+(R+.102)*cos(t),R+(R+.102)*sin(t)))
    for s in S:
        rows=[]
        for y,z in sections:
            taper=max(0,(abs(y)-H+.4)/.4)
            w=W-.089*taper*taper
            top=B-(.12 if sedan or muscle else .045)*taper
            if (pickup or buggy) and y>F:top=1.115
            if truck and y<back:top=1.07
            if van and y>F:top-=.17*(y-F)
            if raid:top-=.14*max(0,y-F)
            top=max(z+.1,top)
            rows.append([(s*x,y,c) for x,c in [(W-.29,z),(w-.055,z),(w-.012,z+.046),(w,top-.073),(w-.035,top-.014),(w-.12,top),(W-.29,top)]])
        if not buggy and not truck:loft(rows,paint)
        for y in ax:arch(s,y)
        length=ax[0]-ax[1]-2*R-.37
        if not truck:
            box(black,(s*W,(ax[0]+ax[1])/2,R+.025),(.109,length,.119))
            tube(iron,(s*(W+.058),ax[1]+R+.16,R+.047),(s*(W+.058),ax[0]-R-.16,R+.047),.026)
    box(black,(0,0,R+.231),(2*W-.37,L-.16,.105))
    if not buggy and not pickup and not truck:
        for start,end,drop in [(F,H,.13 if not raid else .26),(-H,back,.08)]:
            if end-start<.16:continue
            rows=[]
            for j in range(9):
                f=j/8;y=start+(end-start)*f
                z=B+.016-drop*(f if start>0 else 1-f)**2
                rows.append([(u*(W-.11),y,z+dz) for u,dz in [(-1,-.101),(-1,0),(-.82,.029),(0,.049),(.82,.029),(1,0),(1,-.101)]])
            loft(rows,paint)
    if truck:box(paint,(0,(H+back)/2,(B+1.26)/2),(2*W-.11,H-back,B-1.26))
def cabin():
    fw=F-rake;bw=back+(.54 if sedan or muscle else .18 if raid else .055)
    w=W-.068;tw=w-(.135 if sedan or muscle or raid else .074)
    high=T-.073
    for s in S:
        A=(s*w,F,B);C=(s*tw,fw,high);D=(s*tw,bw,high);E=(s*w,back,B)
        pipe(black if buggy else paint,[A,C,D,E,A],.052 if not buggy else .042,12)
        if buggy:
            pipe(trim,[(s*.74,1.56,R+.14),A,E,(s*.75,-1.69,R+.19)],.043)
            pipe(black,[A,(s*w,-.49,R+.19),E,(s*w,F,R+.18),A],.038)
            tube(iron,D,(-s*w,back,B),.029)
        else:
            slab(glass,[A,C,D,E],(-s*.026,0,0))
            door=seat-.52
            if door>back+.06:
                tube(black,(s*w,door,B),(s*tw,door,high),.058)
            for y in [F-.05,door]+([back+.12] if back<door-.55 else []):
                if y<back:continue
                box(black,(s*W,y,(B+R)/2),(.013,.015,B-R-.09))
            for y in [door+.23]+([back+.32] if sedan else []):
                box(iron,(s*(W+.021),y,B-.148),(.055,.185,.037))
            if raid or van:
                end=back+.034;start=door
                if van:
                    box(paint,(s*(W-.093),(start+end)/2,B+(T-B)/2),(.18,start-end,T-B))
                    for j in range(4):box(iron,(s*W,(start+end)/2,B+.16+j*.166),(.022,start-end-.25,.019))
                else:
                    for low,h in [(B,.231),(T-.294,.252)]:
                        box(paint,(s*(W-.071),(F+back)/2-(.111 if low>B else 0),low+h*.5),(.156,F-back-(.51 if low>B else .09),h))
                    for j in range(13):
                        tube(black,(s*(W-.037),back+.155+j*.203,B+.21),(s*(W-.074),back+.155+j*.203,T-.25),.018)
        mirror=(s*(W+.175),F-.265,B+.193)
        tube(iron,(s*w,F-.178,B+.034),mirror,.021)
        box(black,mirror,(.183,.089,.256 if truck else .126),.22*s,'Z')
        box(iron,(mirror[0],mirror[1]-.041,mirror[2]),(.161,.022,.224 if truck else .106),.22*s,'Z')
        # sculpted bucket cushions, bolsters, headrests
        x=s*.399;z=B-.229
        box(fabric,(x,seat,z),(.479,.473,.119))
        box(fabric,(x,seat-.227,z+.201),(.444,.112,.44),.17)
        for i in S:
            tube(black,(x+i*.133,seat-.26,z+.32),(x+i*.133,seat-.281,z+.522),.014)
            box(black,(x+i*.206,seat-.195,z+.17),(.069,.118,.38),.17)
        box(fabric,(x,seat-.274,z+.515),(.283,.099,.149),.17)
    if not buggy:
        for i,(y,v) in enumerate([(F,fw),(back,bw)]):
            slab(paint if i and (pickup or truck or van or raid) else glass,[(-w,y,B),(w,y,B),(tw,v,high),(-tw,v,high)],(0,-.021,0))
            tube(black,(-w,y,B),(w,y,B),.026)
        for j in S:
            a=(j*.351,F+.039,B+.036);b=(j*.351-.241,F-rake*.24+.044,B+.24*(high-B))
            tube(black,a,b,.012);tube(black,(b[0]-.22,*b[1:]),(b[0]+.22,*b[1:]),.015)
        if pickup or raid:
            for j in range(-6,7):tube(black,(j*.124,F+.06,B),(j*.107,fw+.052,high),.018)
            for f in [.3,.64]:tube(iron,(-w,F-rake*f+.063,B+f*(high-B)),(w,F-rake*f+.063,B+f*(high-B)),.019)
        if raid:
            for f,h in [(0,.33),(.62,.38)]:
                slab(paint,[(s*(W-.11),F-rake*t+.087,B+t*(high-B)) for s,t in [(-1,f),(1,f),(1,f+h),(-1,f+h)]],(0,.058,0))
    for y in [fw,bw]:tube(black,(-tw,y,high),(tw,y,high),.043)
    if buggy:
        for s in S:tube(trim,(s*tw,fw,high),(-s*tw,bw,high),.028)
    else:
        loft([[(u*tw,bw+(fw-bw)*i/6,T+z+.037*sin(i*pi/6)) for u,z in [(-1,-.078),(-1,-.025),(-.74,0),(0,.021),(.74,0),(1,-.025),(1,-.078)]] for i in range(7)],paint)
    box(black,(0,seat+.577,B-.094),(W*1.72,.24,.191))
    for j in range(5):
        x=-.407+(j-2)*.112
        tube(iron,(x,seat+.451,B-.033),(x,seat+.425,B-.033),.053,18)
        tube(black,(x,seat+.423,B-.033),(x,seat+.41,B-.033),.046,18)
        box(signal,(x,seat+.405,B-.021),(.007,.009,.039),j*.75,'Y')
    tube(iron,(-.4,seat+.56,B-.129),(-.4,seat+.315,B+.031),.038)
    tube(black,(0,seat+.23,B-.32),(0,seat+.17,B-.079),.021)
    tube(trim,(0,seat+.17,B-.09),(0,seat+.17,B-.035),.041)
def steer():
    p=V((-.4,seat+.315,B+.031))
    lathe(rubber,p,[(.017*cos(i*pi/5),.178+.017*sin(i*pi/5)) for i in range(10)],40,1)
    for i in range(3):tube(iron,p,p+V((sin(i*tau/3)*.17,0,-cos(i*tau/3)*.17)),.018)
    tube(black,p-V((0,.026,0)),p+V((0,.026,0)),.05,16)
    for i,v in enumerate(vertices):vertices[i]=p+Matrix.Rotation(.36,3,'X')@(V(v)-p)
    finish('Steering_Wheel',p,.002)
def front():
    z=(1.03 if truck else .897 if raid or pickup else .75 if buggy else .777)
    if van:z=.896
    if truck: z=1.28
    box(black,(0,H-.066,z-.036),(W*1.89,.155,.39 if not truck else .85))
    if truck or sedan or van:
        for i in range(9 if truck else 5):
            box(iron,(0,H+.024,z+(i-(4 if truck else 2))*(.065 if truck else .056)),(1.09,.046,.017))
    else:
        for i in range(16):
            box(iron,((i-7.5)*.064,H+.022,z),(.022,.048,.29))
    if not buggy:
        # lower valance, upper nose pressing, recessed engine bay firewall
        top=B-(.24 if raid else .14 if not truck else .035)
        if pickup:top=1.062
        box(paint,(0,H-.103,(z+top)/2),(W*1.71,.19,max(.1,top-z)))
        box(black,(0,H-.068,(R+z)/2),(W*1.79,.188,max(.14,z-R-.08)))
        box(black,(0,F-.032,(B+R)/2),(W*1.78,.086,B-R))
        for s in S:
            if truck or van:
                box(paint,(s*.746*W,H+.021,z+.217),(.579,.054,.184))
            if sedan or muscle:
                box(paint,(s*W*.724,H+.04,z+.119),(.434,.079,.049))
                box(iron,(s*W*.724,H+.04,z-.116),(.434,.064,.021))
            if raid or pickup:
                for k in range(4):
                    x=s*W*.731+(k-1.5)*.068
                    tube(black,(x,H+.115,z-.121),(x,H+.115,z+.121),.009,8)
    if truck:
        for j in S:
            box(signal,(j*.85,H+.035,1.67),(.31,.038,.058))
            tube(iron,(j*1.18,3.575,1.46),(j*1.18,3.575,2.284),.024)
        box(paint,(0,H+.008,1.736),(2.301,.097,.192))
        box(black,(0,H+.02,.86),(2.241,.087,.113))
    if raid:
        for j in S:
            for k in range(6):
                x=j*(.187+.143*k)
                tube(iron,(x,F+.154,B+.072),(x,F+.178,B+.072),.022,6)
            pipe(black,[(j*.78,.59,T),(j*.78,.53,T+.12),(j*.78,-1.47,T+.12),(j*.78,-1.55,T)],.043)
            for k in range(4):
                x=j*(W+.055);y=-1.52+k*.618
                box(trim,(x,y,1.895),(.085,.075,.405),.17)
        for k in range(5):tube(iron,(-.777,.43-k*.445,T+.116),(.777,.43-k*.445,T+.116),.023)
    if sedan or muscle:
        for s in S:
            x=s*(W-.144)
            tube(iron,(x,-H+.182,B-.079),(x,H-.19,B-.079),.018)
            box(black,(s*.418,F+.237,B+.052),(.282,.374,.019),-.041)
            for j in range(6):box(iron,(s*.418,F+.095+j*.055,B+.061),(.243,.018,.014),-.041)
    if pickup or buggy:
        for s in S:
            pipe(trim,[(s*.556,F,B-.016),(s*.626,H-.172,z+.16),(s*.626,H-.088,z-.127)],.041)
    if van or truck:
        for s in S:
            tube(black,(s*.65,F-.13,T-.124),(s*.65,F+.029,T-.124),.058,12)
            box(signal,(s*.65,F+.039,T-.124),(.095,.019,.056))
    for j in S:
        box(paint,(0,H+.019,z+j*(.162 if not truck else .326)),(1.09,.075,.047))
    for s in S:
        x=s*W*.731
        for dx in ([-.098,.098] if muscle or sedan or truck else [0]):
            r=.09 if dx else .133
            tube(iron,(x+dx,H-.121,z),(x+dx,H+.068,z),r,24)
            tube('Reflector',(x+dx,H+.069,z),(x+dx,H+.088,z),r*.89,24,r*.78)
            tube('Lamp',(x+dx,H+.088,z),(x+dx,H+.097,z),r*.696,24)
        box(signal,(s*(W-.094),H+.039,z-.148),(.118,.06,.052))
        box(black,(s*W*.765,-H,R+.223),(.35,.076,.158))
        box(red,(s*W*.798,-H-.042,R+.223),(.206,.038,.113))
        box(signal,(s*W*.646,-H-.043,R+.223),(.073,.04,.113))
    for u in S:
        box(black,(0,u*(H+.053),R+.089),(W*2.016,.172,.187))
        box(iron,(0,u*(H+.147),R+.108),(W*1.95,.027,.039))
    if not (muscle or van or truck):
        for s in S:
            x=s*.55
            pipe(trim,[(x,H+.118,R+.05),(x,H+.243,z+.16),(x,H+.149,z+.259)],.052)
        for off in [-.124,.126]:
            tube(black,(-W,H+.236,z+off),(W,H+.236,z+off),.038)
        if raid:
            for s in S:
                slab(trim,[(0,H+.68,.26),(s*1.31,H+.252,.26),(s*1.25,H+.19,.81),(0,H+.506,.81)],(0,-.096,0))
                for i in range(7):
                    box(black,(s*(.093+i*.185),H+.644-i*.06,.53),(.094,.13,.61),.3)
    box(trim,(0,-H+.051,R+.264),(W*1.25,.134,.422))
def motor():
    y=1.27 if buggy else 1.72
    z=.97 if buggy else 1.121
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
                box(paint,(s*1.022,3.664,1.013),(.373,.568,.618))
                box(trim,(s*1.192,2.184,1.53),(.058,1.542,.42))
                box(black,(s*1.17,1.353,2.397),(.089,.136,1.126))
                box(paint,(s*1.116,1.695,2.427),(.116,.723,1.164))
                box(black,(s*1.136,3.09,2.361),(.08,.091,1.128))
                tube(iron,(s*1.176,3.325,2.195),(s*1.455,3.325,2.195),.024)
                box(black,(s*1.443,3.318,2.196),(.193,.087,.401))
                tube(iron,(s*.916,-.23,.686),(s*.916,1.039,.686),.309,24)
                for pos in [.006,.773]:
                    lathe(black,(s*.916,pos,.686),[(-.052,.302),(.052,.302),(.052,.327),(-.052,.327)],20,1)
                for yy in [1.579,1.917,2.917]:
                    for zz in [1.39,1.688]:
                        tube(iron,(s*1.195,yy,zz),(s*1.248,yy,zz),.022,6)
            tube(black,(0,F,B),(0,F-rake,T-.068),.042)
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
    if van or sedan:
        z=T+.128;mid=(F-rake+back)/2;d=F-rake-back-.34
        for s in S:
            pipe(black,[(s*.69,mid+d/2,T),(s*.69,mid+d/2,z+.061),(s*.69,mid-d/2,z+.061),(s*.69,mid-d/2,T)],.025)
        for i in range(9):tube(iron,(-.729,mid+d*(i/8-.5),z),(.729,mid+d*(i/8-.5),z),.021)
        if van:
            for k in S:
                box('Solar',(0,mid+k*.933,z+.049),(1.313,1.797,.064))
                for j in range(9):box(iron,((j-4)*.163,mid+k*.933,z+.087),(.011,1.801,.009))
                for j in range(7):box(iron,(0,mid+k*.933+(j-3)*.297,z+.088),(1.318,.013,.012))
                tube(iron,(.51+k*.228,-H-.117,.54),(.51+k*.228,-H-.117,z+.05),.027)
                tube(black,(k*.695,1.392,T),(k*.841,1.221,T+.84),.011)
            for j in range(9):tube(iron,(.28,-H-.117,.65+j*.241),(.74,-H-.117,.65+j*.241),.021)
            for i in range(4):
                x=(i-1.5)*.35
                tube(black,(x,1.44,z),(x,1.65,z),.106,16)
                tube('Lamp',(x,1.65,z),(x,1.669,z),.085,16)
    if not (buggy or truck):
        for s in S:
            count=5 if raid else 3 if van else 2
            span=ax[0]-ax[1]-2*R-.318
            for j in range(count):
                y=ax[1]+R+.155+span*(j+.5)/count
                h=(B-R)*(.766 if raid else .493);l=span/count
                a=.035*(-1)**j
                x=s*(W+.034+.013*(j%2));z=B-.112-h*.5
                box(trim if (j==0 and not raid) or j==3 else paint,(x,y,z),(.053,l+.017,h),a)
                for k in S:
                    for u in S:
                        yy=y+k*(l/2-.046);zz=z+u*(h/2-.048)+k*a*l*.49
                        tube(iron,(x,yy,zz),(x+s*.042,yy,zz),.022,6)
                for i in range(11):
                    tube(black,(x+s*.027,y-l*.47+i*.022,z-h/2),(x+s*.027,y-l*.47+i*.022+.024,z-h/2+.009),.008,6)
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
