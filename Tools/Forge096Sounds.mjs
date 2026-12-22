// Original Sector17 footfalls only. Vocal tracks are licensed human recordings: see CREDITS.md. Run with "node Tools/Forge096Sounds.mjs" from any directory.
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
