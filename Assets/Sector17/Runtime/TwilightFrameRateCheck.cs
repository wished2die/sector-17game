using System;
using System.Collections;
using System.IO;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using Debug=UnityEngine.Debug;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string TwilightPerfTag="TWILIGHT_PERF";
        IEnumerator VerifyTwilightFrameRate()
        {
            if(!SaveDisk.TestMode||started||LegacyDayCycle||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){
                Check(false,TwilightPerfTag+" requires a real standalone GPU in a disposable session");yield break;
            }
            string before=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","TwilightPerf-"+Guid.NewGuid().ToString("N"));
            string folder=Environment.GetEnvironmentVariable("SECTOR17_TWILIGHT_SHADOW_QA_OUTPUT")??Path.Combine(Application.temporaryCachePath,"PlayerCheck","TwilightPerf");
            Directory.CreateDirectory(folder);
            bool beforeRun=landscapeRun,wasEnabled=eye.enabled;
            var oldTarget=eye.targetTexture;int oldSync=QualitySettings.vSyncCount,oldFps=Application.targetFrameRate;
            Creature actor=null;RenderTexture target=null;
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                if(!OpenWildFixture(1,781433)){Check(false,TwilightPerfTag+" world startup");yield break;}
                landscapeRun=true;weatherOverride=1;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
                int width=1280,height=720;
                target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.Default);eye.enabled=false;eye.targetTexture=target;
                var playerStart=PlayerPosition;
                Vector3 forest=world.Base+new Vector3(110f,0f,20f);
                float best=float.NegativeInfinity;
                var seedPoint=SketchRegion.FromPixel(630,481);
                for(int j=-8;j<=8;j++)for(int i=-8;i<=8;i++){
                    var p=seedPoint+new Vector2(i*47,j*47);var s=world.Sketch;
                    if(s.Water(p)>-22||s.Road(p)>-13||s.Rail(p)>-20||world.SketchOccupied(p)||s.Mountain(p)>.3f)continue;
                    float score=s.BiomeWeights(p)[0]-(i*i+j*j)*.0004f;
                    if(score>best){best=score;forest=new Vector3(p.x,world.Height(p.x,p.y)+.22f,p.y);}
                }
                var route=new[]{forest,playerStart};string[] stages={"forest","post-briar"};
                Debug.Log(TwilightPerfTag+" configuration api="+SystemInfo.graphicsDeviceType+" quality="+QualitySettings.GetQualityLevel()+" nativeRay="+monitor.UseRays+" pixels="+monitor.Pixels+" resolution="+width+"x"+height+" timing="+FrameTimingManager.IsFeatureEnabled());
                const int frames=160,warm=48;
                var timings=new FrameTiming[1];
                var stopwatch=new Stopwatch();
                var end=new WaitForEndOfFrame();
                for(int stage=0;stage<route.Length;stage++){
                    var pos=route[stage];if(stage==0)pos.y=world.Height(pos.x,pos.z)+.22f;
                    world.LoadAround(pos,true);for(int i=0;i<16;i++)world.LoadAround(pos,false);Physics.SyncTransforms();
                    Teleport(pos,0f);controller.enabled=false;pitch=-2f;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                    if(stage==1){
                        Vector3 targetPos=pos+Vector3.forward*3.8f;targetPos.y=world.Height(targetPos.x,targetPos.z)+.03f;
                        actor=Encounter.SpawnAt(targetPos,"096",Array.Find(Profiles,p=>p.code=="096"));
                        actor.transform.rotation=Quaternion.Euler(0,180,0);
                        actor.TestSpawn=true;
                    }
                    var rig=actor?actor.GetComponentInChildren<Shy096Rig>():null;
                    for(int pass=0;pass<2;pass++){
                        bool reverse=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-fps-reverse")>=0;
                        int mode=reverse?1-pass:pass;

                        s17Lighting.OriginalTwilightFillForCheck=mode==0;
                        double[] elapsed=new double[frames];double gpuSum=0,cpuSum=0;int gpuCount=0,cpuCount=0;
                        for(int f=-warm;f<frames;f++){
                            stopwatch.Restart();
                            float phase=f<0?0f:f/(float)frames;
                            // Fixed angular trace with the same geometry, camera and source
                            // animation in each A/B. It is not a recorded hardware claim.
                            float yaw=stage==0?Mathf.Lerp(-35f,35f,phase):Mathf.Sin(phase*Mathf.PI*2)*9f;
                            pawn.rotation=Quaternion.Euler(0,yaw,0);
                            if(rig)rig.Pose(Shy096Rig.Motion.Idle,2.1f*phase);
                            UpdateAmbience();world.TickStreamVisualFrame(pawn.position);
                            world.SubmitUnderstoryForCapture(eye);world.SubmitFocusForManualCamera();SectorCapture.Render(eye,target);
                            FrameTimingManager.CaptureFrameTimings();yield return end;
                            if(f>=0){
                                elapsed[f]=stopwatch.Elapsed.TotalMilliseconds;
                                if(FrameTimingManager.GetLatestTimings(1,timings)>0){
                                    var q=timings[0];if(q.gpuFrameTime>0){gpuSum+=q.gpuFrameTime;gpuCount++;}
                                    if(q.cpuMainThreadFrameTime>0){cpuSum+=Math.Max(0,q.cpuMainThreadFrameTime-q.cpuMainThreadPresentWaitTime);cpuCount++;}
                                }
                            }
                        }
                        double sum=0;foreach(var n in elapsed)sum+=n;Array.Sort(elapsed);double mean=sum/frames;
                        string name=mode==0?"legacy":"fixed";
                        string line=FormattableString.Invariant($"{TwilightPerfTag} stage={stages[stage]} mode={name} frames={frames} meanMs={mean:F3} fps={1000/mean:F2} p95Ms={elapsed[(int)(frames*.95)-1]:F3} p99Ms={elapsed[(int)(frames*.99)-1]:F3} gpuMs={(gpuCount>0?gpuSum/gpuCount:-1):F3} gpuN={gpuCount} cpuActiveMs={(cpuCount>0?cpuSum/cpuCount:-1):F3} cpuN={cpuCount}");
                        Debug.Log(line);
                        File.AppendAllText(Path.Combine(folder,"frame-times.txt"),line+Environment.NewLine);
                        // Native actual render path (not editor, and not an art preview).
                        var prior=RenderTexture.active;var snap=new Texture2D(width,height,TextureFormat.RGB24,false);
                        try{RenderTexture.active=target;snap.ReadPixels(new Rect(0,0,width,height),0,0,false);snap.Apply(false);File.WriteAllBytes(Path.Combine(folder,stages[stage]+"-"+name+".png"),snap.EncodeToPNG());}
                        finally{RenderTexture.active=prior;Destroy(snap);}
                        Check(mean>0&&mean<1000&&elapsed[frames-1]<5000,TwilightPerfTag+" finite frame timings for "+stages[stage]+" "+name);
                    }
                }
            }finally{
                if(actor){actor.gameObject.SetActive(false);Destroy(actor.gameObject);}
                s17Lighting.OriginalTwilightFillForCheck=false;eye.targetTexture=oldTarget;eye.enabled=wasEnabled;
                if(target)RenderTexture.ReleaseTemporary(target);QualitySettings.vSyncCount=oldSync;Application.targetFrameRate=oldFps;
                landscapeRun=beforeRun;if(started)BackToTitle();SaveDisk.SlotTestDirectory=before;
            }
        }
    }
}
