using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Diagnostics only. The measured loop allocates no rows or strings and never writes to disk.
        struct TurnSample
        {
            double frameMs,gpuMs,cpuMainActiveMs,cpuRenderMs;
            ulong timingStamp;
            float streamMs;
            long allocated;
            int chunks, collections, activity;
            internal void Start(ZoneWorld world,long before)
            {
                streamMs=world.StreamWorkMs;
                chunks=world.StreamChunkCount;
                allocated=GC.GetAllocatedBytesForCurrentThread()-before;
                activity=world.LastStreamActivity;
            }
            internal void Finish(double elapsed,FrameTiming timing)
            {
                frameMs=elapsed;gpuMs=timing.gpuFrameTime;
                timingStamp=timing.frameStartTimestamp;
                cpuMainActiveMs=Math.Max(0,timing.cpuMainThreadFrameTime-timing.cpuMainThreadPresentWaitTime);
                cpuRenderMs=timing.cpuRenderThreadFrameTime;
                collections=GC.CollectionCount(0);
            }
            internal static void Write(string stage,TurnSample[] samples)
            {
                string log=Application.consoleLogPath;
                if(string.IsNullOrEmpty(log))return;
                using var output=new StreamWriter(log+"."+stage+".csv",false);
                output.WriteLine("frame,elapsedMs,streamMs,streamAllocBytes,chunks,gc,activity,gpuMs,frameStartTimestamp,cpuMainActiveMs,cpuRenderMs");
                for(int i=0;i<samples.Length;i++)
                {
                    var s=samples[i];
                    output.WriteLine(FormattableString.Invariant(
                        $"{i},{s.frameMs:F4},{s.streamMs:F4},{s.allocated},{s.chunks},{s.collections},{s.activity},{s.gpuMs:F4},{s.timingStamp},{s.cpuMainActiveMs:F4},{s.cpuRenderMs:F4}"));
                }
            }
        }

        bool landscapeRun;
        // Repeatable standalone camera path. Never opens a player's save.
        IEnumerator MeasureLandscape()
        {
            landscapeRun=verifying=verifySketchWorld=SaveDisk.TestMode=true;
            var args=Environment.GetCommandLineArgs();
            bool latestRoute=Array.IndexOf(args, "-sector17-landscape-current")>=0;
            bool legacyQuarter=Array.IndexOf(args, "-sector17-quarter-gpu")>=0;
            int testFps=legacyQuarter?5:-1;
            const string limitArg="-sector17-test-fps=";
            foreach(string arg in args)if(arg.StartsWith(limitArg,StringComparison.Ordinal))
            {
                if(!int.TryParse(arg.Substring(limitArg.Length),out testFps)||testFps<1||testFps>240)
                {
                    Debug.LogError("Invalid -sector17-test-fps: expected 1..240; benchmark cancelled.");
                    Application.Quit(2);yield break;
                }
            }
            bool traceTurns=Array.IndexOf(args,"-sector17-turn-detail")>=0 || testFps>0;
            if(legacyQuarter)Debug.LogWarning("Legacy quarter-GPU timing simulation replaced with fixed benchmark FPS; this is not a hardware GPU limit.");
            ulong previousTimingStamp=0;
            var timing=traceTurns?new FrameTiming[1]:null;
            var samples=traceTurns?new TurnSample[600]:null;
            bool warmVista=Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-vista-warm")>=0;
            verifyTerrainVersion=latestRoute?4:3;
            verifyShopVersion=verifyBridgeStyleVersion=verifyUrbanStyleVersion=verifyWorldLayoutVersion=1;
            if(latestRoute){verifyWorldLayoutVersion=SketchRegion.CurrentLayout;verifyUrbanStyleVersion=3;}
            Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=testFps;
            AudioListener.volume=0;
            if(testFps<0)monitor.Pixels=640; // Preserve legacy benchmark mode; paced A/B uses actual graphics settings.
            yield return null;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            Begin(731923,AntiMemory,newWorld:true,respawn:true);
            Debug.Log($"HEATH start seed 731923 | {Screen.width} x {Screen.height} DXR {monitor.UseRays} | world {timer.Elapsed.TotalMilliseconds:F1} ms");
            SelectBelt(BeltCount-1);
            RefreshHeldItem();
            armSpace.gameObject.SetActive(false);
            // A minimized swapchain can skip drawing entirely. Always render the same
            // camera, post-processing and DXR path, independent of desktop visibility.
            bool uhd=traceTurns && Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-turn-4k")>=0;
            var target=RenderTexture.GetTemporary(uhd?3840:Screen.width,uhd?2160:Screen.height,24,RenderTextureFormat.Default);
            if(traceTurns)Debug.Log($"TURN_DETAIL target={target.width}x{target.height} testFps={testFps} timing={FrameTimingManager.IsFeatureEnabled()} pixels={monitor.Pixels} rays={monitor.UseRays} quality={QualitySettings.GetQualityLevel()} seed=731923");
            eye.enabled=false;
            eye.targetTexture=target;
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            string directory=testFps>0 && !string.IsNullOrEmpty(Application.consoleLogPath)
                ?Application.consoleLogPath+".captures":Path.Combine(Application.temporaryCachePath,"PlayerCheck");
            Directory.CreateDirectory(directory);
            void ReadView(string name)
            {
                var previous=RenderTexture.active;
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                RenderTexture.active=previous;
                File.WriteAllBytes(Path.Combine(directory,name+".png"),image.EncodeToPNG());
            }
            void DrawView(){world.SubmitUnderstoryForCapture(eye);world.SubmitFocusForManualCamera();eye.Render();}
            void Shot(string name){DrawView();ReadView(name);}
            var sketch=world.Sketch;
            Vector2 Patch(int biome,Vector2 origin)
            {
                float best=-100;
                Vector2 selected=origin;
                for(int j=-12;j<=12;j++) for(int i=-12;i<=12;i++)
                {
                    var p=origin+new Vector2(i*47,j*47);
                    if(sketch.Water(p)>-22 || sketch.Road(p)>-13 || sketch.Rail(p)>-20 ||
                       world.SketchOccupied(p) || sketch.Mountain(p)>.3f)continue;
                    float score=sketch.BiomeWeights(p)[biome]-(i*i+j*j)*.0004f;
                    if(score>best) {best=score;selected=p;}
                }
                return selected;
            }
            var wood=Patch(0,SketchRegion.FromPixel(630,481));
            var grass=Patch(3,SketchRegion.FromPixel(681,718));
            var route=new[]{grass,wood,new Vector2(24,13),grass};
            string[] names={"meadow","forest","post","lookout"};
            var endFrame=new WaitForEndOfFrame();
            for(int stage=0;stage<route.Length;stage++)
            {
                var place=route[stage];
                float elevation=stage==3?123:stage==1?.35f:.18f;
                var start=new Vector3(place.x,world.Height(place.x,place.y)+elevation,place.y);
                timer.Restart();
                world.LoadAround(start,true);
                for(int i=0;i<16;i++) world.LoadAround(start,false);
                double loaded=timer.Elapsed.TotalMilliseconds;
                ViewV3Scene(place,place+Vector2.up,elevation,stage==3?8:stage==2?0:12);
                controller.enabled=false;
                eye.transform.localPosition=Vector3.up*1.58f;
                noticeUntil=0;
                for(int i=0;i<42;i++){world.TickStreamVisualFrame(pawn.position);DrawView();yield return endFrame;}
                ReadView("heath-"+names[stage]);
                // Diagnostics only: recorder memory is bounded and returned on every exit.
                using var tris=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);
                using var batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count",1);
                long triSum=0,batchSum=0,baseSum=0,extraSum=0;
                int renderSamples=0,batchSamples=0,submittedMax=0,nearFrames=0;
                double maxStream=0; int maxChunks=0;
                int vistaPages=0,vistaTrees=0,vistaFar=0,vistaResident=0,vistaRoutes=0;
                float vistaRange=0;
                void SampleVista()
                {
                    vistaPages=Math.Max(vistaPages,world.VistaCanopyPages);
                    vistaTrees=Math.Max(vistaTrees,world.VistaCanopyTrees);
                    vistaFar=Math.Max(vistaFar,world.VistaCanopyFarTrees);
                    vistaResident=Math.Max(vistaResident,world.VistaCanopyResident);
                    vistaRange=Mathf.Max(vistaRange,world.VistaCanopyRange);
                    if(world.VistaRoutesReady)vistaRoutes++;
                }
                var times=new double[600];
                timer.Restart();
                double prev=0;
                for(int i=0;i<times.Length;i++)
                {
                    long bytes=traceTurns?GC.GetAllocatedBytesForCurrentThread():0;
                    float f=i/(float)times.Length;
                    var point=place+new Vector2(1.7f*Mathf.Sin(f*6.28f),stage==2?0:f*8);
                    if(latestRoute)point=place+new Vector2(26f*Mathf.Sin(f*5.7f),f*200f);
                    pawn.position=new Vector3(point.x,world.Height(point.x,point.y)+elevation,point.y);
                    pawn.rotation=Quaternion.Euler(0,360*f+(latestRoute && (i/75)%2==1?180f:0f),0);
                    if(i%8==0)world.LoadAround(pawn.position,false);
                    else world.TickStreamVisualFrame(pawn.position);
                    if(traceTurns){samples[i].Start(world,bytes);FrameTimingManager.CaptureFrameTimings();}
                    DrawView();
                    yield return endFrame;
                    // Engine timings arrive asynchronously. Missing/duplicate timestamps are not measurements.
                    FrameTiming sample=default;
                    if(traceTurns && FrameTimingManager.GetLatestTimings(1,timing)>0 &&
                       timing[0].frameStartTimestamp>previousTimingStamp)
                    {
                        sample=timing[0];previousTimingStamp=sample.frameStartTimestamp;
                    }
                    double now=timer.Elapsed.TotalMilliseconds;
                    times[i]=now-prev;prev=now;
                    if(traceTurns)samples[i].Finish(times[i],sample);
                    if(tris.Valid && tris.Count>0 && tris.LastValue>0){triSum+=tris.LastValue;renderSamples++;}
                    if(batches.Valid && batches.Count>0 && batches.LastValue>0){batchSum+=batches.LastValue;batchSamples++;}
                    baseSum+=world.FocusNearBaseline;extraSum+=world.FocusNearExtras;
                    if(world.FocusNearBaseline>0)nearFrames++;
                    submittedMax=Mathf.Max(submittedMax,world.FocusRenderedInstances);
                    maxStream=Math.Max(maxStream,world.StreamWorkMs);
                    maxChunks=Mathf.Max(maxChunks,world.StreamChunkCount);
                    SampleVista();
                }
                if(traceTurns)TurnSample.Write(names[stage],samples);
                Array.Sort(times);
                if(stage==0)
                {
                    pawn.position=start+Vector3.forward*8;
                    pawn.position=new Vector3(pawn.position.x,world.Height(pawn.position.x,pawn.position.z)+.12f,pawn.position.z);
                    pawn.rotation=Quaternion.Euler(0,43,0);
                    eye.transform.localRotation=Quaternion.Euler(17,0,0);
                    Shot("heath-wildflowers");
                }
                if(stage==0)
                {
                    pawn.position=start;pawn.rotation=Quaternion.identity;
                    clock=ShiftLength*.213f;
                    RunCommand("weather sun");
                    var light=-sun.transform.forward;
                    pawn.rotation=Quaternion.Euler(0,Mathf.Atan2(light.x,light.z)*Mathf.Rad2Deg+19,0);
                    eye.transform.localRotation=Quaternion.Euler(-6,0,0);
                    Shot("heath-sun");
                    RunCommand("weather cloudy");
                    Shot("heath-cloudy");
                    RunCommand("weather auto");
                }
                if(stage<2)
                {
                    pawn.position=start;
                    if(stage==1)
                    {
                        var trees=generated.GetComponentsInChildren<FellableTree>();
                        float bestGap=0;
                        for(int dz=-6;dz<=6;dz+=2)for(int dx=-6;dx<=6;dx+=2)
                        {
                            var candidate=new Vector2(place.x+dx,place.y+dz);
                            float gap=100;
                            foreach(var tree in trees)
                            {
                                var t=tree.transform.position;
                                gap=Mathf.Min(gap,(candidate-new Vector2(t.x,t.z)).sqrMagnitude);
                            }
                            if(gap<=bestGap)continue;
                            bestGap=gap;
                            pawn.position=new Vector3(candidate.x,world.Height(candidate.x,candidate.y)+.27f,candidate.y);
                        }
                    }
                    pawn.rotation=Quaternion.Euler(0,stage==1?124:32,0);
                    eye.transform.localRotation=Quaternion.Euler(stage==1?-12:8,0,0);
                    Shot("heath-"+names[stage]+"-wind-a");
                    yield return new WaitForSecondsRealtime(.91f);
                    Shot("heath-"+names[stage]+"-wind-b");
                }
                if(stage==3)
                {
                    var d=sketch.CentralMassif-place;
                    pawn.rotation=Quaternion.Euler(0,Mathf.Atan2(d.x,d.y)*Mathf.Rad2Deg,0);
                    eye.transform.localRotation=Quaternion.Euler(4,0,0);
                    Shot("heath-pass");
                }
                Debug.Log($"HEATH {names[stage]} {place} far={eye.farClipPlane:F0} | load {loaded:F0} ms | {times.Length*1000/prev:F1} fps median={times[300]:F2}ms p95={times[570]:F2}ms");
                Debug.Log($"FOCUS_BENCH route={(latestRoute?"v4-travel":"legacy-rotate")} stage={names[stage]} n={times.Length} maxFrameMs={times[599]:F2} p99Ms={times[593]:F2} streamMaxMs={maxStream:F2} residentChunksPeak={maxChunks} nearFrames={nearFrames} nearAnchorAvg={baseSum/(double)times.Length:F1} nearExtraAvg={extraSum/(double)times.Length:F1} nearPlacementRatio={(baseSum>0?(baseSum+extraSum)/(double)baseSum:-1d):F2} drawnFocusPeak={submittedMax} trisAvg={(renderSamples>0?triSum/renderSamples:-1)} batchesAvg={(batchSamples>0?batchSum/batchSamples:-1)} unityAllocatedMiB={Profiler.GetTotalAllocatedMemoryLong()/1048576d:F1} unityReservedMiB={Profiler.GetTotalReservedMemoryLong()/1048576d:F1} lodBias={QualitySettings.lodBias:F2}");
                Debug.Log($"VISTA_BENCH route={(latestRoute?"v4-travel":"legacy-rotate")} stage={names[stage]} pagesPeak={vistaPages} treesPeak={vistaTrees} farTrees800Peak={vistaFar} residentPeak={vistaResident} rangeM={vistaRange:F0} roadMaskFrames={vistaRoutes}");
                if(stage==3 && warmVista)
                {
                    // Independent quality capture with a stationary 123m viewpoint. The timed
                    // 600-frame cross-version path above has already finished and is unchanged.
                    float until=Time.realtimeSinceStartup+2f,deadline=until+3f;
                    int warmFrames=0;
                    while(Time.realtimeSinceStartup<until ||
                          (Time.realtimeSinceStartup<deadline && (!world.VistaRoutesReady || world.VistaCanopyFarTrees==0)))
                    {
                        if((warmFrames++&7)==0) world.LoadAround(pawn.position,false);
                        else world.TickStreamVisualFrame(pawn.position);
                        DrawView();yield return endFrame;
                    }
                    Shot("vista-lookout-warm");
                    var warmTimes=new double[300];
                    vistaPages=vistaTrees=vistaFar=vistaResident=vistaRoutes=0;vistaRange=0;maxStream=0;
                    timer.Restart();prev=0;
                    for(int i=0;i<warmTimes.Length;i++)
                    {
                        if((i&7)==0)world.LoadAround(pawn.position,false);
                        else world.TickStreamVisualFrame(pawn.position);
                        DrawView();yield return endFrame;
                        double now=timer.Elapsed.TotalMilliseconds;
                        warmTimes[i]=now-prev;prev=now;
                        SampleVista();maxStream=Math.Max(maxStream,world.StreamWorkMs);
                    }
                    Array.Sort(warmTimes);
                    Debug.Log($"VISTA_BENCH route=warm-stationary stage=lookout n={warmTimes.Length} warmFrames={warmFrames} medianMs={warmTimes[150]:F2} p95Ms={warmTimes[285]:F2} maxFrameMs={warmTimes[299]:F2} streamMaxMs={maxStream:F2} pagesPeak={vistaPages} treesPeak={vistaTrees} farTrees800Peak={vistaFar} residentPeak={vistaResident} rangeM={vistaRange:F0} roadMaskFrames={vistaRoutes}");
                }
            }
            eye.targetTexture=null;
            RenderTexture.ReleaseTemporary(target);
            Destroy(image);
            Application.Quit(0);
        }
    }
}
