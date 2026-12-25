using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string NightProof = "Night lighting: ";
        const int NightWidth=960,NightHeight=540;
        struct NightPixelStats
        {
            public float mean,median,p90,redMinusBlue,clipped;
            public int n;
            public override string ToString()=>$"n={n} mean={mean:F1} median={median:F1} p90={p90:F1} R-B={redMinusBlue:F1} clipped={clipped:P1}";
        }

        static NightPixelStats NightStats(Color32[] px,int[] mask)
        {
            int[] lumas=new int[256];long sum=0,cool=0;int clipped=0;
            foreach(int i in mask)
            {
                var c=px[i];int l=(54*c.r+183*c.g+19*c.b)>>8;
                sum+=l;cool+=c.r-c.b;lumas[l]++;if(c.r>=250||c.g>=250||c.b>=250)clipped++;
            }
            int n=mask.Length;
            if(n==0)return default;
            int Q(float fraction){int seen=0;for(int i=0;i<256;i++){seen+=lumas[i];if(seen>=n*fraction)return i;}return 255;}
            return new NightPixelStats{n=n,mean=(float)sum/n,median=Q(.5f),p90=Q(.9f),redMinusBlue=(float)cool/n,clipped=(float)clipped/n};
        }

        // Real isolated game/terrain and default HDRP pipeline, with a fixed exposure warm-up
        // sequence to detect retained sunlight as well as a cold nighttime startup.
        IEnumerator VerifyNightLighting()
        {
            if(!SaveDisk.TestMode||started||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {Check(false,NightProof+"requires disposable world and hardware rendering");yield break;}
            string oldSlot=SaveDisk.SlotTestDirectory;
            bool oldRun=landscapeRun;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Moon-"+Guid.NewGuid().ToString("N"));
            RenderTexture target=null,oldTarget=null;
            Texture2D image=null;
            bool oldEnabled=true;
            float oldVhs=0;
            int oldPixels=0;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;
                if(!OpenWildFixture(1,781433)){Check(false,NightProof+"failed to open seeded V5 expedition");yield break;}
                landscapeRun=true;nightVision=0;flashOn=false;weatherOverride=1;Open(null);
                oldVhs=monitor.Vhs;oldPixels=monitor.Pixels;monitor.Vhs=0;monitor.Pixels=0;
                // Find nearby real meadow with an unobstructed view: no pad or synthetic objects.
                Vector2 home=FlatPoint(world.Base),site=home;
                float high=float.NegativeInfinity;
                var sketch=world.Sketch;
                for(int i=0;i<500;i++)
                {
                    float a=2.39996323f*i,r=90+8*Mathf.Sqrt(i);
                    var p=home+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r;
                    if(!WorldBounds.Contains(p,50)||sketch.Water(p)>-22||sketch.Road(p)>-15||
                       sketch.Rail(p)>-20||world.SketchUrbanObstacle(p,12)||world.SketchOccupied(p))continue;
                    float h=world.Height(p.x,p.y);
                    if(sketch.Mountain(p)>.36f)continue;
                    float score=2*sketch.BiomeWeights(p)[3]-.025f*Mathf.Abs(world.Height(p.x+12,p.y)-h);
                    if(score>high){high=score;site=p;}
                }
                Check(!float.IsNegativeInfinity(high),NightProof+"found actual dry open meadow on V5");
                if(float.IsNegativeInfinity(high))yield break;
                var feet=new Vector3(site.x,world.Height(site.x,site.y)+.22f,site.y);
                // Face the predicted moon direction at 19:55 for every capture; the camera stays fixed.
                var nightSun=-(RustMorningLight.MoonRotation((19*60+55)/1440f)*Vector3.forward);
                float moonYaw=Mathf.Atan2(nightSun.x,nightSun.z)*Mathf.Rad2Deg;
                world.LoadAround(feet,true);Physics.SyncTransforms();Teleport(feet,moonYaw);
                pitch=10;eye.transform.localRotation=Quaternion.Euler(10,0,0);
                eye.transform.localPosition=Vector3.up*1.63f;
                state.packBelt[state.activeBeltSlot]=0;ResetStrike();RefreshHeldItem();PoseHeldHand(0);
                noticeUntil=0;armSpace.gameObject.SetActive(false);
                oldEnabled=eye.enabled;oldTarget=eye.targetTexture;
                target=RenderTexture.GetTemporary(NightWidth,NightHeight,24,RenderTextureFormat.ARGB32);
                image=new Texture2D(NightWidth,NightHeight,TextureFormat.RGB24,false);
                eye.enabled=false;eye.targetTexture=target;
                string folder=Path.Combine(Application.temporaryCachePath,"PlayerCheck");
                Directory.CreateDirectory(folder);
                var terrainMask=new List<int>();var skyMask=new List<int>();
                for(int y=NightHeight*12/100;y<NightHeight*42/100;y+=2)for(int x=NightWidth*16/100;x<NightWidth*84/100;x+=2)terrainMask.Add(y*NightWidth+x);
                for(int y=NightHeight*80/100;y<NightHeight*88/100;y+=2)for(int x=NightWidth*18/100;x<NightWidth*82/100;x+=2)skyMask.Add(y*NightWidth+x);
                var ground=terrainMask.ToArray();var skyPixels=skyMask.ToArray();
                var hd=eye.GetComponent<HDAdditionalCameraData>();
                void SetClock(float t){clock=t*ShiftLength;UpdateAmbience();}
                IEnumerator Draw(int frames,bool hands=false)
                {
                    armSpace.gameObject.SetActive(hands);
                    if(hands)PoseHeldHand(0);
                    // Explicit SRP requests advance across distinct game frames, including a
                    // one-frame dusk jump to catch overexposure before lighting history settles.
                    for(int i=0;i<frames;i++)
                    {
                        if((i&7)==0)world.LoadAround(PlayerPosition,false);else world.TickStreamVisualFrame(PlayerPosition);
                        // landscapeRun pauses normal Update(); advance the real lighting
                        // evaluation at this same fixed clock while an optical seek settles.
                        // No scene state or pixel values are substituted.
                        if(s17Lighting.DarkNightFallbackActive){UpdateAmbience();armSpace.gameObject.SetActive(hands);}
                        world.SubmitFocusForManualCamera();SectorCapture.Render(eye,target);
                        yield return null;
                    }
                }
                IEnumerator RestoreClearPhysicalSky()
                {
                    float deadline=Time.unscaledTime+4f;
                    while(s17Lighting.DarkNightFallbackActive&&Time.unscaledTime<deadline)yield return Draw(1);
                }
                Color32[] ReadFrame(string file)
                {
                    var previousActive=RenderTexture.active;
                    try{
                        RenderTexture.active=target;image.ReadPixels(new Rect(0,0,NightWidth,NightHeight),0,0,false);image.Apply(false);
                        if(file!=null)File.WriteAllBytes(Path.Combine(folder,file+".png"),image.EncodeToPNG());
                        return image.GetPixels32();
                    }finally{RenderTexture.active=previousActive;}
                }

                SetClock(.5f);yield return Draw(36);
                var noon=ReadFrame("night-qa-noon");var dayGround=NightStats(noon,ground);
                yield return Draw(6,true);var noonHands=ReadFrame(null);
                var noonLux=sun.intensity;
                Check(noonLux>10000&&dayGround.median>35&&dayGround.clipped<.1f,NightProof+"daytime sun is vibrant, not dimmed: lux="+noonLux.ToString("F0")+", "+dayGround);
                SetClock(17f/24f);yield return Draw(24);var dusk=ReadFrame("night-qa-1700");
                Debug.Log(NightProof+"17:00 warm daylight "+NightStats(dusk,ground));
                SetClock((19*60+55)/1440f);yield return Draw(1);
                var firstNight=NightStats(ReadFrame("night-qa-1955-first"),ground);
                yield return Draw(48);yield return RestoreClearPhysicalSky();
                Check(s17Lighting.PhysicalNightSkyActive&&!s17Lighting.DarkNightFallbackActive,
                    NightProof+"clear physical sky returns after the bounded daylight-seek transition");
                var night=ReadFrame("night-qa-1955");
                var nightGround=NightStats(night,ground);var nightSky=NightStats(night,skyPixels);
                Debug.Log(NightProof+"19:55 first="+firstNight+" settled="+nightGround+" sky="+nightSky);
                bool sunGone=sun.intensity<.01f&&sun.transform.forward.y>0;
                var directional=s17Lighting.GetComponentsInChildren<Light>(true).Where(l=>l.type==LightType.Directional && l!=sun).ToArray();
                var moon=Array.Find(directional,l=>l.isActiveAndEnabled&&l.intensity>0&&l.name.IndexOf("moon",StringComparison.OrdinalIgnoreCase)>=0);
                Check(sunGone&&moon&&moon.lightUnit==LightUnit.Lux&&moon.intensity<2f&&moon.intensity>.001f&&Vector3.Dot(moon.transform.forward,RustMorningLight.MoonRotation((19*60+55)/1440f)*Vector3.forward)>.999f && moon.transform.forward.y<0,
                    NightProof+"physical sun is below horizon; real subdued directional moon lux="+(moon?moon.intensity.ToString("F3"):"missing"));
                Check(flash==null||!flash.enabled,NightProof+"flashlight remains off in all nighttime scenes");
                Check(firstNight.median<dayGround.median*.7f&&firstNight.clipped<.04f,
                    NightProof+"first HDRP frame after sunset does not retain glaring bright daylight: "+firstNight);
                Check(nightGround.median>=5&&nightGround.median<dayGround.median*.62f&&nightGround.clipped<.02f&&nightGround.redMinusBlue<22f,
                    NightProof+"settled terrain is legible, cool and subdued rather than glowing orange: "+nightGround);
                Check(nightSky.p90>=4&&nightSky.p90<100,NightProof+"visible night sky without daylight exposure: "+nightSky);
                yield return Draw(10,true);
                var nightHands=ReadFrame("night-qa-1955-hands");
                var hands=new List<int>();
                for(int y=NightHeight*9/100;y<NightHeight*78/100;y+=2)for(int x=NightWidth*4/100;x<NightWidth*96/100;x+=2)
                {
                    int i=y*NightWidth+x;var a=noon[i];var b=noonHands[i];
                    // Identify real viewmodel coverage on the stable same terrain under daytime.
                    if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>85)hands.Add(i);
                }
                var handMask=hands.ToArray();var dayHand=NightStats(noonHands,handMask);var nightHand=NightStats(nightHands,handMask);
                Check(handMask.Length>=40&&nightHand.mean>=3f&&nightHand.mean<dayHand.mean*.72f&&nightHand.redMinusBlue<35f&&nightHand.clipped<.025f,
                    NightProof+"actual hand coverage is shaded at night, day="+dayHand+" night="+nightHand);
                int sleeveOrange=0,sleeveSamples=0;
                for(int y=NightHeight*4/100;y<NightHeight*35/100;y+=2)for(int x=NightWidth*7/100;x<NightWidth*93/100;x+=2)
                {
                    var c=nightHands[y*NightWidth+x];sleeveSamples++;
                    if(c.r>=120&&c.r-c.g>35&&c.g-c.b>12)sleeveOrange++;
                }
                Check(sleeveOrange<sleeveSamples*.02f,NightProof+"no brightly self-luminous orange sleeve patches: "+sleeveOrange+"/"+sleeveSamples);
                // The exact wrap must preserve exposure, light direction and the first rendered
                // frame as well as the settled nighttime result. Never look only at midnight.
                SetClock(1439f/1440f);yield return Draw(16);
                var beforeMidnight=NightStats(ReadFrame("night-qa-2359"),ground);
                var beforeDir=moon.transform.forward;
                // The manually rendered camera does not own the active HDCamera stack
                // between renders. Inspect the controller's actual assigned runtime profile.
                var weatherVolume=s17Lighting.GetComponent<Volume>();
                if(!weatherVolume || weatherVolume.sharedProfile==null ||
                   !weatherVolume.sharedProfile.TryGet<Exposure>(out var appliedExposure))
                {Check(false,NightProof+"missing actual weather exposure profile");yield break;}
                float beforeEV=appliedExposure.fixedExposure.value;
                SetClock(0);yield return Draw(1);
                var midnightDir=moon.transform.forward;
                var firstMidnight=NightStats(ReadFrame("night-qa-0000-first"),ground);
                float midEV=appliedExposure.fixedExposure.value;
                yield return Draw(24);var midnightGround=NightStats(ReadFrame("night-qa-midnight"),ground);
                SetClock(1f/1440f);yield return Draw(1);
                var afterDir=moon.transform.forward;var afterMidnight=NightStats(ReadFrame("night-qa-0001-first"),ground);
                float afterEV=appliedExposure.fixedExposure.value;
                Check(Vector3.Dot(midnightDir,Vector3.down)>.999999f &&
                      Vector3.Angle(beforeDir,midnightDir)<1f && Vector3.Angle(midnightDir,afterDir)<1f &&
                      Vector3.Angle(beforeDir,afterDir)>.15f,
                    NightProof+"moon passes exactly through zenith, moving smoothly either side of midnight");
                Check(appliedExposure.mode.value==ExposureMode.Fixed && midEV> -3f && midEV<0f &&
                      Mathf.Abs(beforeEV-midEV)<.05f && Mathf.Abs(afterEV-midEV)<.05f &&
                      firstMidnight.clipped<.02f && afterMidnight.clipped<.02f &&
                      Mathf.Abs(firstMidnight.median-beforeMidnight.median)<12 &&
                      Mathf.Abs(afterMidnight.median-midnightGround.median)<12 &&
                      sun.intensity<.01f,
                    NightProof+"real first frames across 23:59 / 00:00 / 00:01 have no white flash. Exposure EV "+beforeEV+" / "+midEV+" / "+afterEV+
                    ", ground "+beforeMidnight+" / "+firstMidnight+" / "+afterMidnight);

                Check(sun.intensity<.01f && midnightGround.median>=4 && midnightGround.median<dayGround.median*.62f &&
                      midnightGround.redMinusBlue<22f && midnightGround.clipped<.02f,
                    NightProof+"midnight stays softly lit without orange or blown-out terrain: "+midnightGround);
                Check(moon&&moon.isActiveAndEnabled&&moon.intensity>0,NightProof+"moon persists through midnight");
                // Additional illustrative elevated lookout without a tree blocking the actual
                // moon disk. The quantitative meadow comparison above keeps its original camera.
                Teleport(feet+Vector3.up*25f,moonYaw);pitch=4f;eye.transform.localRotation=Quaternion.Euler(4f,0,0);
                SetClock((19*60+55)/1440f);yield return Draw(32);yield return RestoreClearPhysicalSky();
                Check(s17Lighting.PhysicalNightSkyActive&&!s17Lighting.DarkNightFallbackActive,
                    NightProof+"clear lunar lookout uses actual physical celestial sky after time seek");
                ReadFrame("night-qa-moon-lookout");
                // A second frame looks straight up at the zenith, proving the moon disc
                // exists directly overhead rather than merely in a rotation variable.
                SetClock(0);pitch=-90f;eye.transform.localRotation=Quaternion.Euler(-90f,0f,0);
                yield return Draw(24);yield return RestoreClearPhysicalSky();
                Check(s17Lighting.PhysicalNightSkyActive&&!s17Lighting.DarkNightFallbackActive,
                    NightProof+"clear zenith moon capture uses actual physical celestial sky after time seek");
                ReadFrame("night-qa-zenith-0000");
                Teleport(feet,moonYaw);SetClock(0);
                // Real enclosed room, not a second fake QA light setup.
                MoveTo(Location.Maze,"test/night-light");SetClock(0);
                Check(Indoor&&!FieldVisible&&!sun.enabled&&moon&&!moon.enabled,
                    NightProof+"both exterior light sources are disabled in enclosed rooms");
                Leave();SetClock(.5f);
                Check(FieldVisible&&sun.enabled&&sun.intensity>10000&&moon&&!moon.enabled,
                    NightProof+"returning to daylight restores sunlight with no ghost moon");
                Debug.Log(NightProof+"GPU="+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType+" fixture="+feet+" evidence="+folder);
            }
            finally
            {
                if(eye && target){eye.targetTexture=oldTarget;eye.enabled=oldEnabled;}
                if(target)RenderTexture.ReleaseTemporary(target);if(image)Destroy(image);
                if(started){armSpace.gameObject.SetActive(true);monitor.Vhs=oldVhs;monitor.Pixels=oldPixels;BackToTitle();}
                landscapeRun=oldRun;SaveDisk.SlotTestDirectory=oldSlot;
            }
        }
    }
}
