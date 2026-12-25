from forge import *

def jerrycan(b):
    b.grip((5,0,441),15,17,(0,152,2),'case')
    rows=[(4,315,143,0),(9,330,158,0),(16,336,163,0),(28,336,164,0),(331,336,164,0),(355,334,161,4),(367,323,157,8),(380,290,148,19),(392,234,119,38),(398,177,106,65)]
    b.loft([[(x+dx,y,z) for x,y in rounded(w,d,27,9)] for z,w,d,dx in rows],'FuelRed',3.3)
    b.plate((0,0,10),(340,169,17),'MedRed',5,rad=28)
    b.plate((0,0,15),(342,170,7),'FuelRed',2.2,rad=28)
    # Rolled and spot-welded seam joining the two pressed halves.
    outline=[(-167,0,16),(-168,0,84),(-168,0,290),(-166,0,345),(-157,0,363),(-119,0,377),(-76,0,391),(-19,0,398),(125,0,398),(151,0,390),(164,0,373),(168,0,345),(168,0,16),(152,0,4),(-151,0,4)]
    b.stroke(outline,3.8,'MedRed',12,True)
    for side in (-1,1):
        with b.at(r=(0,0,90+90*side)):
            # Flattened U-section beads stamped into the side panel.
            for u in (-1,1):
                for v in (-1,1):
                    end=(u*128,-81,184+v*126)
                    path=bez((u*34,-80,184+v*32),(u*52,-80,184+v*50),(u*118,-80,184+v*117),end,11)
                    b.stroke(path,[6,11,13,14,14,14,14,14,14,13,11,6],'FuelRed',16,flat=.87)
                    b.stroke([(q.x-u*9,-84,q.z+v*8) for q in path],3.7,'MedRed',10)
            b.plate((0,-81.4,184),(99,12,94),'FuelRed',5.9)
            b.sticker('jerry' if side<0 else 'inventory',(0,-87.56,184),83,41)
            b.plate((-20,-81.5,322),(161,6,14),'FuelRed',2.6)
            b.plate((4,-81.7,51),(152,5,11),'MedRed',2.2)
            for i in range(0 if b.low else 79):
                z=b.rng.uniform(27,341)
                x=b.rng.choice((-1,1))*b.rng.uniform(128,142)
                if i%3==0:z=b.rng.uniform(22,31);x=b.rng.uniform(-135,135)
                b.plate((x,-82.08,z),(b.rng.uniform(.36,2.1),.29,b.rng.uniform(.6,13)),b.rng.choice(('Pitted','Rust','Iron','MedRed')),0,(0,b.rng.uniform(-24,17),0))
            b.sticker('fuelstamp',(0,-82.28,274),79,33)
    for y in (-48,0,48):
        path=[(-59,y,383),(-50,y,421),(-31,y,443),(-18,y,447),(99,y,447),(120,y,442),(142,y,412),(147,y,383)]
        b.stroke(path,[17,14.7,14,14,14,14,17,18],'FuelRed',22,flat=1.09)
        for x in (-53,145):b.plate((x,y,383 if x<0 else 393),(41,38,10),'MedRed',4.5,rad=7)
        b.stroke([(-27,y+9,456),(14,y+9,457),(94,y+9,457)],1.4,'MedRed',8)
    with b.at((-111,0,377),(0,-23,0)):
        b.turned(origin,[(47,-17),(47,5),(38,10),(36,17),(39,21),(37,26)],'FuelRed',n=64,b=2)
        b.tube((0,0,23),40,32,5,'Gasket',b=.9)
        b.drum((0,0,30),42,11,'MedRed',b=2.2,n=64)
        b.drum((0,0,36),30,4,'FuelRed',b=1.2)
        b.ring((0,0,37),26,2,'MedRed')
        b.rod((-36,-49,34),(-36,49,34),5.5,'Nickel',24)
        for side in (-1,1):
            b.plate((1,side*23,42),(89,9,13),'Iron',3,(0,-5,0))
            b.plate((-36,side*39,24),(12,10,31),'Gun',2.7)
            b.ring((-36,side*43,34),6,1.9,'Steel','-y',24)
        b.plate((56,0,48),(48,57,9),'Pitted',3,rad=5)
        b.drum((38,0,30),4,75,'Nickel','y')
        b.stroke([(41,-36,31),(49,-39,45),(66,-39,55),(69,36,55),(39,36,28)],2.3,'Steel',10)
        b.ring((36,-43,27),9,1.25,'Chrome','y',28)
        for i in range(8):b.ring((36,-44-i*2.7,15-i*7),4.3,1.13,'Steel',(90,0,90*(i%2)),16,6)

def bolt(b,p,r=origin,length=60,scale=1):
    with b.at(p,r,scale=(scale,)*3):
        b.drum((0,0,1.5),12,3,'Iron',n=26)
        b.drum((0,0,8),11,11,'Pitted',n=6,b=1.3)
        b.turned(origin,[(5,-length),(6.1,-length+2),(6.1,0)],'Steel',n=20)
        b.spiral((0,0,-length*.69),6.05,.72,length*.5,round(length*.22),'Zinc',n=14,k=5)
        b.drum((0,0,13.6),6,.55,'Iron',b=.15,n=16)

def gear(b,p,r,R=51,n=23,metal='Rust'):
    with b.at(p,r,scale=(R/50,)*3):
        profile=[]
        for i in range(n):
            for f,rr in ((.0,41),(.135,41),(.218,42.4),(.302,47),(.354,49.5),(.646,49.5),(.698,47),(.782,42.4),(.865,41)):
                profile.append(arc(rr,(i+f)*tau/n))
        loops=[[(x,y,z) for x,y in profile] for z in (-6.5,6.5)]
        loops.extend([[(x,y,z) for x,y in ellipse(66,66,len(profile))] for z in (6.5,-6.5)])
        b.loft(loops,metal,.43,True)
        b.tube(origin,34,32,15.2,'Iron',b=.49)
        b.tube(origin,19,10.4,21,'Pitted',b=.75)
        b.tube(origin,15,10.3,22.4,'Steel',b=.59)
        b.tube(origin,21,18,14,metal,b=.5)
        for a in range(6):
            with b.at(r=(0,0,a*60)):
                b.prism([(17,-7),(24,-5.5),(35,-7.2),(35,7.2),(24,5.5),(17,7)],-4,4,metal,.86)
                b.plate((27,0,3.5),(14,3.8,4),'Iron',1)
        b.plate((10,0,0),(4,5,23),'Gun',.44)
def coil(b,p,r,radius=18,h=104,m='Blued',turns=8):
    with b.at(p,r):
        b.spiral(origin,radius,2.92,h,turns,m,n=32,k=12)
        for side in (-1,1):b.ring((0,0,side*h/2),radius,2.87,m,n=32,k=10)
        if not b.low:b.spiral((0,0,.4),radius+.3,.5,h,turns,'Iron',n=22,k=5)
def pipe(b,p,r,length=204,outer=20,mat='Rust'):
    with b.at(p,r):
        b.tube(origin,outer,outer-4.1,length,mat,b=.65,n=48)
        b.tube((0,0,length*.5-19),outer+6,outer-1,39,'Pitted',n=8,b=1.6)
        for z in (length*.5-36,length*.5-1.6):
            b.tube((0,0,z),outer+6.6,outer-3.6,5,'Steel',b=.75)
        b.spiral((0,0,12-length/2),outer,.94,21,9,'Steel',n=25,k=6)
        b.tube((0,0,-length/2+27),outer+1.6,outer-1,4,'Iron')
        for s in (-1,1):b.tube((0,0,s*(length/2-.16)),outer-.4,outer-4.2,1.6,'Zinc')
def scrap(b):
    b.grip((0,0,52),26,1.95,(12,155,-16),'pair',hands=90)
    pipe(b,(-13,15,26),(0,90,4),165,17)
    pipe(b,(8,-24,24),(0,-90,-5),144,13,'Iron')
    gear(b,(-31,-13,64),(9,6,-13),52,19)
    gear(b,(41,5,62),(-5,11,23),34,13,'Pitted')
    coil(b,(6,40,59),(0,90,2),11,111,turns=6)
    bolt(b,(57,-46,43),(5,82,-10),88)
    bolt(b,(4,2,86),(87,0,-49),54,.88)
    for i in (-1,1):
        with b.at((35*i,0,43),(0,7*i,0)):
            for j in range(2):
                loop=[(j*4+sin(t)*2,-3+cos(t)*59,44*sin(t)) for t in evenly(30)]
                b.stroke(loop,1.9,'Rust',8,True)
    b.stroke([(-33,0,81),(-18,-29,107),(6,-26,105),(34,-6,86)],2.7,'Pitted')
def plates(b):
    b.grip((0,0,33),20,2.6,(-8,-27,-6),'pair',hands=108)
    for i in range(6):
        w=b.rng.uniform(65,110);d=b.rng.uniform(26,48)
        with b.at((b.rng.uniform(-9,9),b.rng.uniform(-10,10),i*9.5+5),(0,0,b.rng.uniform(-17,21))):
            points=[(-w+7,-d+3),(-w*.54,-d),(-w*.5,-d+4),(-w*.31,-d+1),(w-9,-d),(w,-d+13),(w-6,9),(w-15,d),(w*.38,d-4),(-w+9,d),(-w,1)]
            b.prism(points,-4.8,4.8,('Rust','Iron','Pitted')[i%3],.95)
            for j in range(3):
                x=b.rng.uniform(-w*.64,w*.75)
                b.plate((x,-d*.97,4.67),(b.rng.uniform(7,28),1.6,.6),'Steel',.19)
    for s in (-1,1):
        with b.at((s*34,0,29),(0,90,0)):
            b.stroke([(x,y,0) for x,y in rounded(62,115,10)],2,'Gun',8,True)
def ingot(b):
    b.grip((0,0,19),21,3.1,(-14,144,-11),'pair',hands=84)
    b.loft([[(x,y,z) for x,y in rounded(w,d,r)] for w,d,r,z in [(164,76,6,0),(169,81,7,3),(153,66,8,35),(146,58,8,39)]],'Machined',1.1)
    for j in range(6):b.plate((51+j*3,0,39.12),(1.3,46,.55),'Nickel',.23)
    b.sticker('serial',(-11,0,39.21),91,39,(-90,0,0))
    for j in range(6):
        b.plate((j*5-69,-37.32,16),(2,1.2,19),'DarkSteel',.28,(-13,0,0))
def pcb(b):
    b.grip((0,-5,2),16,.11,(-58,170,-7),'pair',hands=68)
    b.plate((0,0,2),(135,85,3.4),'Pcb',.62,rad=4)
    for x in (-60,60):
        for y in (-35,35):
            b.tube((x,y,3.91),4,2,1,'Gold',b=.14,n=16)
            b.drum((x,y,3.91),2,.5,'Gasket',n=16)
    for side in (-1,1):
        for i in range(17):
            y=(i-8)*1.58
            tx=side*(21+abs(i-8)*2.65)
            b.stroke([(side*9,y,3.91),(tx,y,3.91),(tx+side*7,y+6,3.91),(side*53,y+6,3.91)],.153,'Gold' if i%4==0 else 'Green',6)
            b.drum((side*53,y+6,3.94),.51,.59,'Nickel',b=.11,n=9)
    for i in range(29):b.plate((-42+i*2.84,-38,3.87),(1.91,8,.35),'Gold',.11)
    for x,y,s in [(-6,4,1),(32,13,.63),(-40,-17,.56),(-38,22,.55)]:
        with b.at((x,y,4),scale=(s,)*3):
            b.plate((0,0,2.7),(27,27,5.4),'Rubber',1.1,rad=2)
            for k in range(4):
                with b.at(r=(0,0,90*k)):
                    for j in range(13):
                        b.plate((j*1.72-10.32,14.7,1.2),(.85,3.9,.8),'Zinc',.17,(-26,0,0))
            b.sticker('serial',(0,0,5.53),23,12,(-90,0,0))
            b.drum((-10,-10,5.41),1.22,.3,'White',b=.08,n=12)
    for x in (-43,-29,-15,-1,13):
        b.drum((x,33,10.1),4.2,12,'Blue',b=.61,n=22)
        b.drum((x,33,16.3),3.6,.56,'Nickel',b=.19,n=22)
        for j in (-45,45):b.plate((x,33,16.62),(.4,6,.17),'Iron',.06,(0,0,j))
    for x in (26,36,46):
        for y in (-23,-17,-11):
            b.plate((x,y,5.24),(6.4,3.8,3),'Kraft',.38)
            for side in (-1,1):b.plate((x+side*2.62,y,5.37),(1.53,4.1,3.16),'Nickel',.25)
    b.plate((51,32,8),(21,13,9),'Cream',1)
    for j in range(7):b.plate((43+j*2.6,32,12.41),(1.4,6,.55),'Gasket',.18)
def fuse(b):
    b.grip(origin,13,.064,(-8,127,-33),'palm',(0,0,90))
    b.tube(origin,11.8,10.57,86,'Glass',b=.34,n=56)
    for s in (-1,1):
        with b.at((0,0,42*s),(90*(1-s),0,0)):
            b.turned(origin,[(12.6,-12),(13.1,-11.3),(13,5),(11.8,6),(8,6),(7.5,7)],'Nickel',n=48,b=.32)
            b.ring((0,0,-9),12.8,.66,'Gun')
            b.drum((0,0,7.6),5,3,'Brass')
            b.plate((0,0,14),(9,2.2,13),'Copper',.55)
            b.drum((0,0,-13),6,6,'Brass')
    b.spiral(origin,3,.62,42,11,'Jacket',n=16,k=6)
    for s in (-1,1):b.rod((3,0,21*s),(0,0,31*s),.62,'Copper',9)
    b.band('hazard',(0,0,19),11.98,12.6,2.18,-15)
def build(b,key):
    if key=='FuelJerrycan':jerrycan(b)
    elif key=='Scrap':scrap(b)
    elif key=='Gears':
        b.grip((0,0,16),18,.93,(-49,156,0),'pair',hands=65)
        gear(b,(-14,0,11),origin,58,24);gear(b,(19,3,33),(4,-12,28),39,18,'Iron')
    elif key=='Spring':
        b.grip(origin,22,.35,(-18,145,10),'palm',(0,0,90));coil(b,origin,origin,23,131,turns=10)
    elif key=='Pipe':
        b.grip((0,0,-49),21,1.19,(-49,146,23),'palm',(0,0,90));pipe(b,origin,origin,268)
    elif key=='MetalFragments':plates(b)
    elif key=='HQM':ingot(b)
    elif key=='CircuitBoard':pcb(b)
    elif key=='ElectricFuse':fuse(b)
    else:return False
    return True
