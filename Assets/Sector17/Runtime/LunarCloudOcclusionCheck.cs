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
        // Real HDRP volume, real camera, real celestial mesh, real raymarched opacity.
        // Changes to weather enable/offset/density here exist ONLY in this disposable
        // standalone check. No authored cloud geometry or guessed masks are used.
        IEnumerator VerifyLunarCloudOcclusion(Func<int,IEnumerator> draw,Func<string,Color32[]> capture,int width,int height)
        {
            const string tag="Moon cloud front: ";
            if(!SaveDisk.TestMode||s17Lighting==null)yield break;
            var lunar=s17Lighting.ShatteredMoon;var radiance=s17Lighting.NightCloudRadiance;
            var weather=s17Lighting.GetComponent<Volume>();
            VolumetricClouds clouds=null;
            bool ready=lunar!=null&&radiance!=null&&weather&&weather.sharedProfile&&weather.sharedProfile.TryGet(out clouds);
            Check(ready,tag+"real weather volume and native cloud-history reader");
            if(!ready)yield break;
            float priorClock=clock,priorYaw=yaw,priorPitch=pitch,priorDensity=clouds.densityMultiplier.value,priorShape=clouds.shapeFactor.value,
                priorErosion=clouds.erosionFactor.value,priorMapSpeed=clouds.cloudMapSpeedMultiplier.value,priorShapeSpeed=clouds.shapeSpeedMultiplier.value,
                priorErosionSpeed=clouds.erosionSpeedMultiplier.value,priorVShape=clouds.verticalShapeWindSpeed.value,priorVErosion=clouds.verticalErosionWindSpeed.value;
            Vector2 priorOffset=clouds.cloudOffset.value;Vector3 priorShapeOffset=clouds.shapeOffset.value;
            int priorWeather=weatherOverride;bool priorCloud=clouds.enable.value;
            var stars=s17Lighting.SectorStars;bool priorStars=stars!=null&&stars.enabled;
            var dir=ShatteredMoonSkyPass.VisualRotation(0)*Vector3.forward;
            float radius=height*.5f*ShatteredMoonSkyPass.BodyRadius/(ShatteredMoonSkyPass.Distance*Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f));
            float far=SystemInfo.usesReversedZBuffer?0f:1f;
            void AimMoon()
            {
                yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;pitch=-Mathf.Asin(dir.y)*Mathf.Rad2Deg;
                pawn.rotation=Quaternion.Euler(0,yaw,0);eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            }
            IEnumerator NativeDraw(bool enabled,int frames,Vector2 offset)
            {
                // Both branches use the same fixed clock, camera, mesh phases, and lighting.
                // Only the native HDRP cloud volume changes for the paired test witness.
                for(int i=0;i<frames;i++){
                    UpdateAmbience();armSpace.gameObject.SetActive(false);
                    clouds.enable.Override(enabled);
                    if(enabled){
                        // Use the real native overcast-like shape/density/erosion, not
                        // the sparse Cloudy model from the ordinary auto-weather test.
                        // Its genuine world-space noise is placed across the East sky.
                        clouds.densityMultiplier.Override(.98f);clouds.shapeFactor.Override(.45f);clouds.erosionFactor.Override(.50f);
                        clouds.cloudOffset.Override(priorOffset);
                        clouds.shapeOffset.Override(priorShapeOffset+new Vector3(offset.x,0f,offset.y));
                        // Freeze native cloud advection only for paired energy witnesses.
                        clouds.cloudMapSpeedMultiplier.Override(0f);clouds.shapeSpeedMultiplier.Override(0f);clouds.erosionSpeedMultiplier.Override(0f);
                        clouds.verticalShapeWindSpeed.Override(0f);clouds.verticalErosionWindSpeed.Override(0f);
                    }
                    world.SubmitFocusForManualCamera();SectorCapture.Render(eye,eye.targetTexture);yield return null;
                }
            }
            int EnergySignal(Color32 on,Color32 off)
            {
                // Positive RGB contribution measured by toggling the actual energy
                // draw alone, including the faint daytime violet line over blue sky.
                return Math.Max(0,on.r-off.r)+Math.Max(0,on.g-off.g)+Math.Max(0,on.b-off.b);
            }
            float SkyOrientation(bool flip)
            {
                int top=0,bottom=0,n=0;
                for(int y=height/12;y<height/5;y+=8)for(int x=width/8;x<width*7/8;x+=8){
                    n++;
                    if(radiance.QARawAt(x,height-1-y,width,height,flip).y==far)top++;
                    if(radiance.QARawAt(x,y,width,height,flip).y==far)bottom++;
                }
                return (float)(top-bottom)/Math.Max(1,n);
            }
            string MaskStats(bool flip,bool center)
            {
                int n=0,valid=0,sky=0,finite=0,cloud=0,covered=0;float maxOpacity=0,minAlpha=2,maxAlpha=-1,
                    minCloudDepth=float.PositiveInfinity,maxCloudDepth=float.NegativeInfinity,minScene=float.PositiveInfinity,maxScene=float.NegativeInfinity,minCount=float.PositiveInfinity,maxCount=float.NegativeInfinity;
                for(int y=0;y<height;y+=4)for(int x=0;x<width;x+=4){
                    float dx=(x-width*.5f)/radius,dy=(y-height*.5f)/radius;
                    if(center&&dx*dx+dy*dy>.66f)continue;
                    var h=radiance.QARawAt(x,y,width,height,flip);
                    n++;if(h.x>=.5f&&h.x<=16.01f)valid++;
                    if(h.y==far)sky++;else if(!float.IsNaN(h.y)&&!float.IsInfinity(h.y))finite++;
                    if(h.z!=far)cloud++;
                    float a=radiance.QAOpacityAt(x,y,width,height,flip);if(a>=.12f)covered++;maxOpacity=Mathf.Max(maxOpacity,a);
                    minAlpha=Mathf.Min(minAlpha,h.w);maxAlpha=Mathf.Max(maxAlpha,h.w);
                    minCloudDepth=Mathf.Min(minCloudDepth,h.z);maxCloudDepth=Mathf.Max(maxCloudDepth,h.z);
                    minScene=Mathf.Min(minScene,h.y);maxScene=Mathf.Max(maxScene,h.y);
                    minCount=Mathf.Min(minCount,h.x);maxCount=Mathf.Max(maxCount,h.x);
                }
                return $"n={n} validCount={valid} samples={minCount:G3}..{maxCount:G3} sceneFar={sky} sceneFinite={finite} sceneDepth={minScene:G4}..{maxScene:G4} cloudDepthCount={cloud} cloudDepth={minCloudDepth:G4}..{maxCloudDepth:G4} alpha={minAlpha:F3}..{maxAlpha:F3} coverage={covered} opacityMax={maxOpacity:F3}";
            }
            void SaveOpacityMask(string name,bool flip)
            {
                var size=radiance.QaOpacitySize;
                if(size.x<1||size.y<1)return;
                string folder=Environment.GetEnvironmentVariable("SECTOR17_MOON_QA_OUTPUT")??Path.Combine(Application.temporaryCachePath,"PlayerCheck");
                Directory.CreateDirectory(folder);
                var mask=new Texture2D(size.x,size.y,TextureFormat.RGB24,false,true);
                try{
                    var pixels=new Color32[size.x*size.y];
                    for(int y=0;y<size.y;y++)for(int x=0;x<size.x;x++){
                        byte a=(byte)Mathf.Clamp(Mathf.RoundToInt(255f*radiance.QAOpacityAt(x,y,size.x,size.y,flip)),0,255);
                        pixels[y*size.x+x]=new Color32(a,a,a,255);
                    }
                    mask.SetPixels32(pixels);mask.Apply(false);File.WriteAllBytes(Path.Combine(folder,name+"-native-opacity.png"),mask.EncodeToPNG());
                }finally{Destroy(mask);}
            }
            try{
                if(stars!=null)stars.enabled=false;
                lunar.QAPulse(.34f);lunar.QALoop(.32f);lunar.QAOrbit(.06f);
                Vector2 selectedPriorOffset=Vector2.zero;
                foreach(int minute in new[]{720,19})
                {
                    bool night=minute==19;string label=night?"0019":"1200";
                    weatherOverride=-1;clock=ShiftLength*(minute/1440f);AimMoon();
                    yield return draw(4);
                    if(night){
                        yield return new WaitForSecondsRealtime(2.8f);yield return draw(4);
                        yield return new WaitForSecondsRealtime(4.3f);yield return draw(8);
                    }
                    Check(s17Lighting.PhysicalNightSkyActive&&!s17Lighting.DarkNightFallbackActive,
                        tag+label+" native physical sky active (not safety fallback)");
                    // Identify real energy pixels from their isolated actual draw, not from
                    // a potentially blue-cast RGB hue threshold or invented screen mask.
                    lunar.QASuppressEnergy(true);yield return NativeDraw(false,8,Vector2.zero);
                    var clearNoEnergy=capture("moon-cloud-front-"+label+"-clear-no-energy");
                    lunar.QASuppressEnergy(false);yield return NativeDraw(false,8,Vector2.zero);
                    var clear=capture("moon-cloud-front-"+label+"-clear");
                    var offsets=new[]{selectedPriorOffset,Vector2.zero,new Vector2(1800f,2300f),new Vector2(4200f,-1600f),new Vector2(-3100f,4900f),new Vector2(7200f,3600f)};
                    int stone=0,energy=0,changedStone=0,changedEnergy=0,attenuated=0;long sumEnergyClear=0,sumEnergyCloud=0;
                    long sumStoneClear=0,sumStoneCloud=0;
                    int attempt=0,clearEnergyPixels=0;
                    for(int y=0;y<height;y+=2)for(int x=0;x<width;x+=2){
                        float dx=(x-width*.5f)/radius,dy=(y-height*.5f)/radius;
                        if(dx*dx+dy*dy<3.1f&&EnergySignal(clear[y*width+x],clearNoEnergy[y*width+x])>=6)clearEnergyPixels++;
                    }
                    Check(clearEnergyPixels>12,tag+label+" actual independent clear energy witness pixels="+clearEnergyPixels);
                    float selectedOpacity=0;bool overlap=false;
                    var nativeUsed=new System.Collections.Generic.HashSet<Vector2>();
                    foreach(var offset in offsets)
                    {
                        if(!nativeUsed.Add(offset))continue;
                        attempt++;radiance.QACancelCloudOpacity();
                        yield return NativeDraw(true,12,offset);
                        int requestFrame=Time.frameCount;
                        radiance.QARequestCloudOpacity();
                        yield return NativeDraw(true,1,offset);
                        string name="moon-cloud-front-"+label+"-bank-"+attempt;
                        var covered=capture(name+"-actual");
                        float until=Time.realtimeSinceStartup+2f;
                        while(!radiance.QaOpacityReady&&radiance.QaOpacityError==null&&Time.realtimeSinceStartup<until)yield return null;
                        if(!radiance.QaOpacityReady){
                            Debug.Log(tag+"readback unavailable "+radiance.QaOpacityError+" "+radiance.LastReason+" "+radiance.LastHistory);
                            break;
                        }
                        float flipScore=SkyOrientation(true),rawScore=SkyOrientation(false);
                        bool flip=flipScore>rawScore;
                        bool fresh=radiance.QaOpacityFrame>=requestFrame&&radiance.QaOpacityFrame<=Time.frameCount;
                        SaveOpacityMask(name,flip);
                        Debug.Log(tag+label+" bank="+attempt+" worldNoiseOffset="+offset+" history="+radiance.LastHistory+
                            " viewport="+radiance.QaOpacitySize+" request="+requestFrame+" capture="+radiance.QaOpacityFrame+
                            " orientation raw="+rawScore.ToString("F3")+" flipped="+flipScore.ToString("F3")+" chosenFlip="+flip+" fresh="+fresh);
                        Debug.Log(tag+label+" bank="+attempt+" raw whole "+MaskStats(false,false)+" center "+MaskStats(false,true));
                        Debug.Log(tag+label+" bank="+attempt+" flipped whole "+MaskStats(true,false)+" center "+MaskStats(true,true));
                        stone=energy=changedStone=changedEnergy=attenuated=0;sumEnergyClear=sumEnergyCloud=sumStoneClear=sumStoneCloud=0;selectedOpacity=0;
                        if(!fresh||Mathf.Max(flipScore,rawScore)<.12f)continue;
                        for(int y=0;y<height;y+=2)for(int x=0;x<width;x+=2){
                            float dx=(x-width*.5f)/radius,dy=(y-height*.5f)/radius,rr=dx*dx+dy*dy;
                            if(rr>3.1f)continue;
                            float opacity=radiance.QAOpacityAt(x,y,width,height,flip);
                            if(opacity<.12f)continue;
                            var a=clear[y*width+x];var b=covered[y*width+x];
                            int l0=(54*a.r+183*a.g+19*a.b)>>8,l1=(54*b.r+183*b.g+19*b.b)>>8;
                            int dist=Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);
                            int e=EnergySignal(a,clearNoEnergy[y*width+x]);
                            if(e>=6){energy++;sumEnergyClear+=e;if(dist>12)changedEnergy++;}
                            else if(rr<.66f&&Mathf.Abs(dx)>.10f&&Mathf.Abs(dy)>.10f&&l0>16){stone++;sumStoneClear+=l0;sumStoneCloud+=l1;if(dist>12)changedStone++;}
                            selectedOpacity=Mathf.Max(selectedOpacity,opacity);
                        }
                        Debug.Log(tag+label+" bank="+attempt+" stone="+stone+" energy="+energy+" stoneChanged="+changedStone+" energyChanged="+changedEnergy+" opacityMax="+selectedOpacity.ToString("F3"));
                        overlap=stone>200&&energy>12;
                        if(overlap){
                            capture("moon-cloud-front-"+label+"-native-cloud");
                            selectedPriorOffset=offset;
                            lunar.QASuppressEnergy(true);yield return NativeDraw(true,8,offset);
                            var coveredNoEnergy=capture("moon-cloud-front-"+label+"-native-cloud-no-energy");
                            lunar.QASuppressEnergy(false);
                            for(int y=0;y<height;y+=2)for(int x=0;x<width;x+=2){
                                float dx=(x-width*.5f)/radius,dy=(y-height*.5f)/radius;
                                if(dx*dx+dy*dy>3.1f||radiance.QAOpacityAt(x,y,width,height,flip)<.12f)continue;
                                int e=EnergySignal(clear[y*width+x],clearNoEnergy[y*width+x]);if(e<6)continue;
                                int ec=EnergySignal(covered[y*width+x],coveredNoEnergy[y*width+x]);
                                sumEnergyCloud+=ec;if(ec+1<e)attenuated++;
                            }
                            break;
                        }
                    }
                    float energyTransmission=(float)sumEnergyCloud/Math.Max(1L,sumEnergyClear);
                    Check(overlap&&radiance.QaOpacityReady&&selectedOpacity>.12f,
                        tag+label+" measured cloud opacity overlaps actual rock and energy; stone="+stone+" energy="+energy);
                    Check(overlap&&changedStone>stone*.12f&&changedEnergy>energy*.18f&&energyTransmission<.98f&&attenuated>0,
                        tag+label+" real cloud front changes rock AND attenuates independently measured additive energy; stone="+changedStone+"/"+stone+
                        " energy="+changedEnergy+"/"+energy+" native energy transmission="+energyTransmission.ToString("F3")+" attenuated="+attenuated+
                        " rock luma="+(float)sumStoneClear/Math.Max(stone,1)+"->"+(float)sumStoneCloud/Math.Max(stone,1));
                    Check(night?(radiance.LastDrawCount==1&&radiance.Ready):(radiance.LastDrawCount==0),
                        tag+label+" nocturnal cloud-only scattering pass appropriate for time");
                    radiance.QACancelCloudOpacity();
                    clouds.enable.Override(true);clouds.cloudOffset.Override(priorOffset);clouds.shapeOffset.Override(priorShapeOffset);UpdateAmbience();
                }
            }finally{
                radiance.QACancelCloudOpacity();lunar.QASuppressEnergy(false);lunar.QAPulse(-1f);lunar.QALoop(-1f);lunar.QAOrbit(-1f);
                if(stars!=null)stars.enabled=priorStars;
                clouds.cloudOffset.Override(priorOffset);clouds.shapeOffset.Override(priorShapeOffset);clouds.erosionFactor.Override(priorErosion);
                clouds.cloudMapSpeedMultiplier.Override(priorMapSpeed);clouds.shapeSpeedMultiplier.Override(priorShapeSpeed);clouds.erosionSpeedMultiplier.Override(priorErosionSpeed);
                clouds.verticalShapeWindSpeed.Override(priorVShape);clouds.verticalErosionWindSpeed.Override(priorVErosion);
                clouds.densityMultiplier.Override(priorDensity);clouds.shapeFactor.Override(priorShape);clouds.enable.Override(priorCloud);
                weatherOverride=priorWeather;clock=priorClock;yaw=priorYaw;pitch=priorPitch;
                pawn.rotation=Quaternion.Euler(0,yaw,0);eye.transform.localRotation=Quaternion.Euler(pitch,0,0);UpdateAmbience();
            }
        }
    }
}
