from forge import *

def latch(b,x,y,z,size=1):
    with b.at((x,y,z),scale=(size,)*3):
        b.plate((0,-1,0),(31,5,45),'Gun',1.8)
        b.plate((0,-5,9),(22,7,26),'Steel',1.35)
        b.plate((0,-8,-5),(19,5,29),'Nickel',1.3,(-9,0,0))
        b.drum((0,-9,10),3.7,30,'DarkSteel','x',.35,28)
        b.rod((-12,-10,-14),(12,-10,-14),2.6,'Zinc',20)
        for side in (-1,1):
            b.screw((side*11,-5,-17),2.1,'Nickel')
            b.rod((side*11,-8,8),(side*11,-7,22),1.6,'Nickel',14)

def case(b):
    b.grip((0,0,242),14,2.4,(-3,170,1),'case',(0,0,0),166)
    for z,ht,dep,width in ((54,106,108,322),(161,96,109,325)):
        rows=[(0,-6),(.07,-1),(.12,0),(.90,0),(.96,-1),(1,-5)]
        loops=[[(x,y,z+(f-.5)*ht) for x,y in rounded(width+off,dep+off,13,7)] for f,off in rows]
        b.loft(loops,'Olive',1.15)
    for z,mat,h in [(6,'Moss',9),(106,'Olive',8),(110,'Gasket',5),(115,'Moss',5),(202,'Olive',7)]:
        b.plate((0,0,z),(330,115,h),mat,1.5,rad=15)
    for x in (-144,-125,125,144):
        for z,h in ((55,83),(160,76)):
            b.plate((x,0,z),(12,114,h),'Olive',3.6)
            b.plate((x-2,-57,z),(1.6,1.1,h*.67),'Moss',.45)
    for x in (-101,101):
        latch(b,x,-56,110,1.15)
        for z in (50,167):b.plate((x,-54,z),(11,6,40),'Moss',2.2)
        b.drum((x,56,110),6.2,53,'Steel','x')
        for s in (-1,1):
            b.plate((x,55,110+17*s),(37,5,25),'Moss',1.1)
            b.rivets([(x+j*12,59,110+s*21) for j in (-1,1)],3,'Nickel','-y')
    for s in (-1,1):
        for y in (-31,31):
            b.plate((0,y,1),(255,13,6),'Rubber',2.1)
            for x in (-136,136):b.screw((x,y,210),3.5,'Steel','z')
        b.plate((s*72,0,212),(30,40,9),'Gun',2.3,rad=5)
        for y in (-15,15):b.screw((s*72,y,217),3,'Nickel','z')
        b.plate((s*72,0,220),(16,16,13),'Iron',3)
        b.drum((s*72,0,226),7,23,'Steel','y')
    path=[(-72,0,224),(-72,0,235),(-68,0,242),(-60,0,245),(60,0,245),(68,0,242),(72,0,235),(72,0,224)]
    b.stroke(path,7.8,'Gun',18)
    b.turned((0,0,245),[(8,-59),(11,-56),(12,-48),(10,-44),(11,43),(12,48),(11,56),(8,59)],'Rubber','x',32,.8)
    for j in range(10):b.ring(((j-4.5)*9,0,245),10.75,.93,'Graphite','x',28,6)
    b.plate((0,-55.9,112),(99,5,104),'MedRed',2)
    b.plate((0,-58.9,112),(74,1.4,23),'Ivory',.48)
    b.plate((0,-59.2,112),(23,1.5,75),'Ivory',.45)
    for x in (-42,42):
        b.rivets([(x,-59,z) for z in (68,156)],2.3,'Steel')
    b.sticker('medcase',(0,-54.4,33),91,39)
    b.sticker('inventory',(0,54.95,157),88,40,(0,0,180))
    # Abrasion concentrated on the pressed edge and enamel emblem.
    if b.low:return
    for i in range(42):
        z=b.rng.uniform(76,146);x=b.rng.choice((-1,1))*b.rng.uniform(7,11)
        b.plate((x,-60,z),(b.rng.uniform(.25,1.8),.18,b.rng.uniform(.35,5)),'MedRed',0,(0,b.rng.uniform(15,76),0))
    for i in range(34):
        x=b.rng.uniform(-143,143)
        b.plate((x,-57.55,b.rng.choice((4,105,116,203))),(b.rng.uniform(.5,11),.28,b.rng.uniform(.33,1.7)),b.rng.choice(('Pitted','Iron','Rust')),.09,(0,b.rng.uniform(-8,8),0))

def syringe(b):
    b.grip((0,0,82),10,.054,(-142,23,-25),'palm',(0,0,90))
    # The protective sheath is clipped to the sterile finger rest.
    b.turned(origin,[(1.4,31),(2.8,31),(3.1,39),(7.7,44),(8.2,46),(8.2,109),(9,110),(9,113),(7.15,113),(7.15,46),(1.36,40)],'Glass',n=64,b=.14,loop=True)
    b.turned(origin,[(1,35),(1.8,40),(6.9,45),(6.9,86),(6.64,87)],'Serum',n=56,b=.23)
    for j in range(4):b.ball((3.7-j*1.1,-3,81.7+j*.9),(.3+j*.075,)*3,'Glass',12,7)
    b.turned(origin,[(1.45,25),(2.1,25.5),(2.2,27),(3.4,27.8),(3.7,35),(4.5,36),(4.5,38),(3,39)],'Turquoise',n=48,b=.12)
    b.spiral((0,0,34),3.57,.29,5.5,4,'Cream')
    b.turned(origin,[(.06,0),(.39,1.6),(.39,25),(1.12,26)],'Chrome',n=24,b=.025)
    b.turned(origin,[(6.85,86.5),(7.01,87),(6.8,88),(6.7,94),(7.04,95),(7.04,96),(5.4,97)],'Gasket',n=48,b=.16)
    for z in (88,92,95):b.ring((0,0,z),6.86,.43,'Rubber')
    for angle in (0,90):b.plate((0,0,116),(10.2,1.65,41),'White',.42,(0,0,angle))
    b.plate((0,0,111),(38,13,2.7),'White',.68,rad=5)
    b.drum((0,0,137),12,3.8,'Red',b=.66)
    b.ring((0,0,138.6),10,.53,'Crimson')
    b.drum((0,0,139),8,.5,'Red',b=.18)
    for j in range(31):
        w=7 if j%5==0 else 4 if j%2==0 else 2.6
        with b.at((0,0,49+j*1.86),(0,0,21-w*3.1)):
            b.plate((0,-8.22,0),(w*.81,.24,.47 if j%5==0 else .22),'Gasket',.05)
    b.plate((0,7.94,68),(5,.52,39),'White',.18)
    b.plate((0,8.29,68),(2.6,.19,32),'Blue',.07)
    with b.at((14,0,109),(180,0,0)):
        b.turned(origin,[(3,0),(3.45,1),(3.45,4),(2.61,6),(2.27,34),(1.73,35)],'White',n=36,b=.14)
        b.ring((0,0,4),3.2,.46,'Turquoise')
        for a in evenly(7):b.rod((*arc(2.5,a),6),(*arc(2.14,a),31),.23,'Cream',7)

def gauze(b):
    b.grip((0,0,44),33,.109,(-9,154,-35),'palm',(0,0,90))
    n=32 if b.low else 96
    def warped(r,z,j,fray):
        a=tau*j/n
        rr=r+sin(a*4+.22*z)*.27+cos(3*a)*.48+.85*cos(a)+b.rng.uniform(-.13,.13)
        return (*arc(rr,a),z+fray*(sin(a*7)*.53+b.rng.uniform(-.44,.44)))
    rows=[(32.4,1),(32.95,3),(33.27,10),(33.04,17),(33.22,27),(33.6,39),(33,49),(33.27,56),(32.9,66),(33.42,74),(33.1,83),(32,85),(11,85),(10,84),(10,2),(11,1)]
    b.loft([[warped(r,z,j,1) for j in range(n)] for r,z in rows],'Gauze',close=True,smooth=True)
    for z in (() if b.low else (1,85)):
        pts=[(*arc(10.9+.9*i/40,tau*i/40),z+(.28 if z>10 else -.28)+.28*sin(i*.27)) for i in range(983)]
        b.stroke(pts,.47,'Cotton',5)
    # A cloth tail with doubled selvedge and fraying weft.
    def cloth(t,v):
        z=2+v*81+sin(t*9+v)*1.25
        edge=(sin(v*74)*1.25+3.1*cos(27*v)+2.5*sin(12*v)+b.rng.uniform(-1.6,1.6))*t**6
        return (12+56*t+edge,-31.6-4*sin(t*4)-2*t*sin(v*13+t*3)-t*3,z+1.6*sin(t*14)*v)
    outline=[]
    for j in range(18):
        path=[cloth(j/17,i/56) for i in range(57)]
        outline.append(path+[(x,y+.56,z) for x,y,z in reversed(path)])
    b.loft(outline,'Gauze',smooth=True)
    for i,p in enumerate(outline[-1][:57]):
        if i%7 in (3,4) and i>13:continue
        l=b.rng.uniform(1,11)
        b.stroke([p,(p[0]+l*.56,p[1]-1,p[2]+sin(i)*1.52),(p[0]+l,p[1]+sin(i)*2,p[2]-1)],.168,'Cotton',5)
    for j in range(29):
        a=b.rng.uniform(0,tau)
        b.stroke([(*arc(32.7,a),83),(*arc(33.62,a+.04),86),(*arc(34,a+.09),b.rng.uniform(85,89))],.15,'Cotton',5)
    b.tube((0,0,42),34.1,33.45,20,'Paper',b=.16,n=64)
    b.band('band',(0,0,42),34.13,18,1.14,-21)
def pill(b,p,r=origin,size=1):
    with b.at(p,r,scale=(size,)*3):
        for s in (-1,1):
            with b.at(r=(90*(1-s),0,0)):
                b.turned(origin,[(3.7,0),(3.72,5.1),(3.4,6.65),(2.73,7.8),(1.71,8.48),(.57,8.84)],'Crimson' if s>0 else 'Cream',n=16,b=0,smooth=True)
        if not b.low:b.ring(origin,3.65,.18,'Red',n=16,k=6)
def bottle(b,key):
    opened=key=='SCP500_Open'
    rad=key=='RadPills'
    b.grip((0,0,30),24,.14,(-4,160,-10))
    if key=='SCP500_Pill':
        b.grip(origin,4,.002,(0,153,15),'pair',(0,0,90),13)
        pill(b,(0,0,0),size=1.2);return
    m='White' if rad else 'BrownGlass' if key!='SCP500_Medicine' else 'PET'
    b.turned(origin,[(4,0),(19,0),(21,1),(22.4,3.1),(22.4,51),(22.2,55),(20.3,58),(16.4,60),(15.6,62),(15.6,72),(14.2,72),(14,62),(19.9,54),(20,5.2),(18,3),(4,3)],m,n=64,b=.49)
    b.drum((0,0,1.4),5,2.7,m,b=.45)
    b.spiral((0,0,67),15.8,.78,8,2.8,'Ivory' if rad else 'Amber',n=36,k=8)
    b.ring((0,0,61.4),16.7,.74,'Red')
    b.tube((0,0,30),22.64,22.43,35,'Paper',b=.06,n=64)
    b.band('pill' if rad else '500',(0,0,30),22.66,35,1.91)
    b.band('service',(0,0,30),22.66,22,1.58,178)
    for i in range(5 if b.low else 15 if not opened else 9):
        j=i%5; k=i//5
        a=j*tau/5+k*1.27
        pill(b,(*arc(12.1,a),10+10.3*k),(84+b.rng.uniform(-9,9),-6,math.degrees(a)),.82)
    with b.at((45,0,8.6) if opened else (0,0,69),(180,0,0) if opened else origin):
        b.ribcap(origin,18.3,16,'Cream' if not rad else 'Orange',count=52)
        b.ring((0,0,7.6),12.8,.46,'Ivory')
        if not rad:b.plate((0,0,7.5),(17,4,1),'MedRed',.27)
        if not rad:b.plate((0,0,7.7),(4,17,1),'MedRed',.27)
    if opened:
        pill(b,(23,-25,3.74),(90,0,-12));pill(b,(41,-26,3.74),(90,0,42))

def vessel(b,key):
    glue=key=='Glue';large=key=='GlassFlask'
    sample=key=='Sample';soul=key=='Soul'
    radius=32 if large else 17 if sample else 19 if glue else 14.5
    h=132 if large else 97 if sample else 83 if glue else 79
    b.grip((0,0,h*.36),radius,.38 if large else .17,(-7,151,5),'palm',(0,8,0))
    r=radius
    neck=r*.58
    surface='Cream' if glue else 'Glass'
    b.turned(origin,[(r*.74,0),(r*.91,0),(r,.03*h),(r,h*.695),(r*.96,h*.733),(r*.83,h*.77),(neck,h*.819),(neck,h*.92),(neck+1,h*.93),(neck+1,h*.955),(neck-1.6,h*.955),(neck-1.6,h*.816),(r-1.65,h*.694),(r-1.62,4),(r-3,2.75)],surface,n=64,b=.54)
    if not glue:
        liquid='Solution' if not sample else 'Fuel'
        b.turned(origin,[(r-3.1,3.15),(r-1.86,5),(r-1.86,h*.61),(r-2,h*.625),(r-4,h*.603)],liquid,n=56,b=.45)
        for i in range(8):
            scale=b.rng.uniform(.32,.92)
            b.ball((*arc(r*.65,i*tau/8),b.rng.uniform(h*.38,h*.61)),(scale,scale,scale),'Glass',10,6)
    b.ring((0,0,h*.864),neck+.4,.83,'Chrome')
    if glue:
        b.turned((0,0,h*.92),[(11,0),(11,5),(8,9),(4.6,14),(1.5,34)],'Red',n=40,b=.56)
        b.ribcap((0,0,h*.927),12.8,12,'Crimson',count=27)
    elif sample or large:
        b.ribcap((0,0,h*.955),neck+3,h*.149,'Blue' if large else 'Orange',count=38)
        b.tube((0,0,h*.85),neck+1.2,neck-.2,h*.034,'White',b=.17)
    else:
        b.drum((0,0,h*.95),neck+2.6,h*.13,'Machined',b=.62)
        b.drum((0,0,h*1.02),neck*.94,1.1,'Gasket')
        b.tube((0,0,h*1.027),neck+3,neck*.7,2.1,'Red' if not soul else 'Brass')
    if soul:
        for i in range(4):
            pts=[(*arc(4+3*sin(j*.64),.25*j+i*pi/2),14+j*.81) for j in range(44)]
            b.stroke(pts,.36,'Diode',6)
        for a in evenly(4):b.rod((*arc(r+.85,a),6),(*arc(r+.85,a),h*.65),.74,'Brass')
        for z in (6,h*.65):
            b.tube((0,0,z),r+1.9,r-.4,7,'Brass')
            b.ring((0,0,z),r+1.8,.76,'Gun')
        b.band('bleach',(0,0,24),r+.15,13,1.43,41)
    else:
        k='sample' if sample else 'flask' if large else 'glue' if glue else 'serum'
        b.band(k,(0,0,h*.34),r+.12,h*(.35 if not large else .27),1.96,9)
        for j in range(12):
            with b.at((0,0,h*(.17+.043*j)),(0,0,81)):
                b.plate((0,-r,0),(5 if j%3==0 else 2.5,.34,.5),'Gun',.1)
    if large:fracture(b,r,47)
def fracture(b,r,z):
    for k,off in enumerate((-.71,.78)):
        with b.at(part='WearA' if not k else 'WearB'):
            for i in range(5):
                pts=[(*arc(r+.28,-pi/2+off+.05*sin(j*2.7)+sin(i*1.25)*j*.12),z+cos(i*1.25)*j*4) for j in range(6)]
                b.stroke(pts,[.55,.37,.31,.25,.19,.09],'Ivory',5)
def build(b,key):
    if key=='LargeMedkit':case(b)
    elif key=='Bandage':gauze(b)
    elif key=='MedicalSyringe':syringe(b)
    elif key=='RadPills' or key.startswith('SCP500'):bottle(b,key)
    elif key in ('Serum','GlassFlask','Glue','Sample','Soul'):vessel(b,key)
    else:return False
    return True
