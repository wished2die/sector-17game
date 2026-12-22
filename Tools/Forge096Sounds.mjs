// Original Sector17 creature Foley. Run with "node Tools/Forge096Sounds.mjs" from any directory.
// No recording, speech model, borrowed samples or external dependency is used.
import {mkdirSync,writeFileSync,readFileSync,existsSync} from "node:fs";
import {fileURLToPath} from "node:url";
import {join} from "node:path";
import {createHash} from "node:crypto";
const root=fileURLToPath(new URL('../',import.meta.url));
const dir=join(root,'Assets','Resources','Sector17','Shy096');
const hz=24000,tau=2*Math.PI;
mkdirSync(dir,{recursive:true});
const id=k=>createHash("sha256").update("Sector17.Audio.Shy096/"+k).digest("hex").slice(0,32);
const meta=readFileSync(join(root,'Assets','Resources','Sector17','Armoury','fall-plank.wav.meta'),'utf8');
if(!existsSync(dir+'.meta'))writeFileSync(dir+'.meta','fileFormatVersion: 2\nguid: '+id('folder')+'\nfolderAsset: yes\n');
function wav(name,data,peak) {
    let high=0,sum=0;
    for(const s of data){if(!Number.isFinite(s))throw Error(name+' non-finite');high=Math.max(high,Math.abs(s));}
    if(high===0)throw Error('silent: '+name);
    const out=Buffer.alloc(44+data.length*2);
    out.write('RIFF');out.writeUInt32LE(out.length-8,4);out.write('WAVEfmt ',8);
    out.writeUInt32LE(16,16);out.writeUInt16LE(1,20);out.writeUInt16LE(1,22);
    out.writeUInt32LE(hz,24);out.writeUInt32LE(hz*2,28);out.writeUInt16LE(2,32);out.writeUInt16LE(16,34);
    out.write('data',36);out.writeUInt32LE(data.length*2,40);
    for(let i=0;i<data.length;i++){const x=data[i]/high*peak;sum+=x*x;out.writeInt16LE(Math.round(32767*x),44+i*2);}
    const f=join(dir,name+'.wav');writeFileSync(f,out);if(!existsSync(f+'.meta'))writeFileSync(f+'.meta',meta.replace(/guid: [0-9a-f]+/,'guid: '+id(name)));
    console.log(name, (data.length/hz).toFixed(2)+'s', 'RMS '+(Math.sqrt(sum/data.length)).toFixed(4),'peak '+peak);
}
let rng=0;function rand(){rng=(Math.imul(rng,1664525)+1013904223)>>>0;return rng/4294967296*2-1;}
const clamp=x=>Math.max(0,Math.min(1,x)), sCurve=x=>(x=clamp(x),x*x*(3-2*x));
const lerp=(a,b,x)=>a+(b-a)*x;
function lobe(x,center,width){const d=(x-center)/width;return Math.exp(-d*d);}
// Period-to-period irregular glottal pulses feed a moving vocal-tract formant bank.
// The breath has its own resonances so that breaks in voicing sound like inhales, not sudden digital silence.
function syllable(data,start,dur,p0,p1,open,pressure,kind,variant){
    const unvoiced=kind==='in';
    const b=[{}, {}, {}, {}].map(()=>({y1:0,y2:0,a:0,b:0,g:0}));
    let phase=0,period=0,wobble=0,noise1=0,noise2=0,prevFlow=0,last=0,lp=0,jitter=0,shimmer=1;
    const openness=clamp(open), f0=tu=>lerp(p0,p1,sCurve(tu))+(unvoiced?0:lobe(tu,.26,.23)*(kind==='cry'?40:16));
    let freq=p0,amp=0,breathAmp=0,openQ=.56,flutter=0;
    const n=Math.floor(dur*hz),startI=Math.floor(start*hz);
    for(let i=0;i<n;i++){
        const u=i/n,t=i/hz;
        if((i&15)===0){
            const strength=pressure*sCurve(t/.06)*sCurve((dur-t)/.16);
            const quiver=clamp(.65+.35*Math.sin(tau*(5.2*t+.06*Math.sin(tau*1.7*t))+variant));
            const oo=clamp(openness+.23*Math.sin(Math.PI*u)-.21*sCurve((u-.62)/.35));
            freq=f0(u)*(1+.011*Math.sin(tau*5.25*t+variant)+.007*Math.sin(tau*2.15*t));
            openQ=.58-.20*pressure+.035*quiver;
            amp=strength*(.78+.22*quiver)*(unvoiced?0:1);
            // Idle stutters into two little sobs, a howl opens and then falls back into the throat.
            if(kind==='sob')amp*=.60+.40*quiver*quiver;
            breathAmp=strength*(unvoiced?.95:(.14+.24*(1-pressure)+.32*lobe(u,.96,.16)));
            flutter=(kind==='cry'? .21:.08)*pressure;
            const form=[lerp(300,805,oo),lerp(940,1570,oo)+70*Math.sin(tau*.7*t+variant),lerp(2380,2800,oo),3490];
            const bw=[80+pressure*45,105+pressure*65,160,210], weight=[1,.72,.36,.15];
            for(let k=0;k<4;k++){
                const r=Math.exp(-Math.PI*bw[k]/hz),angle=tau*form[k]/hz;
                b[k].a=2*r*Math.cos(angle);b[k].b=-r*r;b[k].g=(1-r)*Math.sin(angle)*weight[k];
            }
        }
        const white=rand();noise1+=.22*(white-noise1);noise2+=.03*(noise1-noise2);wobble+=.0015*(white-wobble);
        phase+=freq*(1+jitter+1.5*wobble)/hz;
        if(phase>=1){phase-=1;period++;jitter=rand()*(.005+pressure*.013);shimmer=1+.09*rand();}
        let flow;
        if(phase<openQ){const v=phase/openQ;flow=.5-.5*Math.cos(Math.PI*v);}
        else{const v=(phase-openQ)/(1-openQ);flow=(1-v)*(1-v)*Math.exp(-5*v);}
        const dg=(flow-prevFlow)*hz/Math.max(80,freq);prevFlow=flow;
        const breath=(noise1-noise2)*1.6;
        const excite=amp*dg*.64*shimmer*(period%2?1-flutter:1+flutter) + breathAmp*breath*4;
        let y=0;for(const z of b){const q=z.g*excite+z.a*z.y1+z.b*z.y2;z.y2=z.y1;z.y1=q;y+=q;}
        y+=breathAmp*breath*.15;
        const saturated=Math.tanh(y*1.35);const hp=saturated-last+.993*lp;last=saturated;lp=hp;
        data[startI+i]+=hp*sCurve(i/128)*sCurve((n-i-1)/192);
    }
}
function voice(name,seconds,seed,parts,peak){
    rng=seed;const arr=new Float64Array(Math.round(hz*seconds));
    for(const part of parts)syllable(arr,...part);
    wav(name,arr,peak);
}
// start, duration, opening and ending pitch, vowel openness, voicing effort, articulation, individual phase.
voice('sobs-a',2.49,9601,[[.02,.37,106,108,.12,.34,'in',.2],[.44,.55,168,112,.17,.42,'sob',1],[1.13,.91,142,88,.13,.48,'sob',5],[2.12,.32,110,104,.09,.19,'in',2]],.67);
voice('sobs-b',2.07,9602,[[.02,.32,104,121,.14,.27,'in',1],[.38,.29,146,174,.22,.33,'sob',2],[.72,.92,173,96,.19,.52,'sob',4],[1.77,.25,98,93,.12,.21,'in',.4]],.65);
voice('distress-a',2.22,9603,[[.02,.25,110,120,.35,.42,'in',3],[.31,1.34,135,238,.53,.74,'cry',2],[1.69,.46,209,127,.53,.51,'sob',1]],.77);
voice('distress-b',2.84,9604,[[.02,.31,121,133,.41,.53,'in',5],[.38,.65,171,297,.69,.79,'cry',1],[1.02,1.34,284,332,.8,.90,'cry',2.5],[2.37,.41,248,134,.42,.49,'sob',1]],.81);
voice('chase-a',2.11,9605,[[.01,1.13,270,385,.85,.98,'cry',.4],[1.12,.61,366,199,.73,.83,'cry',1.8],[1.77,.29,171,151,.47,.45,'in',2]],.84);
voice('chase-b',1.82,9606,[[.01,.22,132,142,.40,.48,'in',1],[.25,.78,295,312,.88,.95,'cry',3],[1.01,.76,324,213,.74,.85,'cry',.5]],.83);
function step(name,seed,tone){
    rng=seed;const a=new Float64Array(Math.floor(hz*.31));let lp=0,phase=0,grain=0,resonator=0,tick=0;
    for(let i=0;i<a.length;i++){
        const t=i/hz,n=rand();lp+=.14*(n-lp);grain+=.42*(n-grain);resonator+=.024*(lp-resonator);
        phase+=tau*(tone+38*Math.exp(-32*t))/hz;
        const heel=(Math.sin(phase)+resonator*9)*Math.exp(-25*t)*sCurve(t/.004);
        const grit=(grain-lp)*Math.exp(-28*Math.abs(t-.034))*.6;
        tick+=.09*(n-tick);const toe=(tick-resonator)*Math.exp(-60*Math.abs(t-.113))*1.6;
        a[i]=(heel+grit+toe)*sCurve(t/.002)*sCurve((.31-t)/.03);
    }wav(name,a,.68);
}
step('foot-l',9691,65);step('foot-r',9692,72);
