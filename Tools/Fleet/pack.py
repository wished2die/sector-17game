"""Construct tiling HDRP material channels from Poly Haven scans. Requires numpy, pillow."""
from pathlib import Path
import numpy as np
from PIL import Image
folder=Path('Assets/Textures/Vehicles')
def read(name,kind='Diffuse'):
    return np.asarray(Image.open(folder/f'{name}_{kind}.jpg').convert('RGB' if kind in ('Diffuse','nor_gl') else 'L'),np.float32)/255
def save(name,data):
    Image.fromarray(np.uint8(np.clip(data*255,0,255))).save(folder/(name+'.png'),compress_level=2)
def mask(name,m,a,s):
    save(name+'_Mask',np.stack([a*0+m,a,a*0+.5,a*0+s],axis=-1))
r,p,g='rusty_metal_04','rusty_painted_metal','green_metal_rust'
for name,source,k in [('Rust',r,1),('Rubber','rubber_tiles',0),('Canvas','denim_fabric',0)]:
    mask(name,read(source,'Metal') if k else 0,read(source,'AO'),1-read(source,'Rough'))
rust=read(r)
patina=read(g)
luma=read(p).mean(2)
# Use a second scan at an offset for chipping and varied edges around oxidation.
pits=np.roll(rust.mean(2).T,317,axis=1)
wear=np.clip((.157-pits+.35*(.32-patina[:,:,1])+.22*(.28-luma))*23,0,1)
oil=np.clip((.163-np.mean([np.roll(luma,i,axis=0) for i in range(0,153,6)],0))*15,0,1)
for name,tint in [('Mustard',[.82,.48,.12]),('Verdigris',[.19,.47,.45]),('Ivory',[.75,.71,.56]),('Gunmetal',[.21,.23,.22]),('OxBlood',[.52,.115,.055]),('Olive',[.32,.37,.19]),('Cobalt',[.17,.27,.39])]:
    paint=np.array(tint,dtype=np.float32)*(.476+patina[:,:,1]*1.15+.315*pits)[:,:,None]
    save(name,(paint*(1-wear[:,:,None])+rust*wear[:,:,None])*(1-.38*oil[:,:,None]))
mask('Paint',.08+.68*wear*read(r,'Metal'),read(p,'AO'),.631-.37*wear+.14*oil)
save('Paint_Normal',read(g,'nor_gl')*(1-wear[:,:,None])+read(r,'nor_gl')*wear[:,:,None])
grime=np.clip((1-read(g,'AO'))*2.7+.25*wear+.19*oil,0,1)
save('Glass',np.stack([.21+.42*grime,.32+.33*grime,.35+.21*grime,.068+.243*grime],axis=-1))
mask('Glass',0,1-.16*grime,.88-.39*grime)
save('Glass_Normal',np.array([.5,.5,1])+.09*(read(g,'nor_gl')-[.5,.5,1]))
save('Steel',np.repeat((.276+.612*rust.mean(2))[:,:,None],3,axis=2))
mask('Steel',.72,read(r,'AO'),.399+.46*(1-read(r,'Rough')))
# UV instrument sheet. Four 512 px columns for circular inserts, two 1024 px columns for labels.
from PIL import ImageDraw, ImageFont
from math import sin,cos,pi
atlas=Image.new("RGB",(2048,2048),(31,31,28))
draw=ImageDraw.Draw(atlas)
ivory=(228,222,193)
orange=(232,104,39)
def label(p,s,size,color=ivory):
    draw.text(p,s,font=ImageFont.truetype("consolab.ttf",size),fill=color,anchor="mm")
for i in range(8):
    x,y=256+i%4*512,256+i//4*512
    def point(a,r):
        return x+r*sin(a),y-r*cos(a)
    for r,c in [(254,(72,70,62)),(247,(155,145,124)),(239,(22,24,24))]:
        draw.ellipse([x-r,y-r,x+r,y+r],fill=c)
    for tick in range(41):
        a=(tick-20)*.117
        col=ivory if tick<33 else orange
        draw.line([point(a,218),point(a,191 if tick%5==0 else 205)],fill=col,width=6 if tick%5==0 else 3)
        if tick%5==0:label(point(a,163),str(tick//5*[1,20,10][i%3]),32,col)
    label((x,y-50),["RPM x1000","km/h","TEMP C"][i%3],25)
    label((x,y+105),"042163",30)
    a=[-1.728,-2.324,.86][i%3]
    draw.polygon([point(a,202),point(a+1.57,9),point(a,-53),point(a-1.57,9)],fill=orange)
    draw.ellipse([x-21,y-21,x+21,y+21],fill=(88,81,69),outline=ivory,width=3)
for j,s in enumerate(["FM  103.7   ST","HEAT  0  I  II","C 717 OK  17","T 046 ET  17","33   /   1203","FIELD UNIT  07","S-17    04","DIESEL"]):
    x,y=j%2*1024,1024+j//2*256
    paper=(21,32,28) if j<2 else (201,194,163) if j<4 else (218,109,40) if j==4 else (55,61,54)
    ink=(32,32,28) if j in [2,3,4] else (246,151,64) if j==0 else ivory
    draw.rectangle((x,y,x+1023,y+255),fill=paper)
    draw.rounded_rectangle((x+19,y+13,x+1006,y+243),radius=15,outline=ink,width=8)
    label((x+512,y+129),s,117 if j<2 or j==5 else 137,ink)
save("Instrument",np.asarray(atlas,dtype=np.float32)/255*(1-.28*wear[:,:,None]-.43*oil[:,:,None]))
# Dense fine-grain rubber with sidewall bloom and abrasion.
grain=read("rubber_tiles").mean(2)
carbon=.092+.088*grain+.226*rust.mean(2)+.052*oil
save("Tire",np.stack([carbon,carbon*.983,carbon*.956],axis=2))
mask("Tire",0,read('rubber_tiles','AO'),.235+.22*grain)
