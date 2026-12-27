import test from 'node:test';
import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {readStage,statistics} from './TurnTraceReport.mjs';
import {sampleLoad,parseConfig} from './WatchTurnBudget.mjs';
const cap=['Build/Latest/Sector17.exe','1920','1080','dx11','5','--allow-sampled-duty'];
test('no-argument guard exits before querying GPU or starting any process',()=>{
 const p=spawnSync(process.execPath,[fileURLToPath(new URL('./WatchTurnBudget.mjs',import.meta.url))],{encoding:'utf8'});
 assert.equal(p.status,1);assert.match(p.stderr,/Not launched/);assert.equal(p.stdout,'');
});
test('opt-in and bounded settings are required',()=>{
 assert.equal(parseConfig(cap).fps,5);
 for(const args of [[],cap.slice(0,5),cap.with(4,'0'),cap.with(4,'11'),cap.with(1,'320'),cap.with(3,'auto'),cap.with(5,'-force')])
   assert.throws(()=>parseConfig(args));
});
test('telemetry fail-closed and nearest-rank percentiles',()=>{
 for(const bad of ['N/A','', '31%', '0,32','-1','101','0.0','0\nNaN'])assert.throws(()=>sampleLoad(bad));
 for(const n of [0,30,31,100])assert.equal(sampleLoad(' '+n+' '),n);
 assert.equal(statistics([]),null);assert.equal(statistics(Array.from({length:100},(_,i)=>i+1)).p99,99);
});
test('zero GPU is unknown; historical timestamps never guessed',()=>{
 const r=readStage('frame,elapsedMs,streamMs,gpuMs\n0,16,3,0\n1,12,2,0');
 assert.equal(r.unityGpuMs,null);assert.equal(r.linearGpuTimeAt30PercentThroughputMs,null);assert.equal(r.distinctTimingStamps,null);
 assert.equal(r.streamingWork.p95,3);assert.equal(r.frames.n,2);
});
test('delayed counters deduplicated without rounding 64-bit timestamps',()=>{
 const rows='frame,elapsedMs,streamMs,gpuMs,frameStartTimestamp,cpuMainActiveMs,cpuRenderMs\n0,200,4,0,0,0,0\n1,200,2,3,9007199254740992,4,2\n2,200,2,3,9007199254740992,4,2\n3,200,1,6,9007199254740993,5,3';
 const r=readStage(rows);assert.equal(r.frames.n,4);assert.equal(r.distinctTimingStamps,2);
 assert.equal(r.unityGpuMs.n,2);assert.equal(r.cpuMainActiveMs.n,2);assert.equal(r.linearGpuTimeAt30PercentThroughputMs.p95,20);
});
test('corrupt/truncated samples rejected',()=>{
 for(const t of ['frame,elapsedMs,streamMs,gpuMs\n1,2,0,0','frame,elapsedMs,streamMs,gpuMs\n0,2,0,N/A',
 'frame,elapsedMs,streamMs,gpuMs\n0,2,,3','frame,elapsedMs,streamMs\n0,2,0'])
   assert.throws(()=>readStage(t));
});

import {compare} from './CompareTurnEvidence.mjs';
import {stages} from './TurnTraceReport.mjs';
test('A/B checks effective settings and measured availability',()=>{
 const stat={n:600,p95:6,p99:8};
 const stub={settings:{width:1920,height:1080,api:'dx11',fps:5,uuid:'GPU-test',assemblySha256:'test'},
 summary:{settings:'TURN_DETAIL target=1920x1080 testFps=5 timing=True pixels=0 rays=False quality=3 seed=731923',renderer:'GPU',sampledBoardPercent:{n:10,max:26},
 stages:Object.fromEntries(stages.map(s=>[s,{frames:stat,streamingWork:stat,unityGpuMs:null}]))}};
 const b=structuredClone(stub);b.summary.stages.meadow.streamingWork={...stat,p95:4};
 assert.equal(compare(stub,b).route.meadow.streamingWork.delta95ms,-2);assert.equal(compare(stub,b).route.meadow.unityGpuMs,null);
 b.settings.api='dx12';assert.throws(()=>compare(stub,b));b.settings.api='dx11';b.summary.sampledBoardPercent.max=31;assert.throws(()=>compare(stub,b));
});

// The legacy PowerShell entry point must not bypass the opt-in rule.
test('legacy PowerShell wrapper defaults offline and rejects unsafe legacy flags',{skip:process.platform!=='win32'},()=>{
 const script=fileURLToPath(new URL('./Compare-Turns.ps1',import.meta.url));
 const invoke=(...args)=>spawnSync('powershell.exe',['-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',script,...args],{encoding:'utf8'});
 const offline=invoke();assert.equal(offline.status,0);assert.match(offline.stdout,/Offline mode: no player/);
 const rejected=invoke('-QuarterGPU');assert.notEqual(rejected.status,0);assert.match(rejected.stderr,/Not launched/);
 const missing=invoke('-AllowSampledDuty');assert.notEqual(missing.status,0);assert.match(missing.stderr,/mandatory/);
});
