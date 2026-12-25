from forge import *

def food(b):
    b.grip((0,0,42),40,.39,(5,170,-4),'pair',hands=46)
    n=64 if not b.low else 22
    # Roll-formed tin, slight compression dent on the rear quarter.
    def tin(r,z,t):
        k=exp(-((z-48)/19)**2)*exp(-((t-.49)/.3)**2)
        return (*arc(r-k*5+sin(7*t+z*.12)*.35*k,t),z)
    profile=[(40.9,1),(43,3),(43,9),(42.7,11),(42.7,14),(42.8,23),(42.8,35),(42.8,50),(42.8,63),(42.8,72),(43,75),(43,81),(41.3,83)]
    b.loft([[tin(r,z,a) for a in evenly(n)] for r,z in profile],'Zinc',.58)
    for z in (2,82):
        b.ring((0,0,z),43,1.88,'Machined',n=n)
        b.ring((0,0,z),41.6,.59,'Gun',n=n,k=6)
    for z in (7,11,73,77):b.ring((0,0,z),42.76,.81,'Steel',n=n,k=7)
    for r in (16,24,32,39):
        b.ring((0,0,83.5),r,.77,'Machined',n=n,k=7)
    b.drum((0,0,83.31),40,1.32,'Steel',b=.49,n=n)
    b.drum((0,-21,85.1),5,2.95,'Nickel',b=.56)
    b.plate((0,-15,85.5),(19,16,2),'Machined',.88,rad=4)
    loops=[[(x,y+3,z) for x,y in rounded(w,d,8)] for w,d,z in [(22,34,85),(22,34,87.6),(14,24,87.6),(14,24,85)]]
    b.loft(loops,'Machined',.75,True)
    b.tube((0,0,42),43.34,43,56,'Paper',b=.15,n=n)
    b.band('can',(0,0,42),43.45,56,1.87)
    b.band('service',(0,0,44),43.48,33,1.55,180)
    for z in (16,68):b.tube((0,0,z),43.63,43.32,2.6,'MedRed',b=.12,n=n)
    for i in range(11):
        with b.at(r=(0,0,104+i*3.4)):
            b.plate((0,-43.49,35),(1.6,.46,b.rng.uniform(13,23)),'Gun',.12)

def bottle(b,key):
    water=key=='WaterBottle'
    b.grip((0,0,91),32 if water else 43,.61 if water else 1.49,(-9,152,3),'palm' if water else 'pair',hands=0 if water else 52)
    r=33 if water else 47;h=225 if water else 267
    m='PET' if water else 'Tint'
    rows=[(r*.66,5),(r*.8,1),(r*.9,2),(r,11),(r,14)]
    for j in range(4):
        z=16+j*11
        rows.extend([(r,z),(r-1.6,z+3.1),(r-1.8,z+4.4),(r,z+6.6)])
    rows.extend([(r,63),(r-.6,65),(r-.6,h-94),(r,h-92),(r,h-88)])
    for i in range(3):
        z=h-85+i*9
        rows.extend([(r-1.7,z),(r-1.7,z+1.4),(r,z+3.3),(r,z+7)])
    rows.extend([(r-.8,h-56),(r-2,h-51),(r*.83,h-44),(r*.66,h-38),(16,h-32),(13,h-27),(13,h-23),(15,h-22),(15,h-19),(12.75,h-18),(12.75,h-5),(11,h-5),(11,h-25),(r*.51,h-35),(r*.74,h-44),(r-2,h-56),(r-2.7,14),(r*.8,4),(r*.6,7)])
    segments=52 if not b.low else 18
    def shape(rr,z,t):
        dent=sin(5*t)*max(0,(22-z)/22)
        wave=sin(9*t+z*.11)*.4*max(0,1-abs(z-h+44)/16)
        return (*arc(rr+dent*1.78+wave,t),z+dent*.77)
    b.loft([[shape(rad,z,t) for t in evenly(segments)] for rad,z in rows],m,.26,smooth=True)
    b.turned(origin,[(r*.72,6),(r-3.6,14),(r-3.5,h-65),(r-4,h-61),(r-6,h-63)],'Water' if water else 'Fuel',n=48,b=.46)
    b.spiral((0,0,h-14),12.8,.73,10,3,'White',n=22,k=6)
    b.ribcap((0,0,h-8),14.9,16,'Blue' if water else 'Rubber',count=38)
    b.tube((0,0,h-17),15.1,13,2.5,'Blue' if water else 'Red',b=.4)
    if water:
        b.tube((0,0,97),33.2,32.51,57,'Blue',b=.24,n=56)
        b.band('water',(0,0,97),33.28,56,2.09)
        b.band('service',(0,0,97),33.31,31,1.67,180)
        for i in range(11):
            rr=b.rng.uniform(.49,1.56)
            b.ball((*arc(r-4.47,i*2.7),h-70-i*2.05),(rr,rr,rr),'Glass',10,6)
    else:
        for i in range(5):b.tube((0,0,72+19*i),r+1+i*.28,r-1,24,'Gasket' if i%2 else 'Tape',(1.6*sin(i),5.2*cos(i),0),.49,n=44)
        b.band('fuel',(0,0,113),r+2.42,72,1.66,4)
        b.tube((0,0,52),r+1.6,r,13,'Amber',(0,-3,0))
        b.tube((0,0,h-46),r*.79,r*.55,13,'Tape',(5,2,-5))
        b.plate((32,-37,102),(21,3,101),'Tape',.86,(14,0,38))
        b.stroke([(3,0,h-23),(32,13,h-15),(54,8,h-41),(61,4,h-67),(48,-3,h-86)],3.3,'Leather',9)

def battery(b):
    b.grip((0,0,32),17,.14,(-2,137,-9),'palm',(0,0,80))
    b.turned(origin,[(15.6,0),(16.7,1),(17,3),(17,56),(16.3,58),(14.6,59)],'Gun',n=48,b=.45)
    b.tube((0,0,48),17.22,16.9,18,'Copper',b=.13)
    b.drum((0,0,59),14.62,1.23,'Gasket')
    b.drum((0,0,60.9),6,4.2,'Nickel',b=.72)
    b.ring((0,0,1.2),16.33,.68,'Machined')
    b.drum((0,0,.29),13,.77,'Steel')
    b.band('battery',(0,0,22),17.12,31,1.87)
    for angle in range(0,360,90):
        with b.at(r=(0,0,angle)):
            b.plate((0,-17.29,49),(7.5,.6,1.4),'Gasket',.28)
            b.plate((0,-17.3,49),(1.4,.62,7.5),'Gasket',.28)

def meat(b,key):
    cooked=key!='RawMeat';roast=key=='Roast'
    b.grip((0,0,14),19,.34 if not roast else .6,(12,166,2),'pair',hands=78)
    scatter=72 if not b.low else 28
    def edge(t,r,z):
        x=72*ce(cos(t),.81);y=54*ce(sin(t),.91)
        l=r*(1+sin(t*3+.4)*.134+cos(2*t+.45)*.13+.053*sin(t*7)+.017*cos(t*17)+.019*sin(t*25))
        return (x*l,y*l, z+1.54*sin(3*t)*r+.94*cos(12*t)*r)
    rows=[(.69,2),(.85,3.8),(.96,8),(1.,14),(1.,21),(.94,25),(.81,30),(.62,32),(.39,33),(.21,34)]
    b.loft([[edge(t,r,z) for t in evenly(scatter)] for r,z in rows],'Grill' if cooked else 'Raw',0,smooth=True)
    b.stroke([edge(t,.975,16) for t in evenly(scatter)],[3.6+1.8*sin(t)+1.2*sin(7*t) for t in evenly(scatter)],'Crust' if cooked else 'Fat',9,True,flat=1.5)
    b.ball((-28,6,32),(13,15,3.3),'Bone',19,10)
    b.ball((-29,6,34),(8,9,2.6),'Crust' if cooked else 'Rind',16,9)
    for j in range(8):
        start=-48+j*13
        path=[]
        for i in range(17):
            t=i/16
            x=start+13*(t-.5)+1.6*sin(t*9+j)
            y=(t-.5)*68
            z=34.55-6*((x/74)**2+(y/49)**2)+.55*sin(t*12)
            path.append((x,y,z))
        b.stroke(path,[.31+(1.46 if cooked else .8)*sin(t*pi/16) for t in range(17)],'Charred' if cooked else 'Fat',6)
    if roast:
        for j in range(3):
            with b.at((j*30-30,0,18),(0,0,-12)):
                b.stroke([(0,50*cos(t),19*sin(t)) for t in evenly(36)],1.78,'String',8,True)
        b.rod((-85,0,17),(114,0,17),3.2,'Wood',16,r2=2.2)
def berries(b):
    b.grip((0,0,12),16,.09,(28,174,3),'pair',hands=61)
    n=32 if not b.low else 15
    prof=[(24,0),(44,3),(52,11),(59,23),(57,26),(48,16),(40,7),(27,3)]
    def leaf(r,z,a):
        return (1.29*r*cos(a),r*sin(a),z+z*.19*sin(a*5))
    b.loft([[leaf(r,z,a) for a in evenly(n)] for r,z in prof],'Leaf',smooth=True)
    for i in range(21):
        a=i*2.39996;rr=9.19*sqrt(i+.22)
        x=1.31*rr*cos(a);y=rr*sin(a);z=35-.32*rr+2.3*cos(i)
        r=b.rng.uniform(7.7,10.05)
        m='Berry' if i%6 else 'Jam'
        b.ball((x,y,z),(r,r,r*.91),m,16,10)
        b.ring((x,y,z+r*.86),r*.24,.7,'Leaf' if i%6==0 else 'NavyCloth',n=12,k=5)
        b.drum((x,y,z+r*.88),1.53,.61,'Gasket',n=9,b=.086)
    b.stroke([(-56,-13,16),(-40,-31,30),(19,-29,33),(68,-3,46)],1.6,'Twig',8)
    for i in range(4):
        with b.at((33+i*7,-20+i*4,36+2*i),(11,3,i*46-70)):
            b.ball((11,0,2),(17,6.8,1.38),'Leaf',16,7)
            b.stroke([(-4,0,2),(9,0,3.5),(28,0,2)],.44,'Sage',6)
def build(b,key):
    if key=='FoodCan':food(b)
    elif key=='Battery':battery(b)
    elif key in ('WaterBottle','LowGradeFuel'):bottle(b,key)
    elif key in ('RawMeat','CookedMeat','Roast'):meat(b,key)
    elif key=='Berries':berries(b)
    else:return False
    return True
