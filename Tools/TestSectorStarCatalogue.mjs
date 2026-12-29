// CPU-only oracle and source contract. No Unity, graphics API, network or file writes.
import assert from "node:assert/strict";
import { readFileSync as file } from "node:fs";
const read=p=>file(new URL("../"+p,import.meta.url),"utf8");
const cs=read("Assets/Sector17/Runtime/SectorStarSkyPass.cs");
const sh=read("Assets/Resources/Sector17/SectorStarSky.shader");
const owner=read("Assets/Sector17/Runtime/HdrpWorldLighting.cs");
const pipeline=read("Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/HDRenderPipeline.RenderGraph.cs");
const tau=Math.PI*2;
const n=Number(cs.match(/FieldStars=(\d+)/)[1]),bn=Number(cs.match(/BandStars=(\d+)/)[1]);
assert.equal(n,Number(sh.match(/FIELD_COUNT=(\d+)u/)[1]));assert.equal(n+bn,22528);
assert.ok(owner.indexOf("customPasses.Add(sectorStars)")>=0&&owner.indexOf("customPasses.Add(sectorStars)")<owner.indexOf("customPasses.Add(shatteredMoon)"));
assert.match(owner,/shatteredMoonVolume.injectionPoint\s*=\s*CustomPassInjectionPoint.AfterOpaqueAndSky/);
const a=pipeline.indexOf("CustomPassInjectionPoint.AfterOpaqueAndSky"),b=pipeline.indexOf("colorBuffer = RenderOpaqueFog",a),c=pipeline.indexOf("RenderClouds(m_RenderGraph",b);
assert.ok(a>0&&b>a&&c>b);assert.match(sh,/ZTest Equal ZWrite Off Blend One One ColorMask RGB/);
assert.match(cs,/ctx.hdCamera.camera!=eye/);assert.match(cs,/Visibility<=.0001f\|\|!material\|\|eye.orthographic\)return/);
assert.doesNotMatch(sh,/\b(?:for|while)\s*\(|TEXTURE\w*\(|SAMPLE_TEXTURE/);
assert.doesNotMatch(cs,/new (?:Mesh|GameObject|Light|ComputeBuffer|Texture)/);
assert.equal((cs.match(/\.DrawProcedural\(/g)||[]).length,1);
assert.match(sh,/mul\(UNITY_MATRIX_VP,float4\(world,0\.\)\)/);
const dot=(a,b)=>a.reduce((s,x,i)=>s+x*b[i],0),unit=a=>a.map(x=>x/Math.hypot(...a));
const clamp=x=>Math.min(1,Math.max(0,x)),smooth=x=>(x=clamp(x),x*x*(3-2*x));
const hash=x=>(x=Math.imul(x^(x>>>16),0x7feb352d),x=Math.imul(x^(x>>>15),0x846ca68b),(x^(x>>>16))>>>0);
const r=(i,k)=>(hash(i+Math.imul(k,0x9e3779b9))>>>8)/16777216;
const X=[.85607,.51686,0],Y=[-.40546,.67157,.62004],N=[.32010,-.53017,.78448];
function catalog(i){
 const l=tau*r(i,1),c=Math.cos(l),s=Math.sin(l);
 if(i<n){const y=r(i,2)*2-1,q=Math.sqrt(1-y*y);return [q*c,y,q*s];}
 const w=.075+.13*r(i,3),t=.028*s+.022*2*s*c+.011*(3*s-4*s*s*s);
 const y=t+(r(i,4)+r(i,5)+r(i,6)-1.5)*w+(r(i,7)<.43?-.028:.016);
 return unit(X.map((v,k)=>v*c+Y[k]*s+N[k]*y));
}
const dirs=Array.from({length:n+bn},(_,i)=>catalog(i));
assert.deepEqual(dirs[18888],catalog(18888));assert.ok(dirs.every(v=>Math.abs(dot(v,v)-1)<1e-10));
const shoulder=dirs.slice(0,n).filter(d=>Math.abs(dot(d,N))<.15).length;
const band=dirs.slice(n).filter(d=>Math.abs(dot(d,N))<.15).length;
assert.ok(band>shoulder*4);
const field=Array.from({length:8},(_,k)=>dirs.slice(0,n).filter(d=>Math.floor((d[1]+1)*4)==k).length);
assert.ok(Math.max(...field)/Math.min(...field)<1.2);
function visibility(open,dark,clarity,trans){return open?smooth((dark-.48)/.52)*(.2+.8*clamp(clarity))*clamp(trans):0;}
assert.equal(visibility(true,0,1,1),0);assert.equal(visibility(true,1,1,1),1);assert.equal(visibility(false,1,1,1),0);assert.equal(visibility(true,1,1,0),0);
for(let s=1;s<=100;s++)assert.ok(visibility(true,s/100,1,1)>=visibility(true,(s-1)/100,1,1));
const phase=(t,p)=>(t/p-Math.floor(t/p))*tau;
const shine=(i,t)=>1+(.68*Math.sin(phase(t,192)*(16+Math.floor(r(i,10)*33))+tau*r(i,11))+.32*Math.sin(phase(t,192)*(37+Math.floor(r(i,11)*29))+tau*r(i,10)))*(.17-.095*clamp(dirs[i][1]));
let min=2,max=0,maxDelta=0,maxSeam=0;
for(let i=0;i<dirs.length;i+=173){for(let j=0;j<197;j++){const v=shine(i,j*1.03);min=Math.min(min,v);max=Math.max(max,v);maxDelta=Math.max(maxDelta,Math.abs(v-shine(i,j*1.03+1/24)));}maxSeam=Math.max(maxSeam,Math.abs(shine(i,192-1e-6)-shine(i,192+1e-6)));}
assert.ok(min>=.83&&max<=1.17&&maxDelta<.015&&maxSeam<.000002);
const sumPsf=(phaseX,phaseY,sigma)=>{let sum=0;for(let x=-8;x<=8;x++)for(let y=-8;y<=8;y++){
 const r2=((x-phaseX)**2+(y-phaseY)**2)/(9*sigma*sigma);sum+=clamp((2**(-6.492*r2)-.0111)/.9889);
}return sum;};
let peakSpread=0;for(const sigma of [.55,.68,1.03,1.4,2.4]){const e=[];for(let x=0;x<=8;x++)for(let y=0;y<=8;y++)e.push(sumPsf(x/8,y/8,sigma));const spread=Math.max(...e)/Math.min(...e)-1;peakSpread=Math.max(peakSpread,spread);}
assert.ok(peakSpread<.065);
const visibleAbove=dirs.filter(x=>x[1]>.012).length;
console.log(JSON.stringify({result:"PASS",stars:dirs.length,aboveHorizon:visibleAbove,fieldInGalacticBelt:shoulder,bandInSameBelt:band,fieldEqualAreaLatitudeBins:field,twinkle:[min,max],largest24fpsStep:maxDelta,maxLoopSeam:maxSeam,maxSubpixelFluxSpread:peakSpread,stellarDrawsAtNight:1,stellarDrawsAtNoon:0},null,2));
