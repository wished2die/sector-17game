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
        IEnumerator VerifyTwilightLiveRoute()
        {
            const string tag="TWILIGHT_LIVE";
            const int seed=781433,sampled=240;
            if(!SaveDisk.TestMode||started||LegacyDayCycle||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){
                Check(false,tag+" disposable fixed-twilight world required");yield break;
            }
            string before=SaveDisk.SlotTestDirectory,folder=Environment.GetEnvironmentVariable("SECTOR17_TWILIGHT_SHADOW_QA_OUTPUT")
                ??Path.Combine(Application.temporaryCachePath,"PlayerCheck","TwilightLive");
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","TwilightLive-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            bool originalVerify=verifying,originalRun=landscapeRun;
            int oldSync=QualitySettings.vSyncCount,oldFps=Application.targetFrameRate;
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                // Use the public synthetic benchmark seed and route. Never
                // read the player's original saved world, vitals, inventory or NPCs.
                Stopwatch sw=Stopwatch.StartNew();
                if(!OpenWildFixture(1,seed)){Check(false,tag+" generated isolated seed");yield break;}
                Debug.Log(tag+" fresh world creation "+sw.Elapsed.TotalMilliseconds.ToString("F2")+" ms");
                Vector3 place=world.Base+new Vector3(110f,0f,20f);place.y=world.Height(place.x,place.z)+.18f;
                world.LoadAround(place,true);Physics.SyncTransforms();Teleport(place,0f);
                Open(null);QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
                // Unlike the isolated native-shadow / offscreen A/B surveys,
                // run the actual gameplay Update: no landscapeRun, no verifying
                // short-circuit in Tick939Habitat, no offscreen/manual camera.
                // SaveDisk.TestMode and the private disposable slot remain active.
                verifying=false;landscapeRun=false;eye.enabled=true;
                var end=new WaitForEndOfFrame();float originY=yaw;
                for(int i=0;i<60;i++)yield return end;
                double[] elapsed=new double[sampled];var timing=new FrameTiming[1];
                int nGpu=0,nCpu=0,live=0;double sumGpu=0,sumCpu=0;
                for(int i=0;i<sampled;i++){
                    sw.Restart();
                    float u=i/(float)sampled;
                    yaw=originY+Mathf.Sin(u*Mathf.PI*2)*28f;pawn.rotation=Quaternion.Euler(0,yaw,0);
                    if(started&&FieldVisible&&controller.enabled&&!Frozen){
                        controller.Move(Vector3.forward*.042f);
                        live++;
                    }
                    FrameTimingManager.CaptureFrameTimings();yield return end;
                    elapsed[i]=sw.Elapsed.TotalMilliseconds;
                    if(FrameTimingManager.GetLatestTimings(1,timing)>0){
                        var t=timing[0];if(t.gpuFrameTime>0){nGpu++;sumGpu+=t.gpuFrameTime;}
                        if(t.cpuMainThreadFrameTime>0){nCpu++;sumCpu+=Math.Max(0,t.cpuMainThreadFrameTime-t.cpuMainThreadPresentWaitTime);}
                    }
                }
                verifying=originalVerify;
                double sum=0;foreach(double dt in elapsed)sum+=dt;Array.Sort(elapsed);double mean=sum/sampled;
                string result=FormattableString.Invariant($"{tag} seed={seed} layout={verifyWorldLayoutVersion} gpu={SystemInfo.graphicsDeviceType} quality={QualitySettings.GetQualityLevel()} rt={monitor.UseRays} frames={sampled} liveFrames={live} meanMs={mean:F3} fps={1000/mean:F2} p95Ms={elapsed[(int)(sampled*.95)-1]:F3} p99Ms={elapsed[(int)(sampled*.99)-1]:F3} maxMs={elapsed[sampled-1]:F3} gpuMs={(nGpu>0?sumGpu/nGpu:-1):F3} gpuN={nGpu} cpuActiveMs={(nCpu>0?sumCpu/nCpu:-1):F3} cpuN={nCpu}");
                Debug.Log(result);File.WriteAllText(Path.Combine(folder,"live-route.txt"),result+Environment.NewLine);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"real-route.png"));yield return end;yield return end;
                Check(started&&live==sampled&&SaveDisk.TestMode&&Math.Abs(clock-ShiftLength*TwilightFraction)<.00001f&&!Night,
                    tag+" actual player Update, controller and surface threats in recreated seed, original save never opened");
                Check(mean>0&&mean<1000&&elapsed[sampled-1]<5000,tag+" finite real player timings");
            }finally{
                verifying=originalVerify;landscapeRun=originalRun;QualitySettings.vSyncCount=oldSync;Application.targetFrameRate=oldFps;
                if(started)BackToTitle();SaveDisk.SlotTestDirectory=before;
            }
        }
    }
}
