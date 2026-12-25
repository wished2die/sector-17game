"""Typeset the original packaging, access credentials and specimen labels.
Generate RGB + surface relief + roughness on a shared 2K grid. UV gutters keep adjacent cells out of mip 0-3.
"""
import numpy as np
from PIL import Image,ImageDraw,ImageFont
from pack import save,signal,normalmap,sat,mix,color,scratches
import random,json
from materials import src
from pathlib import Path
random.seed(1701)
import os
fontdir=os.environ.get('ITEMS_RUST_FONTS')
if not fontdir and 'SystemRoot' in os.environ: fontdir=str(Path(os.environ['SystemRoot'])/'Fonts')
if not fontdir: raise RuntimeError('Set ITEMS_RUST_FONTS to the directory containing the required licensed fonts.')
dir=Path(fontdir)
typefaces=['bahnschrift.ttf','impact.ttf','consolab.ttf','arialbd.ttf','arial.ttf']
def font(size,f=0):return ImageFont.truetype(str(dir/typefaces[f]),int(size))
paper='#e6dfc7';white='#ebe9dc';ink='#1c2727';red='#923528';pool='#2d6872';olive='#626449';grey='#3d4641';orange='#cc602d'
rects={}
def begin(tile):
    global atlas,style
    atlas=Image.new('RGB',(2048,2048),paper)
    style=tile
def cell(key,index,cols,rows,ground=paper):
    global panel,w,h,p,d
    w=2048//cols;h=2048//rows
    i,j=index%cols,index//cols
    p=(w*i,h*j)
    panel=Image.new('RGB',(w,h),ground)
    d=ImageDraw.Draw(panel)
    rects[key]=(style,(p[0]+12)/2048,1-(p[1]+h-12)/2048,(w-24)/2048,(h-24)/2048)
def end():atlas.paste(panel,p)
def txt(x,y,text,n,fill=ink,f=0,anchor='lt',limit=None):
    text=str(text);face=font(n,f)
    if limit is None:limit=w-18-x if anchor=='lt' else w-36
    if face.getlength(text)>limit:face=font(max(6,n*limit/face.getlength(text)),f)
    d.text((x,y),text,fill,font=face,anchor=anchor)
def box(x,y,a,b,c):d.rectangle((x,y,a,b),fill=c)
def rule(x,y,r,b,pen=ink,width=3):d.line((x,y,r,b),fill=pen,width=width)
def cross(x,y,r,c):
    a=int(r*.34);box(x-a,y-r,x+a,y+r,c);box(x-r,y-a,x+r,y+a,c)
def seal(x,y,r,fg):
    for rad,wt in ((r,4),(r-9,2)):
        d.ellipse((x-rad,y-rad,x+rad,y+rad),outline=fg,width=wt)
    d.polygon([(x,y-r*.71),(x+r*.62,y+r*.42),(x-r*.62,y+r*.42)],outline=fg,width=4)
    d.ellipse((x-6,y-5,x+6,y+7),fill=fg)
    for i in (-1,1):rule(x+12*i,y+9,x+i*r*.6,y+r*.66,fg,5)
    rule(x,y-12,x,y-r*.78,fg,5)
def barcode(x,y,length,height,c=ink):
    t=x
    while t<x+length-6:
        width=random.choice((1,2,2,3,4,6))
        box(t,y,t+width,y+height,c)
        t+=width+random.choice((2,2,3,5))
def bake():
    atlas.save(src.parents[1]/'Build/ItemsQA'/(style+'-proof.png'))
    grain=1 if style=='Identity' else 1.65
    a,b,c,n=signal('Fibre' if style!='Identity' else 'Lacquer')
    base=np.array(atlas,np.float32)/255
    scratch=scratches(78,1840)*grain*.45
    wear=sat(((a+.31*b+.24*c)*grain-1.42)*1.74+scratch)
    base=mix(base,color('b9ad91'),wear*.8)
    base=base*(1+(.04*a+.036*b+.036*c)[:,:,None])
    nor=normalmap(n,.28,-wear*.37)
    save(style,base,nor,0.,.94+.08*b,.51-.13*a-.12*wear+.07*c,True)
def cards():
    begin('Identity')
    for i,(tag,facility,grade,fg) in enumerate((
        ('Green','ПЕРЕРАБОТКА','A','#187353'),('Blue','СКЛАД • СЕКТОР 17','B','#24538a'),('Red','ОСОБЫЙ РЕЖИМ','C','#a43427'),
        ('SCP1','ЛЁГКАЯ ЗОНА','01','#427554'),('SCP2','ТЯЖЁЛАЯ ЗОНА','02','#c27c22'),('SCP3','ИССЛЕДОВАНИЯ','03','#19768a'),
        ('SCP4','СЛУЖБА БЕЗОПАСНОСТИ','04','#a13729'),('SCP5','РУКОВОДСТВО','05','#282932'))):
        cell(tag,i,2,4,white)
        box(0,0,w,124,fg);box(0,128,w,136,fg)
        seal(83,68,46,white)
        txt(155,30,'СЕКТОР   17    /    СЛУЖБА ДОСТУПА',34,white,3)
        txt(156,79,'SECURITY DIVISION     •     S17-'+str(2402+i*227),24,white,2)
        box(688,145,w,435,fg)
        txt(850,274,grade,194,white,1,'mm',264)
        txt(850,398,'УРОВЕНЬ',29,white,3,'mm')
        txt(48,170,'ПРОПУСК  /  '+str(8708+i*93)+'-R',33,ink,2)
        txt(276,235,facility,41,ink,3,'lt',387)
        rule(276,298,662,298,fg,6)
        txt(279,320,'ДЕЙСТВУЕТ ТОЛЬКО НА ОБЪЕКТЕ',23,grey,2)
        txt(276,370,'ID   /   00'+str(113059+i*217)+'.7',31,ink,2)
        for k in range(10):rule(20+k*63,485,39+k*63,449,fg,13)
        barcode(688,448,296,37);end()
    bake()
def labels():
    begin('Labels')
    entries=[
        ('can','ГОВЯДИНА','ТУШЁНАЯ   /   ВЫСШИЙ СОРТ','338 г',red),
        ('serum','СЫВОРОТКА','S-04   •   БИОЛОГИЧЕСКАЯ','20 мл',pool),
        ('pill','РАДИОЗАЩИТА','ТАБЛЕТКИ   /   ПОЛЕВОЙ НАБОР','№ 12','#aa612b'),
        ('500','SCP–500','ПАНАЦЕЯ   •   АРХИВ  17','R-05',red),
        ('glue','КЛЕЙ  170','МОЛЕКУЛЯРНЫЙ   /   КЛАСС B','45 г',olive),
        ('sample','ОБРАЗЕЦ','ТЕРМИЧЕСКИЙ   /   195','17-A',orange),
        ('water','РОДНИК','ВОДА ПИТЬЕВАЯ   •   БЕЗ ГАЗА','0,6 л','#256880'),
        ('fuel','Т-17','ОГНЕОПАСНО   /   ТОПЛИВО','1.5 л',red),
        ('light','9 × 19','ЛЁГКИЕ   /   СЕРИЯ  Н-17','20',pool),
        ('heavy','12,7 × 33','ТЯЖЁЛЫЕ   /   СЕРИЯ  К-04','12',olive),
        ('shell','12 / 70','КАРТЕЧЬ   /   ПОЛЕВАЯ','10',red),
        ('carbine','5,56 × 45','КАРАБИН   /   СЕРИЯ  Т-89','20',olive),
        ('precision','7,62 × 51','ТОЧНЫЕ   /   СЕРИЯ  М-01','10',grey),
        ('battery','ВОЛЬТ','АЛКАЛИН   /   ПОЛЯРНЫЙ','1,5 V','#977131'),
        ('tank','ГОРЮЧЕЕ','ЯЧЕЙКА   /   ПОД ДАВЛЕНИЕМ','F-20',red),
        ('flask','ХРУПКОЕ','ЛАБОРАТОРИЯ   /   СЕКТОР 17','250 мл',pool)]
    for i,(key,title,line,unit,fg) in enumerate(entries):
        cell(key,i,4,4,paper if i!=6 else '#dae1d8')
        d.rectangle((19,20,w-19,h-19),outline=fg,width=6)
        box(25,26,w-25,108,fg)
        if i in (1,2,3):cross(71,67,26,white)
        else:seal(71,66,33,white)
        txt(120,50,'СЕКТОР 17    •    ОТК',29,white,3)
        txt(w/2,196,title,103,fg,1,'mm',420)
        txt(w/2,286,line,27,ink,3,'mm',431)
        rule(39,320,w-39,320,fg,6)
        txt(47,344,'ПАРТИЯ   № 17-'+str(301+i*7),23,ink,2)
        txt(47,379,'ХРАНИТЬ В СУХОМ МЕСТЕ',16,ink,2)
        barcode(47,413,194,48)
        box(308,345,469,462,fg)
        txt(389,406,unit,52,white,1,'mm',140)
        end()
    bake()
def marks():
    begin('Marks')
    for i,(key,a,b,fg,bg) in enumerate([
        ('medcase','САНИТАРНАЯ','АПТЕЧКА  •  АИ-17',paper,red),
        ('jerry','20 L','БЕНЗИН   /   ОГНЕОПАСНО',ink,paper),
        ('inventory','СЕКТОР  17','ИНВ.   №  0127-35',paper,grey),
        ('machine','РЕМКОМПЛЕКТ','ЗИП   /   17-28',white,olive),
        ('band','МАРЛЯ','БИНТ   •   10 см × 5 м',pool,paper),
        ('hazard','ВНИМАНИЕ','ВЫСОКОЕ НАПРЯЖЕНИЕ',ink,'#cf9932'),
        ('service','ПРОВЕРЕНО','ОТК    /    К-17',ink,paper),
        ('charge','ТЯЖЁЛЫЙ','ЗАРЯД  /  СЕРИЯ  Р-26',ink,'#dab264'),
        ('pizza','ПИЦЦА','458    /    ПЕЧЬ  17',red,paper),
        ('nails','КРЕПЁЖ','МЕТИЗЫ    /    100 г',ink,paper),
        ('cap','S C P','ОБЪЕКТ    268',white,grey),
        ('mask','ФИЛЬТР','МАРКА  ГП-17',paper,olive),
        ('serial','МОДЕЛЬ 17','№  7134109   •   ОТК',white,'#313737'),
        ('fuelstamp','ПРОБА','НЕ ПИТЬ   /   КЛАСС 3',ink,'#cb8b46'),
        ('bleach','С–17','ЛАБОРАТОРНЫЙ',red,white),
        ('lock','S-17','CONTROL   /   04',white,ink)]):
        cell(key,i,4,8,bg)
        d.rectangle((19,19,w-19,h-19),outline=fg,width=3)
        if i in (1,5,7,13):
            for j in range(11):rule(41+j*39,54,60+j*39,30,fg,14)
            txt(w/2,112,a,77,fg,1,'mm',413)
        else:txt(w/2,98,a,89,fg,1,'mm',409)
        rule(40,158,472,158,fg,5)
        txt(w/2,196,b,36,fg,2,'mm',410)
        end()
    for i in range(12):
        cell('key'+str(i),16+i,4,8,'#292d2d')
        txt(w/2,h/2,'123456789*0#'[i],172,white,3,'mm')
        end()
    for i,key in enumerate(('bench','stove')):
        cell(key,28+i,4,8,'#355d70')
        for x in range(18,w,18):rule(x,12,x,h-12,'#517487',1)
        for y in range(18,h,18):rule(13,y,w-12,y,'#517487',1)
        d.rectangle((18,18,w-19,h-19),outline=paper,width=2)
        txt(36,33,'ПЕЧЬ   /  Р-17' if i else 'ВЕРСТАК  /  В-01',23,white,2)
        for x,y,a,b in [(40,90,274,106),(47,107,69,199),(245,107,267,199),(70,166,244,181),(335,91,431,198),(337,126,431,139)]:
            if i and x<300:d.rounded_rectangle((x,y,a,b),radius=6,outline=white,width=3)
            else:d.rectangle((x,y,a,b),outline=white,width=3)
        if i:d.ellipse((136,114,186,159),outline=paper,width=4)
        rule(39,215,276,215,white,1);txt(342,207,'1:10    |  07',15,white,2)
        end()
    cell('rear',30,4,8,paper)
    box(0,41,512,98,'#28251f');barcode(34,123,271,53)
    txt(35,189,'ПРИ ОБНАРУЖЕНИИ ВЕРНУТЬ В БЮРО ПРОПУСКОВ',13,ink,2)
    seal(424,164,45,ink);end()
    cell('sheet',31,4,8,'#d7c7a6')
    txt(29,36,'АРХИВ  012   •   ПРОТОКОЛ',20,red,2)
    for i in range(9):rule(32,77+i*15,random.randrange(289,465),77+i*15,ink,3)
    seal(425,175,46,red);end()
    bake()
if __name__=='__main__':
    labels();cards();marks()
    (src/'labels.json').write_text(json.dumps(rects,indent=2)+'\n')
