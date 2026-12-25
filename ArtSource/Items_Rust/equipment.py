from forge import *

def flashlight(b):
    b.grip(origin,18.3,.446,(-3,-8,3),'torch',(90,0,0))
    with b.at(r='y'):
        b.mark('BeamPoint',(0,0,153))
        b.turned(origin,[(17,-77),(19,-74),(19,-56),(16.5,-51),(16,44),(19,49),(21,54),(21,73),(22,83),(30,99),(31.6,112),(32.4,129),(34,131),(34,137),(28,137),(27,123),(16,110),(6,108)],'Gun',n=64,b=.55)
        b.tube((0,0,-66),20.4,17.4,18,'BlackPaint',n=12,b=1.1)
        b.drum((0,0,-77),14,3.8,'Gasket',b=.76)
        b.drum((0,0,-79),11,3.2,'Rubber',b=1.04)
        for i in range(-2,3):b.plate((0,i*3,-80.6),(14,1.4,.74),'Graphite',.29)
        b.tube((0,0,-4),17.84,15.77,90,'Rubber',n=48,b=.98)
        for a in range(0,360,15):
            with b.at(r=(0,0,a)):
                b.plate((0,-17.6,-4),(2.34,1.36,88),'Graphite',.63)
        for i in range(10):
            b.ring((0,0,-44+i*9.1),17.7,.78,'Gasket',n=36,k=6)
        for z,r,h in ((-55,19,3),(-49,18.7,4),(43,18.7,4),(47,19,2),(75,22,6),(82,22,3),(132,34.4,3)):
            b.tube((0,0,z),r,r-2.4,h,'DarkSteel',b=.51,n=40)
        for i in range(6):
            b.tube((0,0,89+i*5),26+i*1.72,22+i*1.64,3.55,'BlackPaint',b=.75,n=40)
        b.drum((0,0,63),22.3,25,'Blued',b=2,n=10)
        with b.at((0,-22.3,63),(90,0,0)):
            b.drum(origin,11,4,'Gun',b=1.18)
            b.ring((0,0,2.1),8.36,.74,'Machined')
            b.drum((0,0,2.88),7.2,2.6,'Tape',b=1)
            b.ring((0,0,4.2),3.7,.45,'White',n=24,k=6)
            b.plate((0,3.4,4.3),(.95,3.9,.45),'White',.18)
        # Chamfered bezel, parabolic reflector and clear, slightly convex crown.
        b.tube((0,0,125),35.2,32,14,'BlackPaint',n=12,b=1.65)
        for side in range(8):
            with b.at(r=(0,0,side*45)):
                b.plate((0,-31,138.3),(13,5.2,6.7),'DarkSteel',1.14)
        b.turned(origin,[(27.7,134),(27.5,136),(24.5,132),(20.3,128),(13.5,123),(8,121),(5,121),(5,119),(12,119),(24,127)],'Chrome',n=56,b=.16,loop=True)
        b.drum((0,0,121),6.2,3.5,'White')
        b.plate((0,0,123),(6.3,6.3,.96),'Warm',.3)
        b.ring((0,0,136),28.3,1.02,'Gasket')
        b.turned(origin,[(26.96,136),(26.96,136.59),(23.1,136.87),(13,137.51),(6,137.66)],'Glass',n=56,b=.14)
        b.tube((0,0,137.35),29.5,27.39,1.55,'Machined',b=.27)
        b.plate((17,0,3.5),(3,9,119),'DarkSteel',1.19)
        b.plate((20,0,-4),(3.3,8.52,83),'Gun',1.4,(0,-2,0))
        b.screw((18.85,0,46),3.35,'Steel','x')
        b.band('serial',(0,0,76),22.43,7.5,.92,52,21)
        if not b.low:
            for i in range(19):
                ang=b.rng.uniform(0,360)
                with b.at(r=(0,0,ang)):
                    b.plate((0,-34.2,132.45),(b.rng.uniform(.6,4.1),.6,.46),'Steel',.07)

def card(b,name):
    b.grip((-28,0,1.25),9,.008,(-74,164,-12),'card')
    with b.at((0,0,1),( -90,0,0)):
        b.plate(origin,(85.6,53.98,1.2),'Cream',.34,(90,0,0),rad=3.12)
        b.sticker(name,(0,-.619,0),85.5,53.87,t=.057,rad=3)
        b.sticker('rear',(0,.619,0),85.5,53.87,(0,0,180),t=.057,rad=3)
        b.plate((-29,-.73,-5),(15,12,.24),'Gold',.105,(90,0,0),rad=1.9)
        for i in range(4):
            b.plate((-29,-.87,-9.6+i*3.1),(14,.07,.155),'Iron',.025)
        for s in (-1,1):
            b.plate((-29+s*2.7,-.87,-5),(.21,.08,11.3),'Iron',.028)
        b.plate((-29,-.91,-5),(4.5,5,.12),'Brass',.05,(90,0,0),rad=.9)
        b.plate((-29,-1,-5),(2.6,3,.1),'Machined',.04,(90,0,0),rad=.55)
        b.plate((0,.69,13.7),(84,.12,10.57),'Gasket',.04)
        if not b.low:
            for i in range(18):
                x=b.rng.uniform(-39,39);z=b.rng.choice((-1,1))*b.rng.uniform(21,25)
                b.plate((x,-.66,z),(b.rng.uniform(.36,3.9),.022,b.rng.uniform(.08,.2)),'Paper',0,(0,b.rng.uniform(-32,32),0))

def lock(b):
    b.grip((0,0,69),31,1.38,(1,161,0),'pair',hands=74)
    b.plate((0,0,73),(122,146,56),'Blued',6,(90,0,0),rad=18)
    b.plate((0,0,72),(124,148,19),'DarkSteel',3.3,(90,0,0),rad=17)
    b.plate((0,-26,73),(109,131,12),'BlackPaint',3.65,(90,0,0),rad=11)
    b.plate((0,-33,64),(84,102,4),'Steel',1.75,(90,0,0),rad=8)
    for x in (-34,34):
        b.tube((x,0,145),16,10.1,12,'Gasket',b=1.33)
        b.ring((x,0,150),13.1,1.5,'Chrome')
    path=[(-34,0,145),(-34,0,181)]+[(34*cos(pi*(1-i/32)),0,184+34*sin(pi*i/32)) for i in range(33)]+[(34,0,179),(34,0,145)]
    b.stroke(path,10.42,'Machined',28)
    for x in (-45,45):
        for z in (18,127):b.screw((x,-32,z),4,'Nickel')
    for i in range(12):
        x=(i%3-1)*25;z=100-(i//3)*24
        b.plate((x,-36,z),(21,19.5,6.5),'Rubber',2.2,(90,0,0),rad=3.5)
        b.sticker('key'+str(i),(x,-39.32,z),20,15,rad=2)
    b.drum((-28,-32,127),5,4,'Gasket','y')
    b.drum((-28,-34,127),3.5,3,'Diode','y',1)
    b.drum((-13,-32,127),3.5,4,'Ruby','y')
    b.sticker('lock',(17,-32.1,126),33,16)
    for i in range(6):b.plate((61,0,41+10*i),(1,32,4),'Gun',.44)

def handle(b,length,colour='Ash',curve=1):
    widths=[(0,17,13,9),(.018,22,16,8),(.07,21,15,5),(.13,19,14,2),(.18,18,14,0),(.28,18,14,-4),(.45,17,13,-13),(.65,18,14,-4),(.78,20,16,1),(.89,23,17,0),(1,21,16,0)]
    loft=[]
    for f,x,y,offset in widths:
        loft.append([(offset*curve+x*ce(cos(a),.84)+.34*sin(a*8+2*f),y*ce(sin(a),.84),length*f) for a in evenly(30 if not b.low else 12)])
    b.loft(loft,colour,1.13,smooth=True)
    for i in range(8):
        t=i/7
        centre=(4.8-9.2*t)*curve
        with b.at((centre,0,length*(.074+.19*t)),(3,-5+sin(i)*3,0),scale=(1.34-t*.16,1.065,1.0)):
            b.turned(origin,[(16.4,-10),(16.95,-8.2),(16.95,7),(16.55,8),(15,8),(15,-10)],'Tape' if i%3 else 'Rubber',n=30,loop=True,b=.36)
    for z in (.326,.338,.351):
        with b.at((-7*curve,0,z*length),(0,-8,0),scale=(1.24,1,1)):b.ring(origin,15.41,1.13,'String',n=32,k=6)
    if not b.low:
        for i in range(26):
            t=b.rng.uniform(.4,.8)
            x=(-13+9*abs(.45-t)*3)*curve+b.rng.uniform(-6,6)
            b.plate((x,-13.21, t*length),(.96,.97,b.rng.uniform(6,23)),'Walnut',.22,(0,b.rng.uniform(-11,18),0))
def tools(b,key):
    axe=key=='Hatchet';pick=key=='Pickaxe'
    length=428 if axe else 590 if pick else 365
    b.grip((0,0,length*.182),18,1.1 if axe else 2.4 if pick else 1.5,(13,-42,6),'palm',(90,0,0))
    handle(b,length,'Ash' if axe else 'Wood',1 if axe else .38)
    with b.at((0,0,length-39)):
        if axe:
            # Splayed beard, poll and a lighter honed edge.
            rows=[(-53,16,26,-1),(-45,20,31,-1),(-18,21,34,-1),(17,22,35,0),(28,16,35,-1),(52,10,37,-3),(67,9,44,-10),(85,6.4,54,-15),(97,4,62,-18)]
            def bit(row):
                x,y,h,dz=row
                return [(x+4.4*cos(z/h*pi*.5) if x>84 else x,q,dz+z) for q,z in rounded(y*2,h*2,min(y*.49,5),5)]
            b.loft([bit(z) for z in rows],'Iron',.95)
            b.loft([bit(z) for z in [(91,5.63,58,-16),(101,3.34,63,-18),(108,.78,65,-18)]],'Machined',.37)
            b.loft([bit(z) for z in [(106,1.58,64,-18),(112,.25,66,-18)]],'Edge',.15)
            b.plate((-52,0,0),(8,33,56),'Gun',2.56)
            for s in (-1,1):
                b.plate((-5,s*21,1),(37,4.5,55),'Blued',2)
                b.screw((-6,s*24,7),6.5,'Nickel','y' if s<0 else '-y')
            for j in range(6):
                b.ring((0,0,-42-4.1*j),18.1,2.34,'Leather',(0,sin(j)*6,0),36,7)
            b.sticker('service',(60,-10.9,-2),26,14,(0,0,9))
        elif pick:
            profile=[(-229,1,1,-55),(-203,7,9,-38),(-138,15,15,-18),(-75,17,19,-7),(-32,22,24,0),(0,26,29,0),(42,22,24,-3),(99,15,18,-7),(159,22,11,-25),(214,35,5,-48)]
            def layer(a):
                x,y,z,c=a
                return [(x,u,c+v) for u,v in rounded(y*2,z*2,min(4,y*.36,z*.56),5)]
            b.loft([layer(x) for x in profile],'Iron',.81)
            b.loft([layer(x) for x in [(207,34,6,-45),(228,36,1,-54)]],'Edge',.44)
            b.loft([layer(x) for x in [(-238,.6,.7,-58),(-202,7.4,9.3,-38)]],'Machined',.33)
            b.plate(origin,(62,58,66),'Pitted',6,rad=11)
            for z in (-34,34):b.tube((0,0,z),28,18.3,6,'Gun',n=10,b=1.2)
            b.screw((0,-30,0),7.3,'Steel')
        else:
            b.plate(origin,(128,62,69),'Blued',5.5)
            b.plate(origin,(54,68,71),'Gun',5,rad=9)
            for side in (-1,1):
                b.plate((side*67,0,0),(21,66,65),'Machined',4.6)
                b.plate((side*78,0,0),(5,57,57),'Iron',2.3)
                for i in range(-5,6):
                    for tilt in (0,90):b.plate((side*80.3,0 if not tilt else i*4.32,i*4.32 if not tilt else 0),(.9,47,.9),'Steel',.32,(tilt,0,0))
            b.screw((0,-34.5,0),8,'Nickel')
            b.screw((0,0,39.6),7,'Steel','z')
            b.plate((0,0,-43),(48,41,20),'Pitted',2.6,rad=8)

def multitool(b):
    b.grip((0,0,54),17,.319,(-4,158,-8),'palm',(90,0,0))
    for side in (-1,1):
        with b.at((side*12,0,94),(0,-side*10,0)):
            b.plate((0,0,-43),(22,15,116),'Machined',2.8)
            b.plate((0,-7,-43),(17,4,94),'BlackPaint',1.85)
            b.plate((0,-9,-41),(7,1.5,69),'Rubber',.68)
            b.plate((0,0,-38),(10,22,69),'DarkSteel',2.1)
            b.plate((0,-11,-55),(7,1.5,26),'MedRed',.65)
            for z in (-94,6):b.screw((0,-8.55,z),5,'Chrome')
            for i in range(9):b.plate((0,-11.2,-32+i*4),(8,.7,1.43),'Iron',.25)
        b.panel([(side*3,121),(side*3,169),(side*9,155),(side*14,139),(side*13,127),(-side*21,104),(-side*6,95)],11,'Steel',1.2)
        for i in range(8):b.plate((side*3,0,146+2.7*i),(2.5,11,1.5),'Machined',.37)
    b.drum((0,0,123),12.8,17,'Nickel','y',.95)
    b.screw((0,-8.5,123),7,'Blued')
    b.panel([(-21,2),(-57,45),(-66,69),(-53,62),(-16,18)],2,'Steel',.56,y=5)
    b.panel([(-33,24),(-58,47),(-66,69),(-60,47)],2.3,'Edge',.44,y=5)

def build(b,key):
    if key=='Flashlight':flashlight(b)
    elif key=='CodeLock':lock(b)
    elif key.startswith('Keycard_'):card(b,key[8:])
    elif key in ('Hatchet','BuildingHammer','Pickaxe'):tools(b,key)
    elif key=='Multitool':multitool(b)
    else:return False
    return True
