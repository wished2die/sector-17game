// Run from the Unity root with node Tools/ForgeSounds.mjs. No samples or dependencies.
// The score follows the loading and draw clocks used by StepRanged.
import fs from 'node:fs';
import path from 'node:path';
import {createHash} from 'node:crypto';
const dir='Assets/Resources/Sector17/Armoury';
fs.mkdirSync(dir,{recursive:true});
function meta(file,folder=false){
  if(fs.existsSync(file+'.meta'))return;
  const guid=createHash('sha256').update('S17-foley-'+file).digest('hex').slice(0,32);
  fs.writeFileSync(file+'.meta',folder?'fileFormatVersion: 2\nguid: '+guid+'\nfolderAsset: yes\n':
    fs.readFileSync('Assets/Resources/Sector17/range-bow.wav.meta','utf8').replace(/guid: \w+/,'guid: '+guid).replace('preloadAudioData: 0','preloadAudioData: 1'));
}
meta(dir,true);
const rate=32000,tau=2*Math.PI, {sin,exp,min,max}=Math;
let rng=0;
function rand(){rng=(Math.imul(1664525,rng)+1013904223)>>>0;return rng/4294967296}
class Track {
  constructor(time){this.pcm=new Float64Array(Math.ceil(time*rate))}
  add(start,len,fn){
    const from=Math.round(start*rate),end=min(this.pcm.length,from+Math.round(len*rate));
    for(let i=from;i<end;i++)this.pcm[i]+=fn((i-from)/rate)*min(1,(end-i)/90)
  }
  noise(start,amp,cut,decay,attack=.00065,high=90){
    const lo=1-exp(-tau*cut/rate),hp=1-exp(-tau*high/rate);
    let buf=0,base=0;
    this.add(start,decay*5.7,t=>{
      buf+=lo*(rand()*2-1-buf);base+=hp*(buf-base);
      return (buf-base)*amp/Math.sqrt(lo)*min(1,t/attack)*exp(-t/decay);
    })
  }
  tone(start,amp,hz,d,drop=0){
    this.add(start,d*6,t=>amp*sin(tau*(hz*t+drop*.011*(1-exp(-t/.011))))*exp(-t/d)*min(1,t/.0008))
  }
  // Irregular rattles, weighted resonances and scrape grains.
  click(at,hz,vol,ring=.024){
    this.noise(at,.76*vol,7800,.0036);
    this.noise(at+.002,.63*vol,1620,.010);
    this.noise(at+.003,.44*vol,490,.014);
    for(const [ratio,mix] of [[1,.23],[1.76,.12],[3.83,.09],[5.16,.045]])
      this.tone(at+.0006,vol*mix,hz*ratio,ring/Math.sqrt(ratio),hz*.05);
    this.noise(at+.008+rand()*.009,vol*.55,4260,.006);
    this.noise(at+.029,vol*.18,3110,.016);
    this.tone(at+.006,vol*.21,165+hz*.048,.013,116)
  }
  drag(at,len,vol,base){
    this.noise(at,.36*vol,1460,len*.32,len*.15,220);
    for(let j=0;j<len*87;j++){
      const s=(j+rand()*.77)/(len*87);
      this.noise(at+s*len,vol*(.07+.39*rand())*sin(s*Math.PI),base*(.55+1.6*s),.007,.001,320)
    }
  }
  save(name,level=.83){
    const x=this.pcm;
    let peak=.0001,base=0;
    for(let i=0;i<x.length;i++){
      base+=(x[i]-base)*.005;
      x[i]=Math.tanh((x[i]-base)*1.28)*min(1,i/8,(x.length-i)/420);
      peak=max(peak,Math.abs(x[i]))
    }
    const b=Buffer.alloc(44+x.length*2);
    b.write('RIFF');b.writeUInt32LE(b.length-8,4);b.write('WAVEfmt ',8);
    b.writeUInt32LE(16,16);b.writeUInt16LE(1,20);b.writeUInt16LE(1,22);
    b.writeUInt32LE(rate,24);b.writeUInt32LE(rate*2,28);b.writeUInt16LE(2,32);
    b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(x.length*2,40);
    for(let i=0;i<x.length;i++)b.writeInt16LE(Math.round(32767*x[i]*level/peak),44+i*2);
    const file=path.join(dir,name+'.wav');fs.writeFileSync(file,b);meta(file)
  }
}
// Fundamental pressure, upper crack colour, decay in ms, action resonance and latch phase.
const scores={
 pistol_scrap:[127,3400,82,419,.59],pistol_service:[147,7100,49,1117,.72],
 pistol_precision:[116,5900,55,814,.66],pistol_burst:[172,8400,37,1391,.69],
 revolver_field:[108,5600,78,720,.58],revolver_power:[89,7650,92,664,.62],revolver_heavy:[72,4760,128,430,.68],
 smg_salvage:[148,3800,45,759,.59],smg_compact:[182,6830,33,1250,.64],
 smg_classic:[128,5300,51,930,.7],smg_modern:[174,3250,40,1480,.73],
 shotgun_pipe:[79,3650,125,364,.56],shotgun_double:[69,5950,127,550,.68],
 shotgun_pump:[88,5060,119,615,.74],shotgun_tactical:[103,6980,95,744,.64],shotgun_assault:[90,6100,81,490,.7],
 rifle_semi:[106,4800,80,532,.64],rifle_surplus:[97,7200,95,678,.68],
 rifle_marksman:[83,8710,111,817,.71],rifle_salvage:[113,3930,74,471,.59],rifle_issued:[123,8100,60,1017,.66],
 sniper_field:[75,9400,152,759,.72],sniper_heavy:[56,5400,192,361,.67],
 mg_salvage:[96,3800,75,627,.59],mg_heavy:[78,6700,86,467,.73],mg_rotor:[125,7950,45,1140,.67],
 bow_hunt:[154,2450,91,399,.71],bow_compound:[198,4750,69,706,.77],
 crossbow_field:[118,3750,73,650,.81],crossbow_mini:[241,5100,50,960,.81],
 nail_driver:[307,8820,36,1730,.63],harpoon_line:[87,2730,110,495,.72],blowpipe_reed:[490,1880,81,640,.65],
 launcher_thumper:[67,3250,168,473,.65],launcher_rocket:[54,1830,237,610,.70],
 launcher_guided:[64,2940,209,921,.75],fire_projector:[97,1530,94,550,.62]
};
function fire(name,family,take){
  const [base,brilliance,ms,key]=scores[name],d=ms*.001,f=base*(take?.963:1),edge=brilliance*(.94+.12*rand());
  const a=new Track(max(.38,d*6.8+0.15, family==='Sniper'?1.34:0,family==='Shotgun'?.75:0));
  const bow=family==='Bow',cross=family==='Crossbow';
  if(bow||cross){
    if(cross)a.click(0,key,.81,.032);
    for(let i=1;i<=7;i++)a.tone(.002,.30/i,f*i*(1+.003*i*i),d/Math.sqrt(i),f*.22*i);
    a.noise(.002,.65,edge,.015);a.noise(.012,.51,edge*.65,.054,.015,380);
    a.noise(.031,.28,4400,.069,.021,1800);
    a.tone(.016,.14,f*1.029,d*.83,f*.14);
    a.noise(.006,.45,520,.041,.002,60);
    a.tone(.005,.41,f*.62,.034,240);
    if(cross||name==='bow_compound')a.click(.037,key*.54,.28);
    else a.noise(.046,.22,1150,.063);
  }else if(family==='Blowpipe'||family==='Harpoon'||family==='Nail'||family==='FireProjector'){
    const hot=family==='FireProjector',reed=family==='Blowpipe';
    if(!reed&&!hot)a.click(.001,key,1);
    a.noise(.002,hot?1.35:.79,edge,d,hot?.026:.012);
    a.noise(.014,.54,reed?4400:731,d*.56,.017);
    a.tone(.006,hot?.18:.39,f,d*.41,f*1.35);
    if(family==='Harpoon'){
      a.noise(.033,.41,4600,.103);
      for(let j=0;j<9;j++)a.click(.067+j*.017,key*(.7+j*.07),.13*(1-j/11),.012)
    }
    if(family==='Nail')a.click(.043,810,.67)
  }else{
    const scatter=family==='Shotgun',launcher=family==='Launcher',deep=family==='Sniper'||launcher;
    a.noise(0,1.53,edge,scatter?.022:.011,.00033,580);
    a.noise(.001,1.36,1220,d*.56,.0013);
    a.noise(.003,1.53,base*2.7,d,.002,41);
    a.tone(.001,.81,f*.76,d*.65,f*2.1);
    a.tone(.001,.32,f*1.52,d*.36,f*2.6);
    a.click(.003,key,.67);
    a.noise(.009,.42,edge*.81,d*.71,.006,640);
    if(scatter)for(let j=0;j<5;j++)a.noise(.004+j*.004,.63,edge*(.5+rand()),.024);
    if(launcher&&name!=='launcher_thumper')a.noise(.027,1.05,1720,.234,.06);
    // Diffuse echoes. Avoid repeating a single, perfectly periodic delayed shot.
    for(let j=0;j<8;j++){
      const at=.049+j*(.026+d*.167)+rand()*.017;
      a.noise(at,(deep?.60:.39)*exp(-j*.24),1300-j*116,.062+d*.71,.003+j*.001,83)
    }
    a.noise(.069,.33,520,d*1.81,.031,46);
    a.noise(.117,.14,2650,d*1.50,.053,660);
    a.noise(.187+rand()*.057,deep?.34:.145,643,d*1.25,.006,75);
    if(family==='Sniper'||name==='shotgun_pump'){
      const at=family==='Sniper'?.34:.209;
      a.drag(at,.15,.57,3060);a.click(at+.071,key,.75);a.click(at+.196,key*.65,.9)
    }else if(!launcher&&family!=='Revolver'){
      a.click(.035+rand()*.017,key*1.32,.42);a.click(.065,key,.31)
    }
  }
  a.save('fire-'+name+'-'+take,bow?.61:cross?.72:family==='FireProjector'?.49:family==='Blowpipe'?.46:.86)
}
function loading(name,family,time,draw,capacity){
  const [,edge,,key,latch]=scores[name];
  const a=new Track(time);
  const knock=(phase,vol=1,pitch=1)=>a.click(phase*time,key*pitch,vol,.024+time*.0035);
  const slide=(phase,duration,vol=1)=>a.drag(phase*time,duration*time,vol,edge*.61);
  if(family==='Bow'){
    slide(.01,.46,.74);knock(.29,.29,1.67);slide(.41,.32,.6);knock(latch,.8);knock(.84,.36,1.6);
    const b=new Track(draw);
    b.drag(0,draw*.90,.42,1280);
    for(let i=0;i<16;i++){
      const s=(i+rand()*.82)/17; b.tone(s*draw,.02+rand()*.05,190+key*.55*s,.016,35);
      b.noise(s*draw,.11,1480,.018,.009)
    }
    if(name==='bow_compound')b.click(draw*.89,key,.38);
    b.save('draw-'+name,.25);
  }else if(family==='Crossbow'){
    slide(.035,.12,.58);knock(.15,.55);slide(.155,.29,.88);
    for(let n=0;n<6;n++)knock(.18+n*.039,.13+.02*n,1.3-n*.088);
    knock(.44,.94,.71);knock(.473,.49,1.6);slide(.52,.18,.43);slide(.685,.132,.52);
    knock(latch,.53,1.36);knock(.86,.43);slide(.87,.098,.26)
  }else if(family==='Revolver'){
    knock(.09,.74);slide(.12,.153);knock(.22,.74,.57);
    for(let n=0;n<capacity;n++)knock(.31+n*.19/capacity,.35,1.64+rand());
    slide(.48,.12);knock(latch,.85,.82);knock(latch+.024,.51,1.63);
    for(let n=0;n<capacity;n++)knock(.764+.10*n/capacity,.23,1.34);
    knock(.89,1,.61)
  }else if(family==='Shotgun'&&['shotgun_pump','shotgun_double'].includes(name)){
    slide(.01,.28);knock(.22,.51);slide(.34,.31,1.3);knock(latch,.89,.73);knock(.843,.61,1.54)
  }else if(family==='Blowpipe'||family==='Harpoon'){
    slide(.04,.62);knock(latch,.48,.56);slide(.74,.17,.44);
    if(family==='Harpoon'){knock(.12,.66);knock(.88,.71,1.68)}
  }else{
    const heavy=family==='MachineGun'||family==='Launcher';
    slide(.01,.105,.62);knock(.117,.66,1.61);knock(.148,.76,.88);
    slide(.152,.163,1.34);knock(.283,.46,.67);
    if(heavy)for(let k=0;k<8;k++)knock(.289+.019*k,.29,1.16+rand());
    if(family==='FireProjector')a.noise(.215*time,.35,3540,.182,.008);
    slide(.367,.175,.94);knock(latch-.056,.46,1.22);slide(latch-.11,.103);
    knock(latch,.94,.73);knock(latch+.016,.52,1.48);
    slide(.758,.115,.96);knock(.83,.57,1.85);knock(.887,.93,.8);knock(.912,.32,1.52)
  }
  a.save('load-'+name,family==='Bow'?.42:.62)
}
const src=fs.readFileSync('Assets/Sector17/Runtime/RangedCatalog.cs','utf8');
let count=0;
for(const m of src.matchAll(/Add\("([a-z_]+)","[^"]+",RangedFamily\.(\w+),(\d+),RangedAmmo\.\w+,RangedMode\.\w+,(\d+),([^;]+)\);/g)){
  const [,name,family,style,capacity,data]=m;
  if(!scores[name])throw Error(name);
  rng=parseInt(createHash('sha256').update(name).digest('hex').slice(0,8),16);
  const reload=parseFloat(data.split(',')[4])*(family==='Shotgun'&&[1,2].includes(+style)?.39:1);
  fire(name,family,0);fire(name,family,1);
  loading(name,family,reload,parseFloat(data.split('charge:')[1]),+capacity);
  count++
}
if(count!==Object.keys(scores).length)throw Error('Missing weapons: '+count);
for(const [id,f] of [['brass',3107],['hull',1357],['stone',571],['iron',1930],['plank',433]]){
  const b=new Track(.31);
  b.click(0,f,.82,.039);
  if(id==='brass'||id==='hull'){b.tone(.002,.58,f*1.35,.052);b.click(.094,f*.97,.26);b.click(.14,f,.12)}
  else if(id==='iron'){b.tone(.006,.37,f*.88,.06);b.tone(.01,.22,f*1.84,.045)}
  else for(let j=0;j<7;j++)b.noise(.006+j*.013,.45/(1+.38*j),id==='plank'?910:4330,.018);
  b.save('fall-'+id,.54)
}
console.log(count+' models, '+fs.readdirSync(dir).filter(f=>f.endsWith('.wav')).length+' sound files');
