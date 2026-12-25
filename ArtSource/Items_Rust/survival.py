from forge import *

def stone(b,ore=False):
    b.grip((0,0,45),38,1.96,(12,166,-4),'pair',hands=84)
    def surface(t,phi):
        q=V((cos(t)*cos(phi),sin(t)*cos(phi),sin(phi)))
        h=noise.noise(q*2.7+V((2,0,1)))*.16+noise.noise(q*8)*.055+noise.noise(q*19)*.027
        p=V((ce(q.x,.77)*93,ce(q.y,.8)*68,ce(q.z,.81)*70))*(1+h)
        p.z+=.118*p.x+.117*p.y
        p.y+=.104*p.x+3.1*sin(q.z*5)
        p.z=max(-42+(q.z+1)*1.3,min(p.z,52+.08*p.x-.21*p.y))+42
        p.x=min(78+p.z*.033-.28*p.y,p.x)
        return p
    n,h=(19,12) if b.low else (66,37)
    b.loft([[surface(a,(i/h-.5)*(pi-.14)) for a in evenly(n)] for i in range(h+1)],'Coal' if ore else 'Granite',smooth=True)
    if ore:
        for index in range(5):
            path=[]
            for j in range(46):
                t=-.95+j*.049
                a=-2.71+index*.8+.3*sin(t*4)+.04*cos(t*31)
                path.append(surface(a,t))
            b.stroke(path,[1.78+1.31*sin(j*.46)**2 for j in range(len(path))],'Ore' if index%2 else 'Copper',7)
            for i in range(2,44,5):
                p=path[i]
                b.ball(p,(b.rng.uniform(3,8),4.6,5),'Ore' if i%2 else 'Iron',9,6,r=(i*8,i*24,i*13),expo=.52)
def twig(b):
    b.grip((-48,-2,18),15,.38,(-55,-26,0),'stick')
    path=[(-212,1,16),(-204,0,16),(-162,4,18),(-125,6,16),(-70,-2,17),(-21,-3,18),(18,1,16),(62,8,22),(108,5,21),(142,3,26),(176,-4,25),(184,-6,25)]
    radius=[16,16.3,16.8,15.2,15,14,15.5,13,13.2,11.3,9.3,8.2]
    b.stroke(path,radius,'Bark',24,flat=.87)
    for x,y,z in (path[0],path[-1]):
        s=1 if x>0 else -1
        b.drum((x+s*.2,y,z),6.8 if s>0 else 13.2,2.4,'Split','x',.65,19)
        for i in range(3):b.rod((x,y+i*1.6,z+i),(x+s*(5+i*2.6),y+3+i,z+4+i),1.86,'Split',8,r2=.26)
    b.stroke([(49,7,19),(59,15,26),(70,35,34),(92,58,39),(121,67,40)],[11,10,7,5.6,3.8],'Twig',14)
    b.rod((120,67,40),(123,67,40),3.7,'Ash')
    b.stroke([(-124,2,16),(-112,-14,20),(-112,-27,24)],[12,9,5],'Twig',18)
    b.rod((-113,-27,24),(-113,-30,25),5,'Split')
    if not b.low:
        for j in range(17):
            t=b.rng.uniform(0,tau);i=b.rng.randrange(1,8)
            b.stroke([(x,y+radius[k]*.88*cos(t),z+radius[k]*.89*sin(t)) for k,(x,y,z) in enumerate(path[i:i+4],i)],1.26,'Twig' if j%4 else 'Wood',6)
def splitwood(b,p,r,L,R,seed):
    with b.at(p,r):
        n=6 if b.low else 19
        section=[(R*(.94+.043*cos(13*a+seed))*cos(a),R*(.94+.027*sin(17*a+seed))*sin(a)) for a in [(.15+i/n*.69)*pi for i in range(n+1)]]
        profile=section+[(.16*R,.26*R),(.07*R,.24*R),(-.035*R,.08*R),(-.09*R,.07*R),(-.15*R,.21*R)]
        # form a piece of split timber around its original radial centre
        profile=section+list(reversed(profile[n+1:]))
        loops=[]
        for j in range(7):
            x=L*(j/6-.5)
            loops.append([(x+(sin(i*13+seed)*4.5 if j in (0,6) else 0),y+1.9*sin(j*2.2+i*.4+seed),z+1.8*cos(j+i*2+seed)) for i,(y,z) in enumerate(profile)])
        b.loft(loops,'Split')
        bark=[]
        for path in loops:
            side=path[:n+1]
            bark.append([(x,y*1.047,z*1.047) for x,y,z in side]+[(x,y*.984,z*.985) for x,y,z in reversed(side)])
        b.loft(bark,'Bark',.39)
        if not b.low:
            for j in range(5):
                a=b.rng.uniform(.19,.81)*pi
                at=b.rng.uniform(.15,.6)*R
                start=L*.5*b.rng.choice((-1,1))
                b.rod((start,at*cos(a),at*sin(a)),(start+b.rng.uniform(-12,11),at*cos(a)+2,at*sin(a)-2),1.47,'Ash',8,r2=.23)
def wood(b):
    b.grip((0,0,78),52,3.9,(2,164,1),'pair',hands=158)
    for j,(y,z,angle,ln,rad) in enumerate([(-38,53,140,365,53),(41,47,-147,377,56),(0,28,21,393,47),(-41,83,46,342,58),(14,77,1,371,56),(51,93,-75,374,52)]):
        splitwood(b,((j-3)*3,y,z),(angle,cos(j)*2,sin(j)*2.5),ln,rad,j)
    for x in (-103,98):
        for j in range(3):
            b.stroke([(x+j*5.5+3*cos(t*2),90*ce(cos(t),.86),72+70*ce(sin(t),.82)) for t in evenly(30)],3.5,'String' if j!=1 else 'Tanned',8,True)
        b.ball((x+4,-84,97),(11,11,10),'String',14,8)
        b.stroke([(x+3,-84,97),(x+18,-96,82),(x+8,-103,57)],2.8,'String',8)
def pelt(b):
    b.grip((0,0,45),30,1.3,(5,167,4),'pair',hands=123)
    for i in range(3):
        with b.at((0,-35+35*i,43+sin(i)*28),(0,89+i,i*6)):
            n=24 if b.low else 65
            rings=[]
            for j in range(8):
                edge=[]
                for a in evenly(n):
                    radius=34+sin(5*a+2*j)*2.05+cos(3*a+1)*1.27
                    z=(j/7-.5)*270
                    if j in (0,7):z+=sin(a*16+1)*5+3.2*cos(a*7)
                    edge.append((*arc(radius,a),z))
                rings.append(edge)
            b.loft(rings,'Tanned' if i==1 else 'Leather',smooth=True)
            for s in (-1,1):
                b.stroke([(*arc(4+j*.24,j*.196),s*136) for j in range(122)],1.32,'Boot',7)
    for x in (-78,74):b.tube((x,0,52),68,61,24,'Strap','x',b=1.42)
    b.sticker('inventory',(0,-71,45),76,32,(8,0,0))
def bone(b):
    b.grip((-34,1,21),15,.45,(7,165,-42),'stick')
    b.stroke([(-146,3,32),(-126,0,34),(-99,-1,31),(-40,0,24),(-4,-2,19),(46,-3,19),(95,1,24),(124,3,28),(132,4,31)],[27,23,17,14.1,13.4,14.3,15.5,23,27],'Bone',36)
    for s in (-1,1):
        for j in (-1,1):b.ball((s*135,j*15,29),(24+j*2,17.4,25),'Bone',26,15,(17*j,22*s,0),expo=.85)
        b.ball((s*132,1,32),(25,23,21),'Bone',24,16)
def knife(b,bone):
    # Grip at the centre of the braid with the blade facing Unity +Z.
    b.grip(origin,16,.224,(-60,-36,3),'knife',(0,0,90))
    with b.at(r='y'):
        b.turned(origin,[(11,-69),(16,-61),(15,-47),(14,25),(17,48),(10,59)],'Bone' if bone else 'Ash',n=23,b=1.26)
        for j in range(11):
            b.tube((0,0,-52+9.2*j),16.7 if j not in (0,10) else 17.1,13.36,9.8,'Leather' if j%4 else 'Boot',(4,1.3*sin(j),0),.74,n=24)
        b.spiral(origin,16.78,1.22,86,5,'String',n=24,k=6)
        b.tube((0,0,50),20,9,10,'Pitted',n=13,b=1.24)
        def edge(x,y,z,offset):
            return [(offset+x*xx,y*yy,z) for xx,yy in ((-1,0),(-.57,-.56),(.22,-1),(.89,-.42),(1.,0),(.72,.58),(.15,.91),(-.64,.51))]
        sections=[(16,6,47,0),(24,9,62,-4),(22,8,81,-2),(20,6,103,-2.5),(19,5,119,1),(15,5,142,5),(11,4,164,5),(6,2,181,4),(.7,.61,202,2)]
        if not bone:
            sections=[(w+2.6*sin(i),y*1.34,z,x) for i,(w,y,z,x) in enumerate(sections)]
        b.loft([edge(*s) for s in sections],'Bone' if bone else 'Flint',.63)
        b.stroke([(x-w,0,z) for w,y,z,x in sections],1.28,'Chalk' if bone else 'Granite',7)
        for i in range(16):
            b.stroke([(-19+i*.55,-1,65+i*5),(-8+i*.31,-5,65+i*5+4),(2+i*.31,-5.7,66+i*5+6)],[1.23,.7,.25],'Tanned' if bone else 'Granite',6)
def ring(b):
    b.grip((0,0,5),10,.024,(-64,160,1),'card')
    profile=[(10.2,-4.7),(12.3,-4.7),(13.7,-3.3),(14,0),(13.7,3.3),(12.3,4.7),(10.2,4.7),(9.5,3.55),(9.5,-3.55)]
    b.turned((0,0,5),profile,'Jade',n=96,b=.46,loop=True,smooth=True)
    for z in (2,8):b.ring((0,0,z),13.56,.31,'Brass',n=64,k=8)
    for j in range(18):
        with b.at(r=(0,0,j*20)):
            b.stroke([(-1.09,-13.94,3),(0,-14,6.6),(1.2,-13.94,4.25)],.167,'Moss' if j%3 else 'Gold',6)
def build(b,key):
    if key=='Stone' or key=='MetalOre':stone(b,key=='MetalOre')
    elif key=='Stick':twig(b)
    elif key=='Wood':wood(b)
    elif key=='Leather':pelt(b)
    elif key=='Bone':bone(b)
    elif key in ('StoneKnife','BoneKnife'):knife(b,key=='BoneKnife')
    elif key=='SCP714':ring(b)
    else:return False
    return True
