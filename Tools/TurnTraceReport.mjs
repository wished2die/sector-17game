// Read-only trace summarizer; no Unity installation or GPU required.
import fs from 'node:fs';
import { pathToFileURL } from 'node:url';
import path from 'node:path';

export const stages = ['meadow', 'forest', 'post', 'lookout'];
export function statistics(v) {
  if (!v.length) return null;
  const a = [...v].sort((a,b) => a-b), at = q => a[Math.ceil(a.length*q)-1];
  return { n:a.length, median:at(.5), p95:at(.95), p99:at(.99), max:a.at(-1) };
}
export function readStage(csv) {
  const [header,...lines] = csv.trim().split(/\r?\n/);
  const keys=header.replace(/^\uFEFF/,'').split(',');
  for(const key of ['frame','elapsedMs','streamMs','gpuMs']) if(!keys.includes(key)) throw Error('Missing '+key);
  const frames=[], stream=[], gpu=[], cpuMain=[], cpuRender=[], stamps=new Set();
  for(let i=0;i<lines.length;i++) {
    const cells=lines[i].split(',');
    if(cells.length!==keys.length || cells.some(c=>!c.trim() || !Number.isFinite(Number(c)))) throw Error('Invalid sample row '+i);
    // Keep timestamps *as strings*: rounding 64-bit counters would drop valid frames.
    const n=k=>Number(cells[keys.indexOf(k)]), str=k=>cells[keys.indexOf(k)];
    if(n('frame')!==i || !(n('elapsedMs')>0) || n('streamMs')<0) throw Error('Bad frame/time at '+i);
    frames.push(n('elapsedMs')); stream.push(n('streamMs'));
    const stamp=str('frameStartTimestamp');
    if(stamp!==undefined && (!/[1-9]/.test(stamp) || stamps.has(stamp))) continue;
    if(stamp!==undefined) stamps.add(stamp);
    if(n('gpuMs')>0) gpu.push(n('gpuMs'));
    if(n('cpuMainActiveMs')>0) cpuMain.push(n('cpuMainActiveMs'));
    if(n('cpuRenderMs')>0) cpuRender.push(n('cpuRenderMs'));
  }
  return { frames:statistics(frames), streamingWork:statistics(stream),
    unityGpuMs:statistics(gpu), cpuMainActiveMs:statistics(cpuMain), cpuRenderMs:statistics(cpuRender),
    distinctTimingStamps:keys.includes('frameStartTimestamp')?stamps.size:null,
    // This is component-only arithmetic, not measured FPS or an emulated GPU.
    linearGpuTimeAt30PercentThroughputMs:statistics(gpu.map(v=>v/.30)) };
}
export function report(log) {
  const body=fs.readFileSync(log,'utf8');
  const field=r=>(body.match(r)||[])[1]?.trim()||null, data={};
  if(!['meadow','forest','post','lookout'].every(k=>body.includes('FOCUS_BENCH route=v4-travel stage='+k+' '))) throw Error('Incomplete or incompatible v4-travel route');
  for(const s of stages){
    data[s]=readStage(fs.readFileSync(log+'.'+s+'.csv','utf8'));
    if(data[s].frames?.n!==600) throw Error('Expected 600 samples at '+s);
  }
  return { source:path.resolve(log), renderer:field(/^\s*Renderer:\s*(.+)$/m),
    scenario:field(/^(HEATH start .+)$/m), settings:field(/^(TURN_DETAIL .+)$/m),
    timings:'milliseconds; nearest-rank percentiles. Wall intervals include pacing/waits. Null = unavailable, not zero.',
    gpuBudget:'Frame timings alone do not measure device utilization.', stages:data };
}
if(process.argv[1] && import.meta.url===pathToFileURL(path.resolve(process.argv[1])).href){
  try{if(process.argv.length!==3)throw Error('Usage: node Tools/TurnTraceReport.mjs PATH_TO_UNITY_LOG'); console.log(JSON.stringify(report(process.argv[2]),null,2));}
  catch(e){console.error(e.message);process.exitCode=1;}
}
