using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string MoonProof="Shattered moon: ";
        /// <summary>Disposable real-player world, actual HDRP camera; no synthetic sky or lighting.</summary>
        IEnumerator VerifyShatteredMoonSky()
        {
            if(!SaveDisk.TestMode||started||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){
                Check(false,MoonProof+"requires actual hardware rendering in an isolated world");yield break;
            }
            string oldSlot=SaveDisk.SlotTestDirectory;
            int oldQuality=QualitySettings.GetQualityLevel();
            bool oldRun=landscapeRun;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","ShatteredMoon-"+Guid.NewGuid().ToString("N"));
            RenderTexture target=null,oldTarget=null;Texture2D image=null;bool oldEnabled=true;float oldVhs=0;int oldPixels=0;
            const int w=1280,h=720;
            string folder=Environment.GetEnvironmentVariable("SECTOR17_MOON_QA_OUTPUT")??Path.Combine(Application.temporaryCachePath,"PlayerCheck");
            Directory.CreateDirectory(folder);
            try {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                if(!OpenWildFixture(1,781433)){Check(false,MoonProof+"failed to seed expedition");yield break;}
                landscapeRun=true;nightVision=0;flashOn=false;weatherOverride=1;Open(null);
                oldVhs=monitor.Vhs;oldPixels=monitor.Pixels;monitor.Vhs=0;monitor.Pixels=0;
                var pass=s17Lighting.ShatteredMoon;var stars=s17Lighting.SectorStars;Check(pass!=null&&pass.Ready,MoonProof+"actual lunar mesh buffers, shader and textures loaded");
                Check(stars!=null&&stars.Ready,MoonProof+"actual independent procedural star shader resources loaded");
                if(pass==null||!pass.Ready)yield break;
                var reference=ShatteredMoonSkyPass.VisualRotation(0);Vector3 dir=reference*Vector3.forward;
                float worst=0;for(int i=1;i<=1440;i++)worst=Mathf.Max(worst,Quaternion.Angle(reference,ShatteredMoonSkyPass.VisualRotation(i/1440f)));
                float altitude=Mathf.Asin(dir.y)*Mathf.Rad2Deg;
                Check(worst<.001f&&Vector3.Dot(Vector3.ProjectOnPlane(dir,Vector3.up).normalized,Vector3.right)>.99999f&&Mathf.Abs(altitude-ShatteredMoonSkyPass.FixedAltitude)<.025f,
                    MoonProof+"fixed EAST and unchanged orientation throughout 1440 minutes, altitude="+altitude+" delta="+worst);
                float diameter=2f*Mathf.Atan(ShatteredMoonSkyPass.BodyRadius/ShatteredMoonSkyPass.Distance)*Mathf.Rad2Deg;
                Check(diameter>33.5f&&diameter<35.5f,MoonProof+"slightly smaller actual lunar angular diameter="+diameter);
                Check(pass.OrbitalShardCount==81&&ShatteredMoonSkyPass.OrbitPhase(0)==0&&ShatteredMoonSkyPass.OrbitPhase(1500)==0&&Mathf.Abs(ShatteredMoonSkyPass.OrbitPhase(150)-.1f)<.00001f,
                    MoonProof+"81 independent pivots, 10x slower seamless 1500s orbital transform");
                Check(ShatteredMoonSkyPass.PulsePhase(0)==0f&&ShatteredMoonSkyPass.PulsePhase(10)==0f&&
                      Mathf.Abs(ShatteredMoonSkyPass.PulsePhase(5)-.5f)<.00001f&&ShatteredMoonSkyPass.LoopPhase(90)==0f&&
                      Mathf.Abs(ShatteredMoonSkyPass.LoopPhase(9)-.1f)<.00001f,
                    MoonProof+"10s intact gap/surface cycle and independently 9x slower 90s external lifecycle");
                Vector2 home=FlatPoint(world.Base),site=home;float best=float.NegativeInfinity;
                var sketch=world.Sketch;
                for(int i=0;i<500;i++){
                    float a=2.39996323f*i,r=90+8*Mathf.Sqrt(i);var p=home+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r;
                    if(!WorldBounds.Contains(p,50)||sketch.Water(p)>-22||sketch.Road(p)>-15||sketch.Rail(p)>-20||
                        world.SketchUrbanObstacle(p,12)||world.SketchOccupied(p)||sketch.Mountain(p)>.36f)continue;
                    float elevation=world.Height(p.x,p.y);
                    float score=2*sketch.BiomeWeights(p)[3]-.025f*Mathf.Abs(world.Height(p.x+12,p.y)-elevation);
                    if(score>best){best=score;site=p;}
                }
                var feet=new Vector3(site.x,world.Height(site.x,site.y)+13f,site.y);
                world.LoadAround(feet,true);Physics.SyncTransforms();Teleport(feet,0);
                noticeUntil=0;armSpace.gameObject.SetActive(false);
                oldEnabled=eye.enabled;oldTarget=eye.targetTexture;
                target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
                image=new Texture2D(w,h,TextureFormat.RGB24,false);
                eye.enabled=false;eye.targetTexture=target;
                void Aim(float t,bool centered=true){
                    var dir=ShatteredMoonSkyPass.VisualRotation(t)*Vector3.forward;
                    if(Mathf.Abs(dir.y)<.99999f)yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
                    pawn.rotation=Quaternion.Euler(0,yaw,0);
                    pitch=-Mathf.Asin(Mathf.Clamp(dir.y,-1f,1f))*Mathf.Rad2Deg+(centered?0f:10f);
                    eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                }
                void SetClock(float t){clock=t*ShiftLength;UpdateAmbience();}
                IEnumerator Draw(int frames){
                    for(int i=0;i<frames;i++){
                        if((i&7)==0)world.LoadAround(PlayerPosition,false);else world.TickStreamVisualFrame(PlayerPosition);
                        UpdateAmbience();armSpace.gameObject.SetActive(false);
                        world.SubmitFocusForManualCamera();SectorCapture.Render(eye,target);yield return null;
                    }
                }
                Color32[] Capture(string label){
                    var prev=RenderTexture.active;RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply();RenderTexture.active=prev;
                    var px=image.GetPixels32();if(label!=null)File.WriteAllBytes(Path.Combine(folder,label+".png"),image.EncodeToPNG());
                    return px;
                }
                IEnumerator CheckVisual(float t,string label){
                    SetClock(t);Aim(t);yield return Draw(14);
                    int n=pass.DrawnFrames;
                    var on=Capture("moon-"+label);
                    // The comparison renders the same real camera/world with the
                    // presentation alone suspended, without restoring a second sky disc.
                    pass.Evaluate(false,t,0,1,1);
                    world.SubmitFocusForManualCamera();SectorCapture.Render(eye,target);yield return null;
                    var off=Capture(null);
                    UpdateAmbience();yield return Draw(2);
                    var center=eye.WorldToViewportPoint(eye.transform.position+pass.Direction*ShatteredMoonSkyPass.Distance);
                    int cx=Mathf.RoundToInt(center.x*w),cy=Mathf.RoundToInt(center.y*h);
                    float radius=h*.5f*ShatteredMoonSkyPass.BodyRadius/(ShatteredMoonSkyPass.Distance*Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f));
                    int changed=0,samples=0,clipped=0;
                    for(int y=Mathf.Max(0,cy-(int)radius);y<Mathf.Min(h,cy+(int)radius);y+=2)
                    for(int x=Mathf.Max(0,cx-(int)radius);x<Mathf.Min(w,cx+(int)radius);x+=2){
                        float dx=(x-cx)/radius,dy=(y-cy)/radius;
                        if(dx*dx+dy*dy>.79f)continue;
                        var a=on[y*w+x];var b=off[y*w+x];samples++;
                        if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>22)changed++;
                        if(a.r>=250&&a.g>=250&&a.b>=250)clipped++;
                    }
                    Check(pass.Visible&&pass.DrawnFrames>n&&pass.LastDrawCount==4&&pass.LastDepthResetCount==1&&samples>200&&changed>samples*.16f&&clipped<samples*.10f,
                        MoonProof+label+" actual rendered geometry vs absent moon changed="+changed+"/"+samples+" broad white="+clipped+" draws="+pass.LastDrawCount);
                    Debug.Log(MoonProof+label+" opacity="+pass.DisplayOpacity.ToString("F3")+" gain="+pass.EnergyGain.ToString("F3")+" EV="+s17Lighting.CurrentExposureEV+" output="+folder);
                }
                yield return CheckVisual(.5f,"1200");
                float dayOpacity=pass.DisplayOpacity,dayGain=pass.EnergyGain;
                Check(stars!=null&&stars.Visibility<.0001f&&stars.LastDrawCount==0,MoonProof+"daytime stars hidden (no star draw)");
                Check(sun.intensity>10000&&s17Lighting.CurrentLunarLux==0f,MoonProof+"day sunlight and zero lunar world lux unchanged");
                // Reference the existing native noon Sun (same real eye / FOV).
                // Its halo is photometric; no light or sun size is changed here.
                var sunDirection=-sun.transform.forward;
                if(Mathf.Abs(sunDirection.y)<.99999f)yaw=Mathf.Atan2(sunDirection.x,sunDirection.z)*Mathf.Rad2Deg;
                pawn.rotation=Quaternion.Euler(0,yaw,0);
                pitch=-Mathf.Asin(Mathf.Clamp(sunDirection.y,-1f,1f))*Mathf.Rad2Deg;
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                yield return Draw(8);Capture("sun-noon-reference");
                var sunHD=sun.GetComponent<HDAdditionalLightData>();
                float visualSun=sunHD.diameterMultiplerMode?sunHD.diameterMultiplier*sunHD.angularDiameter:sunHD.diameterOverride;
                Debug.Log(MoonProof+"reference existing sun disk angular diameter="+visualSun+" (apparent halo separately captured)");
                yield return CheckVisual((20*60+25)/1440f,"2025");
                Check(dayOpacity<.30f&&pass.DisplayOpacity>.90f&&pass.DisplayOpacity>dayOpacity&&pass.EnergyGain>dayGain&&pass.EnergyGain<.82f&&sun.intensity<.01f&&s17Lighting.CurrentLunarLux==0f,
                    MoonProof+"night visibly stronger; no new world light");
                SetClock(1439f/1440f);Aim(0);yield return Draw(4);
                float e1=s17Lighting.CurrentExposureEV;Capture("moon-2359");
                SetClock(0);yield return Draw(1);float e2=s17Lighting.CurrentExposureEV;Capture("moon-0000-first");
                yield return Draw(5);Capture("moon-0000");
                SetClock(1f/1440f);yield return Draw(1);float e3=s17Lighting.CurrentExposureEV;
                Capture("moon-0001-first");
                Check(Mathf.Abs(e1-e2)<.05f&&Mathf.Abs(e3-e2)<.05f&&s17Lighting.CurrentLunarLux==0f,
                    MoonProof+"unchanged exposure at 23:59, 00:00 and 00:01: "+e1+" / "+e2+" / "+e3);
                yield return CheckVisual(0,"east-0000");
                // Same actual HDRP camera, time, world, geometry and animation
                // phases; the isolated QA switch changes ONLY the anomaly tone.
                // Both tone variants use the exact same pre-cloud geometry; no post-cloud
                // lunar repaint. The switch cannot be enabled in ordinary play.
                pass.QAPulse(.34f);pass.QALoop(.32f);pass.QAOrbit(.06f);
                float dimRadius=h*.5f*ShatteredMoonSkyPass.BodyRadius/(ShatteredMoonSkyPass.Distance*Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f));
                foreach(int minute in new[]{19,720}){
                    float t=minute/1440f;SetClock(t);Aim(t);yield return Draw(14);
                    float until=Time.unscaledTime+4f;
                    while(s17Lighting.DarkNightFallbackActive&&Time.unscaledTime<until)yield return Draw(1);
                    string label=(minute/60).ToString("D2")+(minute%60).ToString("D2");
                    if(minute==19){yield return new WaitForSecondsRealtime(7f);yield return Draw(8);}
                    pass.QAUseLegacyTone(true);yield return Draw(8);var legacy=Capture("moon-tone-"+label+"-0106");
                    pass.QAUseLegacyTone(false);yield return Draw(8);var dim=Capture("moon-tone-"+label+"-0107");
                    long baseLum=0,newLum=0,baseEnergy=0,newEnergy=0;int body=0,bodyChanged=0,ground=0,groundChanged=0,sky=0,skyChanged=0,energySamples=0;
                    var hist=new int[256];
                    for(int y=0;y<h;y+=2)for(int x=0;x<w;x+=2){
                        float dx=(x-w*.5f)/dimRadius,dy=(y-h*.5f)/dimRadius,rr=dx*dx+dy*dy;
                        var a=legacy[y*w+x];var b=dim[y*w+x];int diff=Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);
                        int oldL=(54*a.r+183*a.g+19*a.b)>>8,newL=(54*b.r+183*b.g+19*b.b)>>8;
                        if(y<h*.10f){ground++;if(diff>25)groundChanged++;}
                        if(rr>4.8f&&y>h*.64f){sky++;if(diff>25)skyChanged++;}
                        if(rr<3.2f&&oldL>45&&a.r>a.g+6&&a.b>a.g+10){energySamples++;baseEnergy+=oldL;newEnergy+=newL;}
                        if(rr>.72f||Mathf.Abs(dx)<.10f||Mathf.Abs(dy)<.12f||oldL<35)continue;
                        body++;baseLum+=oldL;newLum+=newL;hist[newL]++;if(diff>18)bodyChanged++;
                    }
                    int cumulative=0,p90=0;
                    for(int i=0;i<256;i++){cumulative+=hist[i];if(cumulative>=body*.90f){p90=i;break;}}
                    float ratio=(float)newLum/Math.Max(1L,baseLum);
                    bool night=minute==19;
                    float priorContrast=(float)baseEnergy*Math.Max(1,body)/Math.Max(1L,baseLum)/Math.Max(1,energySamples);
                    float newContrast=(float)newEnergy*Math.Max(1,body)/Math.Max(1L,newLum)/Math.Max(1,energySamples);
                    if(night)Check(energySamples>25&&newContrast>priorContrast*1.04f&&newEnergy>baseEnergy*.75f,
                        MoonProof+"violet plasma relative to dark rock contrast "+priorContrast.ToString("F2")+"->"+newContrast.ToString("F2")+" samples="+energySamples);
                    Check(body>1000&&groundChanged<ground*.06f&&skyChanged<sky*.06f&&
                        (night?ratio>.68f&&ratio<.93f&&p90<90:Mathf.Abs(1f-ratio)<.035f),
                        MoonProof+"matched 0.106/0.107 tone "+label+" body luma="+baseLum/Math.Max(1,body)+"->"+newLum/Math.Max(1,body)+" ratio="+ratio.ToString("F3")+" p90="+p90+" changes="+bodyChanged+"/"+body+" sky="+skyChanged+"/"+sky+" foreground="+groundChanged+"/"+ground);
                }
                pass.QAUseLegacyTone(false);pass.QAPulse(-1f);pass.QALoop(-1f);pass.QAOrbit(-1f);
                SetClock(0);Aim(0);yield return Draw(4);
                // Restore the original natural moon in addition to the fixed East
                // satellite. At midnight their directions are different, one at
                // the zenith, one 27 degrees up on the eastern horizon.
                var ordinary=Array.Find(s17Lighting.GetComponentsInChildren<Light>(true),l=>l.name.IndexOf("moonlight",StringComparison.OrdinalIgnoreCase)>=0);
                var ordinaryHD=ordinary?ordinary.GetComponent<HDAdditionalLightData>():null;
                Check(ordinary&&ordinaryHD&&ordinaryHD.interactsWithSky&&ordinary.enabled&&ordinary.intensity==0f&&Mathf.Abs(ordinaryHD.diameterOverride-1.16f)<.001f&&Vector3.Dot(-ordinary.transform.forward,Vector3.up)>.999f&&Vector3.Angle(-ordinary.transform.forward,pass.Direction)>48f,
                    MoonProof+"two distinct moons: ordinary 1.16deg at zenith, giant fixed East, both zero extra lux");
                if(ordinary&&ordinaryHD){
                    pitch=-90f;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                    yield return Draw(14);
                    // The stock renderer deliberately uses a short HDRI fallback
                    // following a time seek to avoid the white flash. Wait for the
                    // real physical sky exactly as the original night regression.
                    float deadline=Time.unscaledTime+4f;
                    while(s17Lighting.DarkNightFallbackActive&&Time.unscaledTime<deadline)yield return Draw(1);
                    Check(s17Lighting.PhysicalNightSkyActive&&!s17Lighting.DarkNightFallbackActive,
                        MoonProof+"real physical sky restored after bounded time-seek settle");
                    yield return Draw(5);var ordinaryOn=Capture("moon-normal-zenith");
                    // The natural disk itself, not just a rotation variable, must be
                    // brighter than neighboring space. The bigger East body is far
                    // from this tiny center sample.
                    int cx=w/2,cy=h/2,peak=0,outside=0,count=0;
                    for(int yy=-16;yy<=16;yy++)for(int xx=-16;xx<=16;xx++){
                        int rr=xx*xx+yy*yy;var c=ordinaryOn[(cy+yy)*w+cx+xx];int l=(54*c.r+183*c.g+19*c.b)>>8;
                        if(rr<=9)peak=Mathf.Max(peak,l);else if(rr>=100&&rr<=256){outside+=l;count++;}
                    }
                    Check(peak>outside/Mathf.Max(1,count)+15,MoonProof+"actual normal moon zenith disc above adjacent sky peak="+peak+" sky="+outside/Mathf.Max(1,count));
                    // Actual same-camera 0.58 / 1.16-degree disk witness. The
                    // ordinary moon's native surface radiance, time, direction,
                    // exposure and zero lux stay unchanged across the size A/B.
                    float desiredDiameter=ordinaryHD.diameterOverride;
                    float priorEV=s17Lighting.CurrentExposureEV;
                    ordinaryHD.diameterOverride=.58f;yield return Draw(8);var normalSmall=Capture("moon-normal-0106-size");
                    ordinaryHD.diameterOverride=desiredDiameter;yield return Draw(8);var normalLarge=Capture("moon-normal-0107-size");
                    int smallCount=0,largeCount=0,smallCore=0,largeCore=0;
                    int threshold=Mathf.Max(95,outside/Mathf.Max(1,count)+35);
                    for(int yy=-16;yy<=16;yy++)for(int xx=-16;xx<=16;xx++){
                        if(xx*xx+yy*yy>225)continue;
                        var aa=normalSmall[(cy+yy)*w+cx+xx];var bb=normalLarge[(cy+yy)*w+cx+xx];
                        int aL=(54*aa.r+183*aa.g+19*aa.b)>>8,bL=(54*bb.r+183*bb.g+19*bb.b)>>8;
                        if(aL>=threshold)smallCount++;if(bL>=threshold)largeCount++;
                        if(xx*xx+yy*yy<=4){smallCore=Mathf.Max(smallCore,aL);largeCore=Mathf.Max(largeCore,bL);}
                    }
                    float apparentRatio=Mathf.Sqrt((float)largeCount/Mathf.Max(1,smallCount));
                    Check(smallCount>5&&apparentRatio>1.45f&&apparentRatio<2.8f&&Mathf.Abs(largeCore-smallCore)<=15&&
                        ordinary.intensity==0f&&s17Lighting.CurrentLunarLux==0f&&Mathf.Abs(s17Lighting.CurrentExposureEV-priorEV)<.001f,
                        MoonProof+"normal moon apparent luminous diameter doubled without light/exposure change, pixels="+smallCount+"->"+largeCount+" ratio="+apparentRatio.ToString("F2")+" core="+smallCore+"->"+largeCore);
                    // Both real visual bodies in one wide witness frame. FOV is
                    // restored before any other test and is not changed in play.
                    float originalFov=eye.fieldOfView;
                    eye.fieldOfView=110f;yaw=90f;pitch=-55f;pawn.rotation=Quaternion.Euler(0,yaw,0);
                    eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                    yield return Draw(5);var dual=Capture("moon-two-bodies-wide");
                    var aUV=eye.WorldToViewportPoint(eye.transform.position-ordinary.transform.forward*100f);
                    var bUV=eye.WorldToViewportPoint(eye.transform.position+pass.Direction*ShatteredMoonSkyPass.Distance);
                    int ay=Mathf.RoundToInt(aUV.y*h),ax=Mathf.RoundToInt(aUV.x*w),by=Mathf.RoundToInt(bUV.y*h),bx=Mathf.RoundToInt(bUV.x*w);
                    bool contained=aUV.z>0&&bUV.z>0&&ax>4&&ax<w-4&&ay>4&&ay<h-4&&bx>20&&bx<w-20&&by>20&&by<h-20;
                    int smallPeak=0,largePeak=0;
                    if(contained){
                        for(int yy=-3;yy<=3;yy++)for(int xx=-3;xx<=3;xx++){var c=dual[(ay+yy)*w+ax+xx];smallPeak=Mathf.Max(smallPeak,(54*c.r+183*c.g+19*c.b)>>8);}
                        for(int yy=-35;yy<=35;yy+=3)for(int xx=-35;xx<=35;xx+=3){var c=dual[(by+yy)*w+bx+xx];largePeak=Mathf.Max(largePeak,(54*c.r+183*c.g+19*c.b)>>8);}
                    }
                    Check(contained&&Mathf.Abs(ay-by)>180&&smallPeak>30&&largePeak>40,
                        MoonProof+"both separate rendered moons in one wide image normal="+smallPeak+" giant="+largePeak+" separation="+Mathf.Abs(ay-by));
                    eye.fieldOfView=originalFov;
                    Aim(0);yield return Draw(4);
                }
                // The exact same world and camera at two independently selected
                // orbital phases. Actual rasterized pixels outside the rock disk
                // change when the orbit transform moves the physical shard vertices.
                pass.QAOrbit(0f);yield return Draw(6);var orbitA=Capture("moon-orbit-a");
                pass.QAOrbit(.08f);yield return Draw(8);var orbitB=Capture("moon-orbit-b");
                pass.QAOrbit(-1f);
                float pr=h*.5f*ShatteredMoonSkyPass.BodyRadius/(ShatteredMoonSkyPass.Distance*Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f));
                int motionPixels=0, motionSamples=0;
                for(int y=0;y<h;y+=2)for(int x=0;x<w;x+=2){
                    float dx=(x-w*.5f)/pr,dy=(y-h*.5f)/pr,rr=dx*dx+dy*dy;
                    if(rr<1.25f||rr>3.1f)continue;motionSamples++;
                    var a=orbitA[y*w+x];var b=orbitB[y*w+x];
                    if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>25)motionPixels++;
                }
                Check(motionPixels>70&&motionSamples>500,MoonProof+"rasterized independent debris changed exterior pixels="+motionPixels+"/"+motionSamples);
                // Actual wall-clock orbital pacing; stop only test-controlled energy and
                // stars so the moving exterior rocks, not plasma, dominate the difference.
                bool oldStarEnable=stars!=null&&stars.enabled;
                if(stars!=null)stars.enabled=false;
                pass.QAPulse(.24f);pass.QALoop(-1f);pass.QAOrbit(-1f);yield return Draw(7);
                float slowBefore=pass.LastOrbitPhase,loopBefore=pass.LastLoopPhase;double slowStart=Time.unscaledTimeAsDouble;
                var slowA=Capture("moon-orbit-realtime-before");
                yield return new WaitForSecondsRealtime(7f);
                yield return Draw(7);double actualSeconds=Time.unscaledTimeAsDouble-slowStart;
                float slowDelta=Mathf.Repeat(pass.LastOrbitPhase-slowBefore,1f),loopDelta=Mathf.Repeat(pass.LastLoopPhase-loopBefore,1f);
                var slowB=Capture("moon-orbit-realtime-after");
                int slowChanged=0;
                for(int y=0;y<h;y+=2)for(int x=0;x<w;x+=2){
                    float dx=(x-w*.5f)/pr,dy=(y-h*.5f)/pr,rr=dx*dx+dy*dy;if(rr<1.38f||rr>3.9f)continue;
                    var a=slowA[y*w+x];var b=slowB[y*w+x];if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>22)slowChanged++;
                }
                Check(actualSeconds>=7.0&&slowDelta>.003f&&slowDelta<.015f&&Mathf.Abs(slowDelta-(float)(actualSeconds/ShatteredMoonSkyPass.OrbitSeconds))<.001f&&slowChanged>25,
                    MoonProof+"actual slow unfrozen 10x orbit over "+actualSeconds.ToString("F2")+" seconds phaseDelta="+slowDelta+" exterior pixels="+slowChanged);
                Check(Mathf.Abs(loopDelta-(float)(actualSeconds/ShatteredMoonSkyPass.LoopSeconds))<.008f&&loopDelta>.055f&&loopDelta<.17f,
                    MoonProof+"actual slow independent external shape/lifetime phase over "+actualSeconds.ToString("F2")+" seconds delta="+loopDelta);
                // Freeze genuine rubble and gap pulse at the same camera. Change only
                // external strand lifecycle phase; four actual snapshots show progressive
                // anchor-to-anchor reveal/return/fade, not a global brightness flicker.
                pass.QAOrbit(.041f);pass.QALoop(.07f);yield return Draw(5);var loopA=Capture("moon-loop-life-007");
                pass.QALoop(.29f);yield return Draw(5);Capture("moon-loop-life-029");
                pass.QALoop(.57f);yield return Draw(5);var loopB=Capture("moon-loop-life-057");
                pass.QALoop(.88f);yield return Draw(5);Capture("moon-loop-life-088");
                int loopChanges=0;
                for(int y=0;y<h;y+=2)for(int x=0;x<w;x+=2){
                    float dx=(x-w*.5f)/pr,dy=(y-h*.5f)/pr;if(dx*dx+dy*dy>3.1f)continue;
                    var a=loopA[y*w+x];var b=loopB[y*w+x];if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>22)loopChanges++;
                }
                Check(loopChanges>90,MoonProof+"actual external 90s lifecycle geometry/reveal raster pixels="+loopChanges);
                pass.QALoop(-1f);pass.QAPulse(-1f);pass.QAOrbit(-1f);if(stars!=null)stars.enabled=oldStarEnable;

                // Every lunar draw precedes native HDRP fog/cloud compositing.
                // Document actual dusk/dawn frames without an after-cloud repaint.
                // A separate native-opacity fixture below proves stone AND energy
                // are occluded when actual cloud optical depth overlaps them.
                int savedWeather=weatherOverride;weatherOverride=-1;
                pass.QAPulse(.34f);pass.QALoop(.32f);pass.QAOrbit(.06f);
                var moonHost=Array.Find(s17Lighting.GetComponentsInChildren<CustomPassVolume>(true),v=>v.customPasses.Contains(pass));
                Check(moonHost!=null&&moonHost.injectionPoint==CustomPassInjectionPoint.AfterOpaqueAndSky,
                    MoonProof+"four lunar draws and exact-far stencil restore precede all native HDRP clouds; no post-cloud lunar repaint");
                foreach(int minute in new[]{0,235,240,245,330,720}){
                    float t=minute/1440f;SetClock(t);Aim(t);yield return Draw(10);
                    float until=Time.unscaledTime+4f;
                    while(s17Lighting.DarkNightFallbackActive&&Time.unscaledTime<until)yield return Draw(1);
                    string label=(minute/60).ToString("D2")+(minute%60).ToString("D2");
                    yield return Draw(6);var pix=Capture("moon-weather-"+label);
                    int samples=0,white=0;long sum=0;
                    for(int y=0;y<h;y+=2)for(int x=0;x<w;x+=2){
                        float dx=(x-w*.5f)/pr,dy=(y-h*.5f)/pr;
                        if(dx<.10f||dx>.66f||Mathf.Abs(dy)<.12f||Mathf.Abs(dy)>.58f||dx*dx+dy*dy>.75f)continue;
                        var c=pix[y*w+x];samples++;sum+=(54*c.r+183*c.g+19*c.b)>>8;
                        if(c.r>=250&&c.g>=250&&c.b>=250)white++;
                    }
                    Check(samples>300&&white<samples*.10f&&pass.LastDrawCount==4&&pass.LastDepthResetCount==1&&s17Lighting.CurrentLunarLux==0f,
                        MoonProof+"native cloud/fog composition "+label+" with pre-cloud lunar geometry, luma="+sum/Math.Max(1,samples)+" clipped="+white+"/"+samples);
                }
                weatherOverride=0;SetClock(.5f);Aim(.5f);yield return Draw(24);Capture("moon-day-dense-clouds");
                Check(pass.LastDrawCount==4&&pass.LastDepthResetCount==1&&pass.Darkness<.08f&&stars!=null&&stars.LastDrawCount==0,
                    MoonProof+"dense daytime native clouds, pre-cloud lunar mesh, no stars");
                weatherOverride=savedWeather;pass.QAOrbit(-1f);pass.QAPulse(-1f);pass.QALoop(-1f);SetClock(0);Aim(0);yield return Draw(5);
                // Real render and resource lifecycle, not just a simulated cleanup.
                var host=Array.Find(s17Lighting.GetComponentsInChildren<CustomPassVolume>(true),
                    v=>v.customPasses.Contains(pass));
                Check(host!=null,MoonProof+"custom pass owner volume present");
                if(host!=null){
                    int generation=pass.ResourceGeneration;
                    host.enabled=false;
                    Check(!pass.Ready,MoonProof+"volume disable releases the actual buffers");
                    host.enabled=true;
                    SetClock(0);Aim(0);yield return Draw(4);
                    Check(pass.Ready&&pass.ResourceGeneration>generation&&pass.LastDrawCount==4&&pass.LastDepthResetCount==1,
                        MoonProof+"volume re-enable rebuilds and renders new lunar buffers");
                }
                if(QualitySettings.names.Length>1){
                    int other=(oldQuality+1)%QualitySettings.names.Length;
                    QualitySettings.SetQualityLevel(other,true);
                    SetClock(0);Aim(0);yield return Draw(6);
                    Check(QualitySettings.GetQualityLevel()==other&&pass.Ready&&pass.LastDrawCount==4&&pass.LastDepthResetCount==1,
                        MoonProof+"lunar draw after switching real graphics quality");
                    QualitySettings.SetQualityLevel(oldQuality,true);
                    SetClock(0);Aim(0);yield return Draw(6);
                    Check(QualitySettings.GetQualityLevel()==oldQuality&&pass.Ready&&pass.LastDrawCount==4&&pass.LastDepthResetCount==1,
                        MoonProof+"lunar draw after restoring graphics quality");
                    Capture("moon-east-quality-restored");
                }
                // Actual same-camera star-only sky comparison, well away from the
                // moon's field. Existing fog/landscape are left in the render.
                if(stars!=null){
                    SetClock(0);yaw=270;pitch=-24;pawn.rotation=Quaternion.Euler(0,yaw,0);eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                    yield return Draw(14);var skyOn=Capture("star-night-west");
                    Check(stars.Visibility>.8f&&stars.LastDrawCount==1&&pass.LastDrawCount==0&&pass.LastDepthResetCount==0,
                        MoonProof+"star field visible with one draw and moon outside view");
                    stars.Evaluate(false,0,1,1);world.SubmitFocusForManualCamera();SectorCapture.Render(eye,target);yield return null;var skyOff=Capture("star-night-west-off");
                    int starChanged=0,groundChanged=0,groundCount=0;
                    for(int y=0;y<h;y+=2)for(int x=0;x<w;x+=2){
                        var a=skyOn[y*w+x];var b=skyOff[y*w+x];int diff=Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);
                        if(y>h*.55f&&diff>12)starChanged++;
                        if(y<h*.10f){groundCount++;if(diff>25)groundChanged++;}
                    }
                    Check(starChanged>80&&groundChanged<groundCount*.07f,MoonProof+"actual celestial star-only pixel changes sky="+starChanged+" foreground="+groundChanged+"/"+groundCount);
                    UpdateAmbience();
                }
                yield return VerifyNightClouds(Draw,Capture,w,h);
                yield return VerifyLunarCloudOcclusion(Draw,Capture,w,h);
                // Look away: no lunar draw calls while the model is outside the frustum.
                pitch=90;eye.transform.localRotation=Quaternion.Euler(90f,0,0);
                yield return Draw(3);Check(pass.LastDrawCount==0&&pass.LastDepthResetCount==0,MoonProof+"offscreen lunar mesh culled (no extra render draws)");
                MoveTo(Location.Maze,"test/shattered-moon");SetClock(0);
                Check(!pass.Visible&&Indoor&&!FieldVisible,MoonProof+"no moon in an enclosed interior");
                Debug.Log(MoonProof+"evidence="+folder+" GPU="+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType);
            }finally{
                if(QualitySettings.GetQualityLevel()!=oldQuality)QualitySettings.SetQualityLevel(oldQuality,true);
                if(eye&&target){eye.targetTexture=oldTarget;eye.enabled=oldEnabled;}
                if(target)RenderTexture.ReleaseTemporary(target);if(image)Destroy(image);
                if(started){armSpace.gameObject.SetActive(true);monitor.Vhs=oldVhs;monitor.Pixels=oldPixels;BackToTitle();}
                landscapeRun=oldRun;SaveDisk.SlotTestDirectory=oldSlot;
            }
        }
    }
}
