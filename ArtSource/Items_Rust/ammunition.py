from forge import *

def projectile(b,bolt=False,length=None,scale=1):
    """Model origin is the exact hit point for both in-flight and recoverable shafts."""
    length=length or (450 if bolt else 700)
    m='DarkSteel' if bolt else 'Ash'
    with b.at(r='y',scale=(scale,)*3):
        b.turned(origin,[(3.7,-length),(4.1,-length+12),(4.3,-63),(4,-46)],m,b=.26,n=16)
        b.turned(origin,[(4.7,-57),(5.4,-53),(5.2,-37),(7,-36),(5,-22),(.47,0)],'Machined',n=16,b=.16)
        for i in range(3):
            with b.at(r=(0,0,i*120)):
                b.panel([(3,-43),(14,-46),(11,-32),(1.6,-7)],1.26,'Blued',.33)
                b.panel([(13,-43),(13,-46),(15,-47),(11.3,-31),(3,-9)],1.55,'Edge',.23)
                z=-length+28
                b.panel([(3,z),(18,z+7),(17,z+31),(10,z+62),(4,z+74)],1.12,'Orange' if i==0 else 'Ivory',.34)
                b.panel([(5,z+10),(16,z+12),(16,z+16),(5,z+14)],1.42,'Crimson',.09)
        b.drum((0,0,-length+6),5.2,12,'Gasket',n=16,b=1)
        for j in (20,103,109):
            b.drum((0,0,-length+j),4.68,4,'Red' if j==109 else 'Brass',n=16,b=.25)

def carton(b,w,d,h,key,stock,inside='Kraft'):
    for side in (-1,1):
        b.plate((side*(w-1.6)/2,0,h*.5),(1.7,d,h),stock,.48)
        b.plate((0,side*(d-1.5)/2,h*.5),(w,1.56,h),stock,.46)
        b.plate((0,side*(d-1.54)/2,h-.7),(w,2.1,1.54),inside,.54)
        with b.at((side*w*.5,0,h),(0,side*27,0)):
            b.plate((0,0,h*.22),(1.62,d-4,h*.44),inside,.52)
            b.plate((0,0,h*.44),(1.78,d-5,.9),'Paper',.34)
    b.plate((0,0,1.8),(w,d,3.2),inside,.64)
    with b.at((0,d*.5,h),(-34,0,0)):
        b.plate((0,0,d*.45),(w,1.64,d*.92),stock,.48)
        b.plate((0,0,d*.89),(w,1.95,1.3),'Paper',.43)
        b.plate((0,0,d*.935),(w*.75,1.36,d*.19),inside,.52,(15,0,0))
        b.sticker(key,(0,-.96,d*.448),min(w*.83,d*1.52),d*.69)
    b.sticker(key,(0,-d*.5-.13,h*.5),min(w*.85,h*1.71),h*.81)
    b.sticker('service',(0,d*.5+.15,h*.48),min(w*.61,h*1.5),h*.63,(0,0,180))
    for i in range(2):
        b.plate((0,-d*.5-.13,h*(.05+.9*i)),(w*.98,.18,h*.03),'Paper',.04)
def cartridge(b,key,r,z):
    n=18 if not b.low else 9
    shell=key=='12Gauge'
    h=z*(.36 if shell else .68 if key in ('9mm','Heavy') else .73)
    b.turned(origin,[(r,0),(r,.91),(r*.86,1.21),(r*.86,2.1),(r,2.6),(r,h*.8),(r*.69 if h>32 else r,h*.941),(r*.68 if h>32 else r*.99,h)],'Brass',n=n,b=.0)
    if shell:
        b.turned(origin,[(r*.98,h),(r*.99,z-2),(r*.92,z),(r*.76,z-.72)],'Crimson',n=24,b=.14)
        b.ring((0,0,z-1.7),r*.93,.47,'Red',n=20,k=5)
        for i in range(4):
            b.plate((0,0,z-.47),(r*1.72,.5,.61),'CardRed',.14,(0,0,i*45))
        b.drum((0,0,.8),r*1.066,1.6,'Gold',n=18,b=.16)
    else:
        rr=r*(.625 if h>32 else .89)
        tip=key in ('9mm','Heavy')
        b.turned(origin,[(rr,h-.8),(rr,h+1.3),(rr*.92,h+(z-h)*.45),(rr*.62 if tip else rr*.58,h+(z-h)*.76),(rr*(.48 if tip else .116),z-.9),(.3,z)],'Jacket',n=n,b=0,smooth=True)
        if not b.low:b.drum((0,0,h-.3),rr*1.082,1.3,'Gold',n=n,b=.13)
def ammo(b,key):
    r,z,nx,ny,label,stock={'9mm':(5.2,31,5,4,'light','CardBlue'),'Heavy':(6.6,45,4,3,'heavy','Canvas'),
         '556':(5.1,59,5,4,'carbine','CardGreen'),'12Gauge':(10,66,5,2,'shell','CardRed'),
         'Precision':(6.26,73,5,2,'precision','Graphite')}[key]
    pitch=r*2+1.6;w=nx*pitch+6;d=ny*pitch+7;h=z*(.51 if key=='12Gauge' else .63)+1
    b.grip((0,0,h*.46),min(d*.46,24),.32,(-16,164,-6),'pair',hands=w*.5)
    carton(b,w,d,h,label,stock)
    for i in range(nx):
        for j in range(ny):
            with b.at(((i-(nx-1)*.5)*pitch,(j-(ny-1)*.5)*pitch,3.3+b.rng.uniform(.05,1.61)+(z*.18 if key=='12Gauge' and i==1 and j==0 else 0)),(1.3*cos(j),1.2*sin(i),i*13+j*42)):
                cartridge(b,key,r,z)
    for i in range(nx-1):b.plate(((i-(nx-2)*.5)*pitch,0,h*.5),(.7,d-5,h*.92),'Kraft',.23)
    for i in range(ny-1):b.plate((0,(i-(ny-2)*.5)*pitch,h*.5),(w-5,.76,h*.92),'Kraft',.28)
def quiver(b,key):
    harpoon=key=='Harpoons';dart=key=='Darts'
    h=247 if dart else 560 if harpoon else 700
    b.grip((0,0,-h*.075),19,.6,(-62,149,-36),'palm',(90,0,0))
    num=3 if harpoon else 6
    for i in range(num):
        a=tau*i/num
        with b.at((*arc(15 if not harpoon else 13,a),h*.5-b.rng.uniform(0,h*.057)),(-.82*sin(a),.82*cos(a),i*60)):
            if not harpoon:
                with b.at(r=(-90,0,0)):projectile(b,bolt=dart,length=h,scale=1)
            else:
                b.drum((0,0,-h*.54),6,h*.92,'Blued',b=.62,n=16)
                b.turned(origin,[(7,-79),(9,-67),(7,-42),(.35,0)],'Steel',n=24,b=.37)
                b.panel([(1,-22),(18,-86),(6,-67),(0,-55)],4,'Machined',.73)
                b.tube((0,0,-h+23),8.36,5,46,'Rubber',n=20)
                b.ring((0,0,-h),8.26,2.3,'Chrome','y',18,6)
    b.tube((0,0,-.08*h),25,21,.29*h,'Leather',n=32,b=.97)
    for s in (-1,1):
        b.tube((0,0,h*(-.08+s*.13)),28,23,13,'Tanned',n=32,b=.97)
        b.ring((0,0,h*(-.08+s*.13)),28,1.3,'String')
    b.band('inventory',(0,0,-.08*h),25.18,26,1.89)
def otherpack(b,key):
    if key=='Nails':
        b.grip((0,0,21),25,.4,(-19,166,0),'pair',hands=40)
        carton(b,83,56,41,'nails','Kraft')
        for i in range(6):
            for j in range(4):
                z=b.rng.uniform(54,73)
                with b.at(((i-2.5)*12,(j-1.5)*12,2),(b.rng.uniform(-6,6),b.rng.uniform(-5,5),0)):
                    b.drum((0,0,z*.5),2.1,z,'Iron',n=10,b=.27)
                    b.drum((0,0,z),5.3,1.98,'Machined',n=12,b=.41)
                    b.ring((0,0,z+1),3.7,.24,'Steel',n=12,k=5)
    else:
        fuel=key=='Fuel'
        b.grip((0,0,79),30,.71,(1,147,-5),'palm',(0,0,90))
        b.turned(origin,[(26,0),(30,5),(30,133),(28,143),(23,150),(12,157),(11,172)],'MedRed' if fuel else 'Olive',n=48,b=1.4)
        b.tube((0,0,6),32,26,12,'Gun',b=1.45)
        for z in (16,125,133):
            b.tube((0,0,z),30.9,29,4.2,'Amber' if not fuel else 'Machined',b=.57)
        b.band('tank' if fuel else 'charge',(0,0,72),30.15,61 if fuel else 33,1.86)
        b.ribcap((0,0,171),13,18,'Gasket',count=32)
        if fuel:
            b.tube((0,0,180),9,4,9,'Brass',b=.65)
            b.spiral((0,0,184),8,.76,9,4,'Gold')
            b.plate((0,0,172),(38,9,5),'Red',1.8)
        else:
            for i in range(6):
                with b.at(r=(0,0,i*60)):b.plate((0,-30.4,39),(11,2.2,27),'Steel',.86)
            b.drum((0,0,175),10,14,'Orange',b=1.2)
def build(b,key):
    if key in ('Arrow','Bolt'):
        projectile(b,key=='Bolt');b.grip((0,209,0),6,.073,(-30,4,-8),'torch')
        return True
    if not key.startswith('Ammo_'):return False
    name=key[5:]
    if name in ('Arrows','Harpoons','Darts'):quiver(b,name)
    elif name in ('Nails','Charge','Fuel'):otherpack(b,name)
    else:ammo(b,name)
    return True
