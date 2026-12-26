"""Read-only regression for the ordinary 1280x664 Player replay. Requires numpy and Pillow."""
from pathlib import Path
import numpy as np
from PIL import Image
import sys,re,json
boxes={'rock':(300,90,465,170),'pine':(905,240,1110,345),'grass':(892,475,1150,551),
       'hands':(591,385,692,449),'sleeve':(465,475,535,537),'beam':(545,340,700,390),
       'housing':(725,387,805,447),'slope':(497,205,600,288),'road':(530,450,700,518),'shoulder':(985,475,1042,509)}
def frame(case,n):
    im=np.asarray(Image.open(case/(n+'.png')).convert('RGB'),dtype=np.float32)
    assert im.shape==(664,1280,3)
    return im
def y(x):
    return x@np.array([.2126,.7152,.0722],dtype=np.float32)
def values(x):
    g=y(x)
    return [g.mean(),g.std(),*np.percentile(g,[5,50,95]),np.ptp(x,axis=2).mean(),100*(g<.5).mean()]
def crop(im,k):
    l,t,r,b=boxes[k]
    return im[t:b,l:r]
def mean(c,n,k):
    return float(y(crop(frame(c,n),k)).mean())
def exposure(c):
    result={}
    for line in (c/'player.log').read_text(encoding='utf8',errors='replace').splitlines():
        if line.startswith('FRAME '):
            d=dict(re.findall(r'(\w+)=(\S*)',line))
            assert d['player']=='True' and not d['panel'] and d['moon']=='0' and d['sun']=='1',line
            result[line.split()[1]]=float(d['ev'].replace(',','.'))
    return result
def penumbra(c):
    # Compare identical pixels to their earlier sunlit values to normalize asphalt and shoulder albedo.
    base=y(frame(c,'edgeA'))
    widths=[]
    for n in ('edgeD','edgeE'):
        shadow=y(frame(c,n))
        for row in (360,380,400,420,440,460,480):
            def scan(arr):
                return np.convolve(arr[row-4:row+5,:].mean(0),np.ones(17)/17,mode='same')
            ratio=scan(shadow)/np.maximum(scan(base),1)
            lo,hi=(300,650) if n=='edgeD' else (470,950)
            x=ratio[lo:hi]
            # Require a full shadow and full sun within the same row.
            if x[:22].mean()>.26 or x[-22:].mean()<.82:continue
            def crossing(v):
                return lo+np.flatnonzero(x>=v)[0]
            widths.append([n,row,crossing(.30),crossing(.80),crossing(.80)-crossing(.30)])
    assert len(widths)>=6
    return np.median([w[-1] for w in widths]),widths
def gaze(c):
    # Reproject the same world rays for yaw 341 -> 306, pitch +1 degree and vertical FOV 100 degrees.
    a,b=[y(frame(c,n)) for n in ('night','turn')]
    f=332/np.tan(np.deg2rad(50))
    row,col=np.mgrid[100:340:2,90:610:2]
    def ry(ang):
        t=np.deg2rad(ang);u,v=np.cos(t),np.sin(t)
        return np.array([[u,0,v],[0,1,0],[-v,0,u]])
    sn=np.sin(np.deg2rad(1));cs=np.cos(np.deg2rad(1))
    rx=np.array([[1,0,0],[0,cs,-sn],[0,sn,cs]])
    rays=np.stack([(col-639.5)/f,(331.5-row)/f,np.ones_like(col)])
    tx,ty,tz=np.einsum('ij,jkl->ikl',rx.T@ry(35)@rx,rays)
    ix=np.rint(639.5+f*tx/tz).astype(int);iy=np.rint(331.5-f*ty/tz).astype(int)
    valid=(ix>80)&(ix<1200)&(iy>75)&(iy<345)&(tz>0)&(a[row,col]>1)
    delta=np.abs(a[row[valid],col[valid]]-b[iy[valid],ix[valid]])
    return len(delta),delta.mean(),np.percentile(delta,90)
def validate(c,version):
    meta=json.loads((c/'run.json').read_text())
    log=(c/'player.log').read_text(encoding='utf8', errors='replace')
    api=next(a[-2:] for a in meta['args'] if a.startswith('-force-d3d'))
    assert re.search(r'Version:\s+Direct3D '+api, log)
    assert 'REPLAY '+version+' '+meta['company']+' '+meta['quality']+' ' in log
    assert 'verifying=False' in log and 'REPLAY done' in log and '-sector17-check' not in meta['args']
    assert not re.search(r'Exception:|REPLAY load|Crash!!!',log)
    expected=[s.split()[0] for s in (c/'route.txt').read_text().splitlines() if s and not s.startswith('#')]
    assert list(exposure(c))==[k for k in expected if not k.startswith('cycle')]
    for k in expected:
        if k.startswith('cycle'):
            assert (c/(k+'.csv')).is_file() and (c/(k+'-52.png')).is_file()
        else:
            assert (c/(k+'.png')).stat().st_size>10000
    if 'longOff' in expected:
        seconds=re.search(r'FRAME longOff elapsed=([\d.,]+)',log).group(1)
        assert float(seconds.replace(',','.'))>=600
    poses=dict(re.findall(r'^FRAME (\w+) .*?pos=(.*?) ev=',log,re.M))
    hits={}
    for line in log.splitlines():
        if line.startswith("RAYS edge"):
            distances=[int(x) for x in line.split()[-11:]]
            hits[line.split()[1]]=sum(d>0 for d in distances)
    assert hits['edgeA']==0 and 0<hits['edgeD']<hits['edgeE']<hits['edgeF']<11
    return (api,meta['quality'],meta['rt'],[poses[n] for n in ('night','off','edgeD','edgeE')])

def check(old,new):
    # A corrected local candidate and the published build may share a version.
    # Require distinct game assemblies rather than treating a label as build identity.
    oldrun,newrun=[json.loads((c/'run.json').read_text()) for c in (old,new)]
    assert oldrun['assembly']!=newrun['assembly'], 'identical executable assemblies'
    assert validate(old,'0.091')==validate(new,'0.091'), 'API, settings or anchor mismatch'

    ev=exposure(new)
    print(new.name,'shots',len(ev))
    assert max(abs(ev[k]-ev['night']) for k in ('turn','back','off','on','off2','firelit','firecold'))<.02
    for k in ('rock','pine','grass'):
        a,b=[values(crop(frame(c,'night'),k)) for c in (old,new)]
        print(k,'mean,sd,chroma',*(round(i,2) for i in [a[0],b[0],a[1],b[1],a[5],b[5]]))
        assert .5<b[0]<.75*a[0] and b[1]<a[1] and b[5]<a[5]
    assert 1<mean(new,'night','hands')<20
    assert 1<mean(new,'off','housing')<20
    assert mean(new,'firelitTorch','housing')>mean(new,'fireout','housing')+5
    assert abs(mean(old,'edgeE','slope')-mean(new,'edgeE','slope'))<10
    for off,on,off2 in [('off','on','off2')]+([('longOff','longOn','longOff2'),('longOff2','longOn2','longOff3')] if 'longOff' in ev else []):
        base,lit,end=[mean(new,n,'beam') for n in (off,on,off2)]
        print(on,'beam',round(base,2),round(lit,2),round(end,2))
        assert lit>base+8 and abs(end-base)<2 and abs(ev[on]-ev[off])<.02
        assert abs(mean(new,on,'rock')-mean(new,off,'rock'))<2
    if 'lamplit' in ev:
        for box in ('hands','sleeve'):
            dark,lit=mean(new,'lampoff',box),mean(new,'lamplit',box)
            print('lamp',box,round(dark,2),round(lit,2));assert lit>dark+4
    assert abs(ev['cloud']-ev['night'])>.1
    assert mean(new,'cloud','grass')<mean(new,'night','grass')+1.
    widths=[]
    for c in old,new:
        width,rows=penumbra(c)
        widths.append(width)
        print(c.name,'width',width,'n',len(rows))
    assert widths[1]>1.10*widths[0], 'ridge transition did not widen'
    for k in ('back','repeat','revisit'):
        if k in ev:
            assert abs(ev[k]-ev['night'])<.02
            for box in ('rock','grass'):
                assert abs(mean(new,k,box)-mean(new,'night',box))<1.5
    count,err,p90=gaze(new)
    print('gaze',count,round(err,2),round(p90,2))
    assert count>500 and err<4 and p90<10
    for p in sorted(new.glob('cycle*.csv')):
        a=np.loadtxt(p.read_text().replace(',','.').splitlines()[1:],delimiter=';',usecols=range(7))
        d=np.abs(np.diff(a[:,3]))
        print(p.name,len(a),'EV step p99/max',np.percentile(d,99),d.max())
        assert len(a)>500 and np.all(a[:,6]==0) and d.max()<.12
    print('PASS')
if __name__=='__main__':
    if not __debug__:
        raise SystemExit('Run without -O so assertions are active.')
    check(*map(Path,sys.argv[1:]))
