// Compare two *complete, guarded* runs from WatchTurnBudget under identical recorded settings.
// A screenshot hash difference is not automatically a quality regression (e.g. temporal noise).
import fs from 'node:fs';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {stages} from './TurnTraceReport.mjs';
const read=(dir,file)=>JSON.parse(fs.readFileSync(path.join(dir,file),'utf8'));
export function compare(A,B) {
  for(const k of ['width','height','api','fps','uuid'])if(A.settings[k]!==B.settings[k] || A.settings[k]===undefined)throw Error('Settings differ/missing: '+k);
  if(!A.summary.settings || !A.summary.settings.includes('quality=') || A.summary.settings!==B.summary.settings || A.summary.renderer!==B.summary.renderer)
    throw Error('Mismatch in effective Unity quality/target, device, timing mode or test pacing');
  for(const c of [A.summary,B.summary]){
    if(!(c.sampledBoardPercent?.n>1 && c.sampledBoardPercent.max<=30 && c.sampledBoardPercent.max>=0))throw Error('No valid sampled-duty record');
  }
  const route={};
  for(const s of stages) {
    const a=A.summary.stages[s],b=B.summary.stages[s];if(a?.frames?.n!==600||b?.frames?.n!==600)throw Error('Missing 600-frame stage: '+s);
    route[s]={};
    for(const k of ['cpuMainActiveMs','cpuRenderMs','unityGpuMs','streamingWork','frames']){
      const x=a[k],y=b[k];
      route[s][k]=(!x||!y)?null:{n:[x.n,y.n],before95:x.p95,after95:y.p95,delta95ms:y.p95-x.p95,before99:x.p99,after99:y.p99,delta99ms:y.p99-x.p99};
    }
  }
  return {assembly:[A.settings.assemblySha256,B.settings.assemblySha256],effective:A.summary.settings,adapter:A.summary.renderer,
    note:'Negative deltas are shorter. frames includes intentional pacing; not native FPS. Confirm visuals using saved captures; never infer pixel parity from identical settings.',route};
}
if(process.argv[1] && import.meta.url===pathToFileURL(path.resolve(process.argv[1])).href){
 try{
   if(process.argv.length!==4)throw Error('Usage: node Tools/CompareTurnEvidence.mjs <before duty directory> <after duty directory>');
   const runs=process.argv.slice(2).map(d=>({settings:read(d,'settings.json'),summary:read(d,'summary.json')}));
   console.log(JSON.stringify(compare(...runs),null,2));
 }catch(e){console.error(e.message);process.exitCode=1;}
}
