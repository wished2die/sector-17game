// Optional sampled-duty diagnostic. Default invocation must never start a renderer.
// This does NOT implement a hard resource allocation or emulate another GPU.
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {spawn,execFileSync} from 'node:child_process';
import {createInterface} from 'node:readline';
import {createHash} from 'node:crypto';
import {performance} from 'node:perf_hooks';
import {report,statistics} from './TurnTraceReport.mjs';

const root=path.dirname(path.dirname(fileURLToPath(import.meta.url))), maxLoad=30;
export function parseConfig(args) {
  if(args.length!==6 || args[5]!=='--allow-sampled-duty') throw Error(
    'Not launched: a hard 30% per-process GPU limit is unavailable here. Offline: node Tools/TurnTraceReport.mjs <log>. '+
    'Only for an explicitly accepted sampled-duty approximation: node Tools/WatchTurnBudget.mjs <build/Sector17.exe> <width> <height> <dx11|dx12> <1..10 fps> --allow-sampled-duty');
  const [exe,width,height,api,fps]=args;
  for(const [x,min,max] of [[width,640,8192],[height,360,8192],[fps,1,10]])
    if(!/^\d+$/.test(x) || +x<min || +x>max) throw Error('Invalid resolution/frame pacing');
  if(!['dx11','dx12'].includes(api)) throw Error('Explicit dx11 or dx12 required');
  return {exe,width:+width,height:+height,api,fps:+fps};
}
const delay=ms=>new Promise(r=>setTimeout(r,ms));
const binaryHash=b=>createHash('sha256').update(b).digest('hex');
export function sampleLoad(line){
  if(!/^\d{1,3}$/.test(line.trim()) || +line>100)throw Error('Missing/invalid utilization: '+line);
  return +line;
}
export async function run(cfg) {
  if(process.platform!=='win32')throw Error('Windows standalone required');
  const executable=fs.realpathSync(path.resolve(cfg.exe));
  const rel=path.relative(fs.realpathSync(path.join(root,'Build')),executable);
  if(rel.startsWith('..'+path.sep)||path.isAbsolute(rel)||path.basename(executable).toLowerCase()!=='sector17.exe') throw Error('Select a local Sector17.exe inside this checkout Build directory');
  const asm=fs.readFileSync(path.join(path.dirname(executable),'Sector17_Data','Managed','Assembly-CSharp.dll'));
  if(!asm.includes(Buffer.from('-sector17-test-fps=','utf16le')))throw Error('Player lacks first-party test pacing; refusing unpaced start');
  const busy=execFileSync('powershell.exe',['-NoProfile','-NonInteractive','-Command',
    "@(Get-Process -Name Unity,Sector17 -ErrorAction SilentlyContinue).Count"],{encoding:'utf8',timeout:8000,windowsHide:true}).trim();
  if(busy!=='0')throw Error('Unity/Sector17 already running; nothing was stopped');
  const smi=path.join(process.env.SystemRoot,'System32','nvidia-smi.exe');
  const info=execFileSync(smi,['--query-gpu=index,name,uuid','--format=csv,noheader,nounits'],{encoding:'utf8',timeout:4000,windowsHide:true}).trim().split(/\r?\n/);
  if(info.length!==1)throw Error('A single unambiguous NVIDIA adapter is required');
  const [,adapter,uuid]=info[0].split(',').map(s=>s.trim());
  if(!adapter||!uuid?.startsWith('GPU-'))throw Error('NVIDIA adapter identity missing');
  const base=path.join(root,'Build','TurnPerf');fs.mkdirSync(base,{recursive:true});
  // Exclusive lock; a hard system interruption leaves a stale lock, never bypass it.
  const lock=path.join(base,'.sampled-duty.lock');fs.mkdirSync(lock);
  let mon,player,monitorError='',live=false,phase='preflight',rows=[],playRows=[],pExit,done=false;
  const start=performance.now(); let last=start;
  const shutdown=()=>{live=false;if(player && player.exitCode===null && !player.signalCode)player.kill(); if(mon && mon.exitCode===null && !mon.signalCode)mon.kill();};
  const signal=()=>{monitorError='Interrupted';shutdown();}; process.once('SIGINT',signal);process.once('SIGTERM',signal);process.once('exit',shutdown);
  let dest;
  try {
    dest=fs.mkdtempSync(path.join(base,'duty-')); const log=path.join(dest,'player.log');
    const config={...cfg,exe:executable,assemblySha256:binaryHash(asm),adapter,uuid,runAt:new Date().toISOString(),
      policy:'sampled device-wide busy (%); fail at first observed value >30. Not a hard cap, not weaker hardware. Unchanged quality must be verified separately.'};
    fs.writeFileSync(path.join(dest,'settings.json'),JSON.stringify(config,null,2));
    mon=spawn(smi,['--id='+uuid,'--query-gpu=utilization.gpu','--format=csv,noheader,nounits','-lms','200'],{windowsHide:true,stdio:['ignore','pipe','ignore']});
    const fail=s=>{monitorError ||= s;shutdown();};
    mon.on('error',e=>fail(e.message));
    mon.on('exit',()=>{if(!done && !monitorError) fail('Utilization monitor exited');});
    createInterface({input:mon.stdout}).on('line',line=>{
      if(done||monitorError)return;
      try{
        last=performance.now(); const load=sampleLoad(line), rec={ms:Math.round(last-start),phase,load};
        rows.push(rec);if(live)playRows.push(load);
        if(load>maxLoad)fail('Sampled board utilization exceeded 30% ('+load+'%)');
      }catch(e){fail(e.message);}
    });
    while(!monitorError && (rows.length<5 || performance.now()-start<2000)){
      if(performance.now()-last>2500 || performance.now()-start>6000) fail('Utilization monitor startup timeout');
      else await delay(50);
    }
    if(monitorError) throw Error(monitorError);
    if(rows.some(r=>r.load>15)) throw Error('Preflight load above 15%; not enough headroom to start');
    phase='player';live=true;
    const cmd=['-batchmode','-force-d3d'+cfg.api.slice(2),'-screen-fullscreen','0','-screen-width',String(cfg.width),'-screen-height',String(cfg.height),
      '-sector17-landscape','-sector17-landscape-current','-sector17-turn-detail','-sector17-test-fps='+cfg.fps,'-logFile',log];
    player=spawn(executable,cmd,{cwd:path.dirname(executable),windowsHide:true,stdio:'ignore'});
    player.on('error',e=>{pExit=-1;fail(e.message);});
    player.on('exit',(c)=>{pExit=c??-1;live=false;});
    const limit=performance.now()+120000+3400000/cfg.fps;
    while(pExit===undefined && !monitorError){
      if(performance.now()-last>1800)fail('No current GPU utilization telemetry');
      else if(performance.now()>limit)fail('Player benchmark timeout');
      else await delay(50);
    }
    if(monitorError)throw Error(monitorError);
    if(pExit!==0||playRows.length<2)throw Error('Incomplete player run or insufficient telemetry');
    const summary=report(log);
    if(!summary.renderer?.toLowerCase().includes(adapter.toLowerCase()))throw Error('Active Unity adapter did not match monitored device');
    if(!summary.settings?.includes('target='+cfg.width+'x'+cfg.height) || !summary.settings?.includes('testFps='+cfg.fps+' '))throw Error('Unity did not confirm requested pacing/render target');
    const evidence={...summary,sampledBoardPercent:statistics(playRows),sampleMeanBoardPercent:playRows.reduce((a,b)=>a+b)/playRows.length,
      note:'Device-wide observed samples only. Short bursts between samples are not bounded. Frame wall times include pacing, not unrestricted FPS.'};
    fs.writeFileSync(path.join(dest,'summary.json'),JSON.stringify(evidence,null,2));
    return dest;
  }catch(e){if(dest)fs.writeFileSync(path.join(dest,'incomplete.txt'),String(e.message));throw Error((dest?dest+': ':'')+e.message);}
  finally{
    done=true;shutdown();
    if(dest)fs.writeFileSync(path.join(dest,'duty.csv'),'ms,phase,boardBusyPercent\n'+rows.map(r=>[r.ms,r.phase,r.load].join(',')).join('\n')+'\n');
    fs.rmdirSync(lock); process.removeListener('SIGINT',signal);process.removeListener('SIGTERM',signal);process.removeListener('exit',shutdown);
  }
}
if(process.argv[1] && import.meta.url===pathToFileURL(path.resolve(process.argv[1])).href){
  try{console.log(await run(parseConfig(process.argv.slice(2))));}catch(e){console.error(e.message);process.exitCode=1;}
}
