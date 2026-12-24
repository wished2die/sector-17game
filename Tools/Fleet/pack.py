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
wear=np.clip((.209-pits+.47*(.30-patina[:,:,1])+.19*(.30-luma))*23,0,1)
oil=np.clip((.163-np.mean([np.roll(luma,i,axis=0) for i in range(0,153,6)],0))*15,0,1)
for name,tint in [('Mustard',[.82,.48,.12]),('Verdigris',[.19,.47,.45]),('Ivory',[.75,.71,.56]),('Gunmetal',[.21,.23,.22]),('OxBlood',[.52,.115,.055]),('Olive',[.32,.37,.19]),('Cobalt',[.17,.27,.39])]:
    paint=np.array(tint,dtype=np.float32)*(.41+patina[:,:,1]*1.36+.24*pits)[:,:,None]
    save(name,(paint*(1-wear[:,:,None])+rust*wear[:,:,None])*(1-.38*oil[:,:,None]))
mask('Paint',.08+.68*wear*read(r,'Metal'),read(p,'AO'),.51-.29*wear+.22*oil)
save('Paint_Normal',read(g,'nor_gl')*(1-wear[:,:,None])+read(r,'nor_gl')*wear[:,:,None])
grime=np.clip((1-read(g,'AO'))*2.7+.25*wear+.19*oil,0,1)
save('Glass',np.stack([.21+.42*grime,.32+.33*grime,.35+.21*grime,.175+.49*grime],axis=-1))
mask('Glass',0,1-.16*grime,.88-.39*grime)
save('Glass_Normal',np.array([.5,.5,1])+.09*(read(g,'nor_gl')-[.5,.5,1]))
save('Steel',np.repeat((.15+.48*rust.mean(2))[:,:,None],3,axis=2))
mask('Steel',.82,read(r,'AO'),.27+.54*(1-read(r,'Rough')))
