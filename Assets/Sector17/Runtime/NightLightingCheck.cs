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
            var options=Environment.GetCommandLineArgs();
            bool mountain=Array.IndexOf(options,"-sector17-mountain-lighting")>=0;
            RustCampfire testFire=null;
            int oldPixels=0;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=mountain?SketchRegion.CurrentLayout:5;
                if(!OpenWildFixture(1,781433)){Check(false,NightProof+"failed to open seeded expedition");yield break;}
                landscapeRun=true;nightVision=0;flashOn=false;weatherOverride=1;Open(null);
                oldVhs=monitor.Vhs;oldPixels=monitor.Pixels;monitor.Vhs=0;monitor.Pixels=0;
                // Find nearby real meadow with an unobstructed view: no pad or synthetic objects.
                Vector2 home=FlatPoint(world.Base),site=home;
                float high=float.NegativeInfinity;
                var sketch=world.Sketch;
                if(mountain)home=sketch.PrototypeAnchor(4);
                for(int i=0;i<(mountain?1800:500);i++)
                {
                    float a=2.39996323f*i,r=mountain?75+12*Mathf.Sqrt(i):90+8*Mathf.Sqrt(i);
                    var p=home+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r;
                    if(!WorldBounds.Contains(p,50)||sketch.Water(p)>-22||sketch.Road(p)>-15||
                       sketch.Rail(p)>-20||world.SketchUrbanObstacle(p,12)||world.SketchOccupied(p))continue;
                    float h=world.Height(p.x,p.y);
                    if(mountain){
                        float forest=Mathf.Max(sketch.Forest(p),sketch.BiomeWeights(p).x);
                        if(h<32||h>158||sketch.Mountain(p)<.18f||forest<.21f)continue;
                        float slope=Mathf.Abs(world.Height(p.x+2,p.y)-h)+Mathf.Abs(world.Height(p.x,p.y+2)-h);
                        float rank=forest+sketch.Mountain(p)-.42f*slope;
                        if(rank>high){high=rank;site=p;}
                        continue;
                    }
                    if(sketch.Mountain(p)>.36f)continue;
                    float score=2*sketch.BiomeWeights(p)[3]-.025f*Mathf.Abs(world.Height(p.x+12,p.y)-h);
                    if(score>high){high=score;site=p;}
                }
                Check(!float.IsNegativeInfinity(high),NightProof+(mountain?"found a dry mountain forest":"found actual dry open meadow on V5"));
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
                        if(mountain||s17Lighting.DarkNightFallbackActive){UpdateAmbience();armSpace.gameObject.SetActive(hands);}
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

                if(mountain){
                    string output=Path.Combine(folder,"mountain-"+SystemInfo.graphicsDeviceType+".csv");
                    File.WriteAllText(output,"frame,name,pitch,weather,ev,sunLux,moonLux,fill,ridge,sunShadow,fogProbe,bloom,fireLumens,patchMedian,patchP90,lowerMean,lowerClipped,upperMean,upperClipped\n");
                    Debug.Log(NightProof+"mountain site "+feet+" yaw="+moonYaw+" output="+output);
                    var baseRay=eye.transform.forward;
                    void Aim(float angle){
                        pitch=angle;eye.transform.localRotation=Quaternion.Euler(angle,0,0);
                    }
                    float mountainUpperClip=0f,mountainLowerClip=0f,mountainLowerMean=0f;
                    float CaptureMountain(string label,out float ev){
                        string name="mountain-"+SystemInfo.graphicsDeviceType+"-"+label;
                        var px=ReadFrame(name);
                        var resolved=RustRenderedCamera().volumeStack;
                        var exp=resolved.GetComponent<Exposure>();ev=exp.fixedExposure.value;
                        Check(exp.mode.value==ExposureMode.Fixed && Mathf.Abs(ev-s17Lighting.CurrentExposureEV)<.02f,NightProof+label+" resolved fixed exposure "+ev);
                        var screen=eye.WorldToViewportPoint(eye.transform.position+baseRay*9);
                        int cx=Mathf.RoundToInt(screen.x*NightWidth),cy=Mathf.RoundToInt(screen.y*NightHeight);
                        var patch=new List<int>();
                        for(int y=cy-16;y<=cy+16;y++)for(int x=cx-32;x<=cx+32;x++)
                            if((uint)x<NightWidth&&(uint)y<NightHeight)patch.Add(y*NightWidth+x);
                        var fixedRay=NightStats(px,patch.ToArray());
                        var lower=NightStats(px,ground);var upper=NightStats(px,skyPixels);
                        mountainUpperClip=upper.clipped;mountainLowerClip=lower.clipped;mountainLowerMean=lower.mean;
                        float lumens=testFire&&testFire.IsLit?testFire.Glow.intensity:0;
                        float bloom=resolved.GetComponent<Bloom>().intensity.value;
                        var data=new[]{pitch,weatherOverride,ev,sun.intensity,s17Lighting.CurrentLunarLux,s17Lighting.CurrentSkyFill,
                            s17Lighting.CurrentRidgeVisibility,s17Lighting.CurrentSunShadowDimmer,s17Lighting.CurrentFogAmbientProbeDimmer,
                            bloom,lumens,fixedRay.median,fixedRay.p90,lower.mean,lower.clipped,upper.mean,upper.clipped};
                        File.AppendAllText(output,Time.frameCount+","+name+","+string.Join(",",data.Select(v=>v.ToString("G7",System.Globalization.CultureInfo.InvariantCulture)))+"\n");
                        return fixedRay.n>0?fixedRay.median:float.NaN;
                    }
                    float firstClear=-1;
                    for(int cycle=0;cycle<2;cycle++){
                        foreach(int minute in new[]{720,1127,1195,0}){
                            string tag=cycle+"-"+minute;
                            Aim(10);SetClock(minute/1440f);yield return Draw(1);
                            float first=CaptureMountain(tag+"-first",out float firstEV);
                            float firstUpper=mountainUpperClip,firstLower=mountainLowerClip;
                            yield return Draw(18);yield return RestoreClearPhysicalSky();
                            float center=CaptureMountain(tag+"-level",out float reference);
                            if(minute!=720){
                                Check(firstUpper<.02f&&firstLower<.02f&&mountainUpperClip<.02f&&mountainLowerClip<.02f&&
                                    Mathf.Abs(firstEV-reference)<.02f&&Mathf.Abs(first-center)<12f,
                                    NightProof+tag+" first frame/settled upper clip="+firstUpper+" / "+mountainUpperClip+
                                    " lower clip="+firstLower+" / "+mountainLowerClip+" patch="+first+" / "+center+" EV="+firstEV+" / "+reference);
                                Check(s17Lighting.PhysicalNightSkyActive&&!s17Lighting.DarkNightFallbackActive,
                                    NightProof+tag+" settled clear physical sky restored after bounded transition");
                            }
                            if(minute==0){
                                if(cycle==0)firstClear=center;
                                else Check(Mathf.Abs(firstClear-center)<18,NightProof+"repeated midnight patch "+firstClear+" / "+center);
                            }
                            foreach(int angle in new[]{-4,24}){
                                Aim(angle);yield return Draw(8);
                                float value=CaptureMountain(tag+"-pitch"+angle,out float actual);
                                Check(Mathf.Abs(actual-reference)<.02f&&Mathf.Abs(value-center)<24,NightProof+tag+" pitch delta EV="+(actual-reference)+" patch="+(value-center));
                            }
                        }
                    }
                    Aim(10);yield return Draw(8);
                    float midnightReference=CaptureMountain("midnight-reference",out float midnightEV);
                    bool NoBroadClip()=>mountainUpperClip<.02f&&mountainLowerClip<.02f;
                    void AimYaw(float relative){yaw=moonYaw+relative;pawn.rotation=Quaternion.Euler(0,yaw,0);Aim(10);}
                    IEnumerator SweepAzimuth(string prefix){
                        Vector3 fixedEye=eye.transform.position;
                        foreach(int angle in new[]{-90,90,180}){
                            AimYaw(angle);yield return Draw(1);
                            CaptureMountain(prefix+"-yaw"+angle,out float turnedEV);
                            Check(NoBroadClip()&&Mathf.Abs(turnedEV-midnightEV)<.02f&&Vector3.Distance(fixedEye,eye.transform.position)<.01f,
                                NightProof+prefix+" azimuth first frame "+angle+" EV="+turnedEV+" upper/lower clip="+mountainUpperClip+" / "+mountainLowerClip);
                            yield return Draw(8);CaptureMountain(prefix+"-yaw"+angle+"-settled",out turnedEV);
                            Check(NoBroadClip()&&Mathf.Abs(turnedEV-midnightEV)<.02f,NightProof+prefix+" azimuth settled "+angle);
                        }
                        AimYaw(0);yield return Draw(8);
                        float restored=CaptureMountain(prefix+"-yaw-restored",out float restoredEV);
                        Check(NoBroadClip()&&Mathf.Abs(restoredEV-midnightEV)<.02f&&Mathf.Abs(restored-midnightReference)<12f&&Vector3.Distance(fixedEye,eye.transform.position)<.01f,
                            NightProof+prefix+" original azimuth restored patch="+restored+" reference="+midnightReference);
                    }
                    IEnumerator LateTorchCycle(string tag){
                        int belt=state.activeBeltSlot,old=state.packBelt[belt],count=state.pack[Supplies.Flashlight];
                        float charge=battery;bool wasOn=flashOn;
                        try{
                            state.pack[Supplies.Flashlight]=Mathf.Max(1,count);state.packBelt[belt]=Supplies.Flashlight+1;
                            battery=100;flashOn=false;ResetStrike();RefreshHeldItem();UpdateFlashlightPower();
                            yield return Draw(8);float baseline=CaptureMountain(tag+"-torch-before",out float fixedEV);
                            for(int i=0;i<4;i++){
                                flashOn=true;UpdateFlashlightPower();yield return Draw(8);
                                Check(flash&&flash.enabled,NightProof+tag+" real torch on cycle "+i);
                                flashOn=false;UpdateFlashlightPower();yield return Draw(12);
                                float restored=CaptureMountain(tag+"-torch-off-"+i,out float actualEV);
                                Check(flash&&!flash.enabled&&NoBroadClip()&&Mathf.Abs(actualEV-fixedEV)<.02f&&Mathf.Abs(restored-baseline)<5f,
                                    NightProof+tag+" torch off after long session, patch="+restored+" baseline="+baseline+" EV="+actualEV);
                            }
                        }finally{
                            flashOn=false;state.pack[Supplies.Flashlight]=count;state.packBelt[belt]=old;battery=charge;
                            ResetStrike();RefreshHeldItem();flashOn=wasOn;UpdateFlashlightPower();
                        }
                    }
                    yield return SweepAzimuth("azimuth");
                    if(Array.IndexOf(options,"-sector17-night-darkness")>=0){
                        yield return VerifyDarkNightAngles(Draw,ReadFrame,SetClock);
                        Aim(10);yield return Draw(8);
                    }
                    if(Array.IndexOf(options,"-sector17-mountain-soak")>=0){
                        float began=Time.realtimeSinceStartup;
                        for(int sample=1;sample<=10;sample++){
                            while(Time.realtimeSinceStartup<began+60f*sample)yield return Draw(12);
                            float late=CaptureMountain("soak-"+sample+"m",out float lateEV);
                            Check(NoBroadClip()&&Mathf.Abs(late-firstClear)<12f&&Mathf.Abs(lateEV-midnightEV)<.02f,
                                NightProof+"same-world soak minute="+sample+" elapsed="+(Time.realtimeSinceStartup-began)+" patch="+late+" EV="+lateEV);
                            if(sample==2||sample==6||sample==10){
                                SetClock(1439f/1440f);yield return Draw(1);
                                float beforeMid=CaptureMountain("soak-"+sample+"m-2359",out float beforeMidEV);
                                Check(NoBroadClip()&&Mathf.Abs(beforeMidEV-midnightEV)<.05f&&Mathf.Abs(beforeMid-midnightReference)<12f,
                                    NightProof+"soak midnight boundary before "+sample+"m");
                                SetClock(0);yield return Draw(1);
                                float afterMid=CaptureMountain("soak-"+sample+"m-0000",out float afterMidEV);
                                Check(NoBroadClip()&&Mathf.Abs(afterMidEV-beforeMidEV)<.05f&&Mathf.Abs(afterMid-beforeMid)<12f,
                                    NightProof+"soak midnight boundary first frame "+sample+"m");
                            }
                            if(sample==3||sample==7){
                                weatherOverride=0;SetClock(0);yield return Draw(1);
                                CaptureMountain("soak-"+sample+"m-cloudy-first",out _);
                                Check(NoBroadClip(),NightProof+"soak clear to cloudy first frame "+sample+"m");
                                float untilCloud=Time.unscaledTime+2.75f;
                                while(Time.unscaledTime<untilCloud)yield return Draw(4);
                                float cloudy=CaptureMountain("soak-"+sample+"m-cloudy-settled",out _);
                                Check(NoBroadClip()&&cloudy>=2f&&cloudy<=firstClear+2f&&mountainLowerMean>=1.5f&&s17Lighting.HasVolumetricFog&&s17Lighting.DarkNightFallbackActive,
                                    NightProof+"soak cloudy settled "+sample+"m patch="+cloudy);
                                weatherOverride=1;SetClock(0);yield return Draw(1);
                                CaptureMountain("soak-"+sample+"m-clear-first",out float clearFirstEV);
                                Check(NoBroadClip()&&Mathf.Abs(clearFirstEV-midnightEV)<.02f,NightProof+"soak cloudy to clear first frame "+sample+"m");
                                yield return Draw(18);yield return RestoreClearPhysicalSky();
                                float clearAgain=CaptureMountain("soak-"+sample+"m-clear-settled",out float clearEV);
                                Check(NoBroadClip()&&Mathf.Abs(clearEV-midnightEV)<.02f&&Mathf.Abs(clearAgain-midnightReference)<12f&&s17Lighting.PhysicalNightSkyActive,
                                    NightProof+"soak clear recovered "+sample+"m patch="+clearAgain);
                            }
                            if(sample==5||sample==10)yield return SweepAzimuth("soak-"+sample+"m");
                            if(sample==2||sample==6||sample==10)yield return LateTorchCycle("soak-"+sample+"m");
                        }
                        Check(Time.realtimeSinceStartup-began>=600f,NightProof+"completed ten real minutes, same loaded world");
                    }
                    weatherOverride=0;SetClock(0);yield return Draw(18);
                    // Hold full overcast beyond the bounded seek window; measure the settled weather, not a transition.
                    float cloudHold=Time.unscaledTime+2.75f;
                    while(Time.unscaledTime<cloudHold)yield return Draw(4);
                    float overcast=CaptureMountain("overcast",out _);
                    Check(s17Lighting.HasVolumetricFog&&s17Lighting.DarkNightFallbackActive&&overcast>=2f&&overcast<=firstClear+2f&&mountainLowerMean>=1.5f&&mountainUpperClip<.02f&&mountainLowerClip<.02f,
                        NightProof+"overcast midnight ground legible and subdued: patch="+overcast+" clear="+firstClear+" mean="+mountainLowerMean+
                        " upper/lower clip="+mountainUpperClip+" / "+mountainLowerClip);
                    weatherOverride=1;SetClock(0);yield return Draw(18);yield return RestoreClearPhysicalSky();
                    var spot=feet+Vector3.ProjectOnPlane(baseRay,Vector3.up).normalized*2.7f;
                    spot.y=world.Height(spot.x,spot.z);
                    testFire=RustCampfire.Spawn(null,true);
                    Check(testFire!=null,NightProof+"authored fire fixture");
                    if(testFire){
                        testFire.transform.position=spot;
                        Aim(22);yield return Draw(8);CaptureMountain("unlit",out float unlitEV);
                        testFire.SetLit(true);yield return Draw(42);
                        CaptureMountain("lit",out float litEV);
                        Check(Mathf.Abs(litEV-unlitEV)<.02f,NightProof+"fire exposure delta "+(litEV-unlitEV));
                        eye.transform.position=feet+Vector3.up*.39f;Aim(-5);
                        yield return Draw(12);CaptureMountain("through-flames",out _);
                    }
                    if(Array.IndexOf(options,"-sector17-mountain-worldkit")>=0){
                        if(testFire){testFire.SetLit(false);Destroy(testFire.gameObject);}
                        SetClock(.5f);eye.transform.localPosition=Vector3.up*1.63f;
                        Check(sketch.RuralLinkCount>0,NightProof+"V12 secondary connections "+sketch.RuralLinkCount);
                        foreach(var piece in new[]{FieldKit.Piece.Mouth,FieldKit.Piece.Station,FieldKit.Piece.Workshop,FieldKit.Piece.Tower}){
                            bool found=world.FindFieldProof(piece,out var at,out int turns,out int sections);
                            Check(found,NightProof+"survey "+piece+" "+at);
                            if(!found)continue;
                            int fieldExtent=sections>0?21:15,railConflicts=0;
                            for(int z=-fieldExtent;z<=fieldExtent;z+=3)for(int x=-fieldExtent;x<=fieldExtent;x+=3)
                                if(world.RailRoadsideReserved(new Vector2(at.x+x,at.z+z),4))railConflicts++;
                            Check(railConflicts==0,NightProof+"field plot respects roadside railway reservation "+piece+"; routes="+world.RoadsideRailPaths.Count+", conflicts="+railConflicts);
                            float heading=90f*turns;
                            var facing=Quaternion.Euler(0,heading,0);
                            var viewAt=at-facing*Vector3.forward*(sections>0?sections*2.5f+3.5f:10);
                            world.LoadAround(at,true);Physics.SyncTransforms();
                            viewAt.y=world.Height(viewAt.x,viewAt.z)+.18f;
                            Teleport(viewAt,heading);Aim(sections>0?3:-8);
                            yield return Draw(14);
                            CaptureMountain("worldkit-"+piece,out _);
                            Check(world.HasFieldProofCrate(at),NightProof+"persistent supply crate "+piece);
                            if(sections==0)continue;
                            int blocked=0,unsupported=0;
                            for(float z=-sections*2.46f+.2f;z<sections*2.46f;z+=.25f){
                                var floor=at+facing*new Vector3(-.12f,0,z);
                                if(!Physics.Raycast(floor+Vector3.up*.5f,Vector3.down,out var hit,.7f,1<<8,QueryTriggerInteraction.Ignore)||
                                    !(hit.collider is MeshCollider)||Mathf.Abs(hit.point.y-floor.y-.12f)>.1f)unsupported++;
                                if(Physics.CheckCapsule(floor+Vector3.up*.52f,floor+Vector3.up*1.68f,.32f,~0,QueryTriggerInteraction.Ignore))blocked++;
                            }
                            Check(unsupported==0&&blocked==0,NightProof+"passage samples unsupported="+unsupported+" blocked="+blocked);
                        }
                    }
                    yield break;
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
                var moon=Array.Find(directional,l=>l.isActiveAndEnabled&&l.name.IndexOf("moon",StringComparison.OrdinalIgnoreCase)>=0);
                Check(sunGone&&SkyOnlyMoon(moon)&&Vector3.Dot(moon.transform.forward,RustMorningLight.MoonRotation((19*60+55)/1440f)*Vector3.forward)>.999f && moon.transform.forward.y<0,
                    NightProof+"physical sun is below horizon; moon is a zero-light celestial disc");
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
                Check(SkyOnlyMoon(moon),NightProof+"zero-light moon disc persists through midnight");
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
                var zenith=ReadFrame("night-qa-zenith-0000");
                var diskUv=eye.WorldToViewportPoint(eye.transform.position-moon.transform.forward*100f);
                int mx=Mathf.RoundToInt(diskUv.x*NightWidth),my=Mathf.RoundToInt(diskUv.y*NightHeight);
                bool centred=diskUv.z>0&&mx>=24&&mx<NightWidth-24&&my>=24&&my<NightHeight-24;
                Check(centred,NightProof+"projected moon disc is in the zenith frame");
                if(centred){
                    var disk=new List<int>();var ring=new List<int>();
                    for(int yy=-16;yy<=16;yy++)for(int xx=-16;xx<=16;xx++){
                        int rr=xx*xx+yy*yy,at=(my+yy)*NightWidth+mx+xx;
                        if(rr<=4)disk.Add(at);else if(rr>=100&&rr<=256)ring.Add(at);
                    }
                    var discStats=NightStats(zenith,disk.ToArray());var ringStats=NightStats(zenith,ring.ToArray());
                    Check(discStats.p90>=ringStats.median+12,NightProof+"actual rendered moon disc above adjacent sky "+discStats+" vs "+ringStats);
                }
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
                if(testFire)Destroy(testFire.gameObject);
                if(eye && target){eye.targetTexture=oldTarget;eye.enabled=oldEnabled;}
                if(target)RenderTexture.ReleaseTemporary(target);if(image)Destroy(image);
                if(started){armSpace.gameObject.SetActive(true);monitor.Vhs=oldVhs;monitor.Pixels=oldPixels;BackToTitle();}
                landscapeRun=oldRun;SaveDisk.SlotTestDirectory=oldSlot;
            }
        }

        // The visible lunar disc is not a light source, regardless of render path.
        static bool SkyOnlyMoon(Light moon)
        {
            if(!moon||!moon.isActiveAndEnabled||moon.intensity!=0f||moon.shadows!=LightShadows.None)return false;
            var data=moon.GetComponent<HDAdditionalLightData>();
            return data&&data.interactsWithSky&&!data.affectDiffuse&&!data.affectSpecular&&
                data.lightDimmer==0f&&data.volumetricDimmer==0f&&
                data.celestialBodyShadingSource==HDAdditionalLightData.CelestialBodyShadingSource.Manual;
        }

        static int DarkQaLuma(Color32 c)=>(54*c.r+183*c.g+19*c.b)>>8;
        static int DarkQaRgbDiff(Color32 a,Color32 b)=>Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);

        // A fixed 3x3 neighbourhood around each reprojected WORLD point, not the same
        // arbitrary screen rectangle after moving the camera. This tests surfaces that
        // remain visible, even as the moon changes screen position.
        bool DarkQaPatch(Color32[] pixels,Vector3 point,out float value)
        {
            value=0f;var pos=eye.WorldToViewportPoint(point);
            if(pos.z<=0||pos.x<.025f||pos.x>.975f||pos.y<.025f||pos.y>.975f)return false;
            int x=Mathf.RoundToInt(pos.x*(NightWidth-1)),y=Mathf.RoundToInt(pos.y*(NightHeight-1));
            for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                value+=DarkQaLuma(pixels[(y+dy)*NightWidth+x+dx]);
            value/=9f;return true;
        }

        // Additional targeted proof on the real mountain path; existing tests remain
        // responsible for sunset/transition/RT/local fire/indoor/daylight regressions.
        IEnumerator VerifyDarkNightAngles(Func<int,bool,IEnumerator> draw,Func<string,Color32[]> read,Action<float> setClock)
        {
            int slot=state.activeBeltSlot,oldBelt=state.packBelt[slot],oldCount=state.pack[Supplies.Flashlight];
            int oldWeather=weatherOverride;
            float oldBattery=battery,oldClock=clock/ShiftLength,oldYaw=yaw,oldPitch=pitch;
            bool oldFlash=flashOn;
            Renderer[] shell=null;bool[] previousForce=null;
            void Aim(float heading,float tilt){
                yaw=heading;pawn.rotation=Quaternion.Euler(0,yaw,0);
                pitch=tilt;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            }
            float Delta(NightPixelStats a,NightPixelStats b)=>Mathf.Abs(a.mean-b.mean);
            try{
                const float nightTime=21f/24f,levelPitch=14f;
                Vector3 toMoon=-(RustMorningLight.MoonRotation(nightTime)*Vector3.forward);
                float heading=Mathf.Atan2(toMoon.x,toMoon.z)*Mathf.Rad2Deg;
                Vector3 fixedEye=eye.transform.position;
                state.pack[Supplies.Flashlight]=Mathf.Max(1,oldCount);
                state.packBelt[slot]=Supplies.Flashlight+1;
                battery=100;flashOn=false;ResetStrike();RefreshHeldItem();Aim(heading,levelPitch);
                Check(HeldSupply==Supplies.Flashlight&&heldObjects[Supplies.Flashlight],
                    NightProof+"actual working flashlight selected for angle regression");
                if(!heldObjects[Supplies.Flashlight])yield break;
                shell=heldObjects[Supplies.Flashlight].GetComponentsInChildren<Renderer>(true);
                previousForce=new bool[shell.Length];
                bool shellNotEmissive=shell.Length>0;
                for(int i=0;i<shell.Length;i++){
                    previousForce[i]=shell[i].forceRenderingOff;
                    foreach(var material in shell[i].sharedMaterials){
                        if(!material)continue;
                        if(material.HasProperty("_Glow")&&material.GetFloat("_Glow")>.00001f)shellNotEmissive=false;
                        if(material.HasProperty("_EmissiveColor")&&material.GetColor("_EmissiveColor").maxColorComponent>.00001f)shellNotEmissive=false;
                    }
                }
                Check(shellNotEmissive,NightProof+"actual flashlight housing and attached renderers have no unconditional emission");

                // Measure the exact camera-space coverage of the hand and flashlight;
                // do not infer darkness from arbitrary black pixels around the model.
                weatherOverride=1;setClock(.5f);yield return draw(36,true);
                var dayAll=read("dark-qa-day-hold");
                for(int i=0;i<shell.Length;i++)shell[i].forceRenderingOff=true;
                yield return draw(8,true);var dayArmsOnly=read(null);
                for(int i=0;i<shell.Length;i++)shell[i].forceRenderingOff=previousForce[i];
                yield return draw(8,false);var dayWorld=read(null);
                var armsMask=new List<int>();var lampMask=new List<int>();
                // Erode mask by one pixel to avoid mixed surface/background samples.
                for(int yy=NightHeight/12;yy<NightHeight*4/5;yy+=2)for(int xx=NightWidth/24;xx<NightWidth*23/24;xx+=2){
                    int j=yy*NightWidth+xx;
                    bool item=true,hand=true;
                    for(int d=-1;d<=1;d++)for(int e=-1;e<=1;e++){
                        int at=j+d*NightWidth+e;
                        int propDiff=DarkQaRgbDiff(dayAll[at],dayArmsOnly[at]);
                        item&=propDiff>50;
                        hand&=propDiff<24&&DarkQaRgbDiff(dayArmsOnly[at],dayWorld[at])>60;
                    }
                    if(item)lampMask.Add(j);else if(hand)armsMask.Add(j);
                }
                Check(armsMask.Count>=40&&lampMask.Count>=40,
                    NightProof+"isolated actual day pixels: hand/sleeve="+armsMask.Count+" housing="+lampMask.Count);
                if(armsMask.Count<40||lampMask.Count<40)yield break;
                int[] handIds=armsMask.ToArray(),lampIds=lampMask.ToArray();
                var dayHand=NightStats(dayAll,handIds);var dayLamp=NightStats(dayAll,lampIds);

                setClock(nightTime);yield return draw(32,false);
                float deadline=Time.unscaledTime+4f;
                while(s17Lighting.DarkNightFallbackActive&&Time.unscaledTime<deadline)yield return draw(1,false);
                var moon=Array.Find(s17Lighting.GetComponentsInChildren<Light>(true),
                    l=>l.name.IndexOf("moonlight",StringComparison.OrdinalIgnoreCase)>=0);
                Check(SkyOnlyMoon(moon)&&sun.intensity<.001f,NightProof+"no direct moon/solar terrain light at 21:00");
                var cameraFill=eye.transform.Find("Отблеск визора");
                Check(cameraFill&&cameraFill.GetComponent<Light>()&&!cameraFill.GetComponent<Light>().enabled,
                    NightProof+"camera-local hand fill off at full outdoor darkness");
                var resolved=RustRenderedCamera().volumeStack.GetComponent<Exposure>();
                float ev=resolved.fixedExposure.value;
                Check(resolved.mode.value==ExposureMode.Fixed,NightProof+"actual rendered exposure is fixed");

                // Find nearby real, stationary collidable terrain/rock/wood samples in
                // the shared visual corridor. Keep the point in world coordinates.
                var points=new List<Vector3>();
                for(float v=.27f;v<=.54f;v+=.045f)for(float u=.34f;u<=.66f;u+=.045f){
                    Ray ray=eye.ViewportPointToRay(new Vector3(u,v,0f));
                    if(Physics.Raycast(ray,out var hit,60f,~((1<<11)|(1<<26)),QueryTriggerInteraction.Ignore)&&
                        hit.distance>=2.2f)points.Add(hit.point);
                }
                Check(points.Count>=12,NightProof+"fixed real surface anchors="+points.Count);
                if(points.Count<12)yield break;
                var worldFrame=read("dark-qa-world-baseline");
                var reference=new float[points.Count];
                for(int i=0;i<points.Count;i++)if(!DarkQaPatch(worldFrame,points[i],out reference[i]))reference[i]=float.NaN;
                yield return draw(12,true);
                var offFrame=read("dark-qa-off-moon-facing");
                var baselineHand=NightStats(offFrame,handIds);var baselineLamp=NightStats(offFrame,lampIds);
                Check(baselineHand.mean<dayHand.mean*.30f&&baselineHand.mean<30f&&
                    baselineLamp.mean<dayLamp.mean*.30f&&baselineLamp.mean<30f,
                    NightProof+"dark entire hand and off housing: hand "+baselineHand+" lamp "+baselineLamp);
                bool CompareWorld(Color32[] frame,string label){
                    var deltas=new List<float>();
                    for(int i=0;i<points.Count;i++)if(!float.IsNaN(reference[i])&&DarkQaPatch(frame,points[i],out float actual))
                        deltas.Add(Mathf.Abs(actual-reference[i]));
                    deltas.Sort();
                    float p90=deltas.Count>0?deltas[Mathf.Min(deltas.Count-1,Mathf.CeilToInt(.9f*deltas.Count)-1)]:255f;
                    float mean=deltas.Count>0?deltas.Average():255f;
                    bool ok=deltas.Count>=8&&mean<=5f&&p90<=13f;
                    Check(ok,NightProof+label+" same-world-points="+deltas.Count+" mean delta="+mean+" p90="+p90);
                    return ok;
                }
                void CheckCamera(string label){
                    var actual=RustRenderedCamera().volumeStack.GetComponent<Exposure>();
                    Check(actual.mode.value==ExposureMode.Fixed&&Mathf.Abs(actual.fixedExposure.value-ev)<.02f&&
                        Vector3.Distance(eye.transform.position,fixedEye)<.01f,
                        NightProof+label+" real exposure and eye translation unchanged");
                }
                Vector2[] turns={new Vector2(-20,levelPitch),new Vector2(20,levelPitch),new Vector2(0,-2),
                    new Vector2(0,27),new Vector2(-90,levelPitch),new Vector2(90,levelPitch),new Vector2(180,levelPitch),
                    new Vector2(0,levelPitch)};
                for(int i=0;i<turns.Length;i++){
                    Aim(heading+turns[i].x,turns[i].y);string tag="dark-qa-angle-"+i;
                    yield return draw(1,false);var first=read(tag+"-world-first");CheckCamera(tag+" first");
                    if(i<4||i==turns.Length-1)CompareWorld(first,tag+" first");
                    yield return draw(12,false);var settled=read(tag+"-world-settled");CheckCamera(tag+" settled");
                    if(i<4||i==turns.Length-1)CompareWorld(settled,tag+" settled");
                    yield return draw(8,true);var held=read(tag+"-off");CheckCamera(tag+" held");
                    var a=NightStats(held,handIds);var b=NightStats(held,lampIds);
                    Check(a.mean<30f&&b.mean<30f&&Delta(a,baselineHand)<=8f&&Delta(b,baselineLamp)<=8f,
                        NightProof+tag+" hand and housing stay dark across yaw/pitch: "+a+" / "+b);
                }
                // Restore original moon-facing angle and prove a real working spotlight
                // lights the same ground points. Keep the viewmodel enabled during both.
                Aim(heading,levelPitch);yield return draw(8,true);var beamOff=read("dark-qa-beam-off");
                flashOn=true;UpdateFlashlightPower();yield return draw(20,true);var beamOn=read("dark-qa-beam-on");
                CheckCamera("beam on");
                int beamSamples=0,brighter=0;
                foreach(var point in points){
                    var uv=eye.WorldToViewportPoint(point);int x=Mathf.RoundToInt(uv.x*(NightWidth-1)),y=Mathf.RoundToInt(uv.y*(NightHeight-1));
                    if(x<2||x>=NightWidth-2||y<2||y>=NightHeight-2||Vector3.Distance(flash.transform.position,point)>flash.range*.94f||
                        Vector3.Angle(eye.transform.forward,point-flash.transform.position)>flash.spotAngle*.45f)continue;
                    // In this fixture, avoid first-person model's lower-right silhouette.
                    if(uv.x>.55f&&uv.y<.60f)continue;
                    if(!DarkQaPatch(beamOff,point,out float off)||!DarkQaPatch(beamOn,point,out float on))continue;
                    beamSamples++;if(on-off>5f)brighter++;
                }
                Check(flash&&flash.isActiveAndEnabled&&beamSamples>=4&&brighter>=Mathf.Max(2,beamSamples/4),
                    NightProof+"actual flashlight illuminates fixed world points: "+brighter+"/"+beamSamples);
                flashOn=false;UpdateFlashlightPower();yield return draw(12,true);var beamRestored=read("dark-qa-beam-off-restored");
                var restoredLamp=NightStats(beamRestored,lampIds);
                Check(!flash.enabled&&Delta(restoredLamp,baselineLamp)<=8f,NightProof+"turning flashlight off returns dark housing "+restoredLamp);
                // A long-playing user repeatedly switches the torch. Compare actual world
                // anchors after the light goes out, not just the housing or the exposure value.
                for(int cycle=0;cycle<8;cycle++){
                    flashOn=true;UpdateFlashlightPower();yield return draw(8,false);
                    flashOn=false;UpdateFlashlightPower();yield return draw(12,false);
                    var recovered=read(cycle==7?"dark-qa-after-eight-toggles":null);
                    CheckCamera("torch cycle "+cycle);
                    CompareWorld(recovered,"torch off cycle "+cycle);
                }
                // Cross actual streaming/reflection cells at the same clock, toggle the
                // real light in each new cell, then compare the original world anchors.
                Vector3 homePawn=pawn.position,homeLocalEye=eye.transform.localPosition;
                bool oldController=controller.enabled;Vector3 route=Vector3.zero;
                foreach(var direction in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back}){
                    bool dry=true;for(int step=1;step<=4;step++){
                        Vector3 p=homePawn+direction*(step*20f);var flat=new Vector2(p.x,p.z);
                        if(!WorldBounds.Contains(flat,4)||world.Sketch.Water(flat)>-12f){dry=false;break;}
                    }
                    if(dry){route=direction;break;}
                }
                Check(route!=Vector3.zero,NightProof+"dry 80m route available for real streaming/torch regression");
                if(route!=Vector3.zero){
                    try{
                        controller.enabled=false;
                        for(int step=1;step<=4;step++){
                            var dest=homePawn+route*(step*20f);dest.y=world.Height(dest.x,dest.z)+.20f;
                            pawn.position=dest;Aim(heading,levelPitch);yield return draw(18,false);
                            flashOn=true;UpdateFlashlightPower();yield return draw(10,false);
                            Check(flash&&flash.enabled,NightProof+"torch on in moved cell "+step);
                            flashOn=false;UpdateFlashlightPower();yield return draw(12,false);
                            var moved=RustRenderedCamera().volumeStack.GetComponent<Exposure>();
                            Check(Mathf.Abs(moved.fixedExposure.value-ev)<.02f,NightProof+"night exposure stable in moved cell "+step);
                        }
                    }finally{
                        pawn.position=homePawn;eye.transform.localPosition=homeLocalEye;Aim(heading,levelPitch);
                        controller.enabled=oldController;flashOn=false;UpdateFlashlightPower();
                    }
                    world.LoadAround(PlayerPosition,true);yield return draw(48,false);
                    CheckCamera("streamed round trip");CompareWorld(read("dark-qa-after-80m-roundtrip"),"streamed 80m round trip torch off");
                }
            }
            finally{
                if(shell!=null&&previousForce!=null)for(int i=0;i<shell.Length;i++)if(shell[i])shell[i].forceRenderingOff=previousForce[i];
                flashOn=false;state.pack[Supplies.Flashlight]=oldCount;state.packBelt[slot]=oldBelt;battery=oldBattery;
                ResetStrike();RefreshHeldItem();flashOn=oldFlash;UpdateFlashlightPower();
                weatherOverride=oldWeather;Aim(oldYaw,oldPitch);setClock(oldClock);
            }
        }

    }
}
