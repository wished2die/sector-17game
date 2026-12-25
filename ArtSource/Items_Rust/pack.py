"""Convert downloaded and Cycles-baked PBR signals to Unity HDRP texture sets.
Run bake.py and fetch.py first. Pillow and NumPy required.
"""
import numpy as np
from PIL import Image,ImageDraw
from materials import *
import random,sys
cache=root/'Build/ItemsQA/sources'
textures.mkdir(parents=True,exist_ok=True)
N=2048
def sat(x):return np.clip(x,0,1)
def read(file):
    return np.asarray(Image.open(cache/file).convert('RGB').resize((N,N)),np.float32)/255
def signal(name):
    fields=read(name+'_EMIT.png')
    return (*((fields-.5)*8).transpose(2,0,1),read(name+'_NORMAL.png'))
def scratches(seed,count):
    rng=random.Random(seed)
    spec=Image.new("L",(N,N))
    d=ImageDraw.Draw(spec)
    for i in range(count):
        x,y=rng.uniform(0,N),rng.uniform(0,N)
        u=rng.betavariate(.7,3)*227+3
        v=rng.uniform(-3.14,3.14)
        for a in range(rng.choice((1,1,1,1,2,4,6))):
            d.line((x,y,x+u*np.cos(v),y+u*np.sin(v)),fill=rng.randrange(45,235),width=rng.choice((1,1,1,1,2,3)))
            x+=rng.uniform(-4,4);y+=rng.uniform(-4,4)
            u*=rng.uniform(.5,1.3);v+=rng.uniform(-.026,.026)
    return np.asarray(spec,np.float32)/255
def normalmap(n,strength,extra=None):
    v=n*2-1
    v[:,:,:2]*=strength
    if extra is not None:
        dy,dx=np.gradient(extra)
        v[:,:,0]-=dx
        v[:,:,1]+=dy
    return (v/np.maximum(np.linalg.norm(v,axis=2,keepdims=True),.0001))*.5+.5
def rgb(v):return v[:,:,None]*np.ones(3,np.float32) if v.ndim==2 else v
def mix(a,b,t):return a+(b-a)*t[:,:,None]
def color(s):return np.array([int(s[i:i+2],16) for i in (0,2,4)],np.float32)/255
def save(name,base,nor,metal,occ,smooth,png=False):
    channels=np.broadcast_arrays(metal,occ,0.,smooth,np.zeros((N,N),np.float32))
    mask=np.stack(channels[:4],axis=2)
    for role,field in [('Base',rgb(base)),('Normal',nor),('Mask',mask)]:
        assert field.shape[:2]==(N,N) and np.isfinite(field).all()
        data=(sat(field)*255+.5).astype(np.uint8)
        im=Image.fromarray(data)
        ext='.jpg' if role=='Base' and not png else '.png'
        path=textures/(name+'_'+role+ext)
        if ext=='.jpg':im.save(path,quality=96,subsampling=0)
        else:im.save(path,compress_level=4)
    print('PACKED',name,flush=True)
def source(id):
    a=read(id+'_Diffuse.jpg')
    n=read(id+'_nor_gl.jpg')
    ao,r,m=read(id+'_arm.jpg').transpose(2,0,1)
    return a,n,ao,r,m
def natural(name,id,target,strength,mono):
    a,n,ao,r,m=source(id)
    grey=a.mean(axis=2)
    g=grey/np.maximum(.05,grey.mean())
    t=color(target)
    scaled=.75*(g[:,:,None]-1)+1
    base=(a-a.mean(axis=(0,1)))*.4*(1-mono)+scaled*t
    if name=='Gauze':
        # Interleaved wet-spun threads about a millimetre apart, sampled over the cotton scan.
        x,y,z,_=signal('Fibre')
        u=np.arange(N,dtype=np.float32)*np.float32(2*np.pi*131/N)
        warp=np.sin(u[None,:]+.34*x+.075*z)
        weft=np.sin(u[:,None]+.28*y+.08*z)
        ridge=np.maximum(warp,weft)
        holes=sat((-warp-.12)*2)*sat((-weft-.12)*2)
        stain=sat(-x*1.25-.27)
        base=base*(.905+.075*ridge-.47*holes-.11*stain)[:,:,None]
        base[:,:,2]-=stain*.065
        n=normalmap(n,.89,ridge*.67-holes*.88)
        ao=ao*(.94-holes*.57)
    if name=='Oxide':
        base=a*.27+scaled*color('814631')*.48+color('412f27')*.25
        m=sat((.44-(a[:,:,0]-a[:,:,2]))*1.65)*.82
    elif name=='Steel':
        hair=scratches(942,1340)
        base=mix(base,color('e6e2d9'),hair*.59)
        r=sat(r*.72-hair*.41)
        m=sat(m*.86+.17+hair*.22)
    elif name=='Coal':
        m=sat(.42+g*.31)
    else:m=0.
    save(name,base,normalmap(n,strength),m,ao,1-r)
def paint(name,tint):
    x,y,z,n=signal('Lacquer')
    a,r,ao,s,m=source('rusty_painted_metal')
    old,metal,_,_,_=source('metal_plate_02')
    grain=scratches(165,2370)
    dark=sat((.73-ao)*3+(s-.8)*.21+x*.06)
    wear=sat((.88-ao)*2.12+dark*.55+grain*1.12-.12)
    pits=sat((.68-ao)*5+grain*.32)
    under=mix(old*.83+.24,a,pits)
    base=mix(color(tint)*(1+(x*.062+y*.04+z*.024)[:,:,None]),under,wear)
    base=mix(base,old,dark*.36)
    nor=normalmap(mix(n,r,wear*.65),.74,-wear*.38-grain*.3)
    save(name,base,nor,wear*(1-pits*.94),ao*.7+.3,.55-y*.06-z*.035+wear*.15-pits*.46)
def manufactured(name,field,baseval,hi,slope,strength,metal):
    x,y,z,n=signal(field)
    scratch=scratches(17,920 if name=='Turned' else 340)
    base=baseval+(x*.45+y*.25+z*.2)*slope+scratch*.05
    smooth=hi+x*.06-y*.07-z*.023-scratch*.21
    if name=='Glass':smooth=.84+x*.06-y*.037-z*.016-scratch*.12
    if name=='Turned':
        lines=np.sin(np.arange(N)[:,None]*np.pi*.67+y*.37).astype(np.float32)
        base+=lines*.021
        smooth+=lines*.08
    save(name,base,normalmap(n,strength,-scratch*.29),metal,1.-sat(-x-.3)*.07,smooth)
def tissue(name):
    x,y,z,n=signal('Tissue')
    veins=sat((.29-np.abs(x+.32*y))*5.2)
    ns=normalmap(n,.48,veins*.18)
    if name=='Marble':base=.84+x*.12+z*.032+veins*.09
    if name=='Muscle':
        base=mix(color('862f2b')*(1+(.23*x+.09*z)[:,:,None]),color('d6907b'),veins*.87)
    if name=='Grill':
        base=mix(color('79442a')*(1+(.31*x+.29*y+.16*z)[:,:,None]),color('cf8655'),veins*.36)
        ns=normalmap(n,.77,veins*.24)
    save(name,base,ns,0.,.94+x*.11+z*.07,.57-y*.14-z*.08)
if __name__=='__main__':
    jobs=[]
    for args in [('Steel','metal_plate_02','c9c7c2',.63,.69),('Oxide','rusty_metal_02','ae6539',.74,.22),
            ('Timber','rough_wood','be9c77',.64,.25),('Ash','fine_grained_wood','c09b74',.81,.65),
            ('Bark','bark_brown_02','79614a',.92,.1),('Canvas','rough_linen','d9d9d6',.81,1.),
            ('Gauze','cotton_jersey','e6e5e2',1.18,.92),('Hide','brown_leather','be9983',.95,.58),
            ('Granite','rock_face_03','89847c',.97,.34),('Coal','dark_rock','9b9993',.81,.88)]:
        jobs.append((natural,args))
    for args in [('Scarlet','9e251a'),('Olive','646348'),('BlackPaint','37393a'),('BoneWhite','e2d9be')]:jobs.append((paint,args))
    for args in [('Turned','Turned',.885,.61,.087,.33,1.),('Glass','Glass',.95,.82,.039,.41,0.),
                 ('Polymer','Polymer',.87,.52,.094,.72,0.),('Paper','Fibre',.893,.32,.11,.44,1.)]:
        jobs.append((manufactured,args))
    for name in ('Marble','Muscle','Grill'):jobs.append((tissue,(name,)))
    for fn,args in jobs:
        if len(sys.argv)==1 or args[0] in sys.argv:fn(*args)
