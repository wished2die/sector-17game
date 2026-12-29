using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Called from the existing real-camera disposable-world witness. No synthetic sky,
        // new player launch, scene-wide post effect, or changed production exposure.
        IEnumerator VerifyNightClouds(Func<int,IEnumerator> draw,Func<string,Color32[]> capture,int width,int height)
        {
            const string tag="Night clouds: ";
            if(!SaveDisk.TestMode||s17Lighting==null)yield break;
            float priorClock=clock,priorYaw=yaw,priorPitch=pitch;
            int priorWeather=weatherOverride;
            bool priorDisable=s17Lighting.QaDisableNightCloudEnhancement;
            var stars=s17Lighting.SectorStars;bool priorStars=stars!=null&&stars.enabled;
            try
            {
                // Both witness frames look South, safely away from the giant East anomaly.
                yaw=180f;pitch=-18f;pawn.rotation=Quaternion.Euler(0,yaw,0);
                eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                weatherOverride=-1;clock=ShiftLength*.5f;
                s17Lighting.QaDisableNightCloudEnhancement=true;UpdateAmbience();
                float dayProbe=s17Lighting.CurrentCloudAmbientProbeDimmer,dayEV=s17Lighting.CurrentExposureEV;
                var dayTint=s17Lighting.CurrentCloudScatteringTint;
                s17Lighting.QaDisableNightCloudEnhancement=false;UpdateAmbience();
                Check(s17Lighting.CurrentNightCloudWeight==0f&&dayProbe==s17Lighting.CurrentCloudAmbientProbeDimmer&&
                      dayTint==s17Lighting.CurrentCloudScatteringTint&&dayEV==s17Lighting.CurrentExposureEV,
                    tag+"exact daytime cloud probe/tint/exposure with feature off/on");

                // Isolate actual cloud shape/radiance from even tiny star temporal
                // shimmer. Restore stars for the separate combined witness.
                if(stars!=null)stars.enabled=false;
                clock=ShiftLength*(19f/1440f);
                s17Lighting.QaDisableNightCloudEnhancement=true;
                yield return draw(3);yield return new WaitForSecondsRealtime(2.8f);yield return draw(4);
                yield return new WaitForSecondsRealtime(4.3f);yield return draw(8);
                Check(s17Lighting.PhysicalNightSkyActive&&!s17Lighting.DarkNightFallbackActive&&
                      s17Lighting.CurrentNightCloudWeight==0f&&s17Lighting.CurrentCloudAmbientProbeDimmer<.0001f,
                    tag+"actual protected 0.105 cloud volume at 00:19 with enhancement disabled");
                var original=capture("night-clouds-0019-original");
                float ev=s17Lighting.CurrentExposureEV,path=s17Lighting.CurrentFogMeanFreePath,
                    fogProbe=s17Lighting.CurrentFogAmbientProbeDimmer,refProbe=s17Lighting.CurrentReflectionProbe,
                    indirect=s17Lighting.CurrentIndirectDiffuse,solar=sun.intensity;
                s17Lighting.QaDisableNightCloudEnhancement=false;
                yield return draw(3);
                yield return new WaitForSecondsRealtime(1.25f);yield return draw(12);
                var revised=capture("night-clouds-0019-visible");
                Check(s17Lighting.PhysicalNightSkyActive&&s17Lighting.CurrentNightCloudWeight>.98f&&
                      s17Lighting.CurrentCloudAmbientProbeDimmer>=.27f&&s17Lighting.CurrentCloudAmbientProbeDimmer<=.361f,
                    tag+"actual native cloud-only restrained probe gain="+s17Lighting.CurrentCloudAmbientProbeDimmer);
                var cloudPass=s17Lighting.NightCloudRadiance;
                Check(cloudPass!=null&&cloudPass.Ready&&cloudPass.LastDrawCount==1&&cloudPass.DrawnFrames>0,
                    tag+"actual current native HDRP cloud history radiance pass rendered; "+(cloudPass!=null?cloudPass.LastReason+" "+cloudPass.LastHistory:"no pass"));
                Check(ev==s17Lighting.CurrentExposureEV&&path==s17Lighting.CurrentFogMeanFreePath&&fogProbe==s17Lighting.CurrentFogAmbientProbeDimmer&&
                      refProbe==s17Lighting.CurrentReflectionProbe&&indirect==s17Lighting.CurrentIndirectDiffuse&&solar==sun.intensity&&s17Lighting.CurrentLunarLux==0f,
                    tag+"world irradiance, fog, probe intensity, and fixed camera EV unchanged");
                int sky=0,brighter=0,clipped=0,ground=0,groundChanged=0;long sum=0;
                for(int y=0;y<height;y+=2)for(int x=0;x<width;x+=2)
                {
                    var a=original[y*width+x];var b=revised[y*width+x];
                    int l0=(54*a.r+183*a.g+19*a.b)>>8,l1=(54*b.r+183*b.g+19*b.b)>>8;
                    if(y>height*.50f){sky++;sum+=l1-l0;if(l1>=l0+2)brighter++;if(b.r>=247&&b.g>=247&&b.b>=247)clipped++;}
                    if(y<height*.12f){ground++;if(Math.Abs(l1-l0)>8)groundChanged++;}
                }
                float gain=(float)sum/Mathf.Max(1,sky);
                Debug.Log(tag+"actual sky luminance mean delta="+gain.ToString("F3")+" brighter="+brighter+"/"+sky+" clipped="+clipped+" groundChanges="+groundChanged+"/"+ground);
                Check(sky>1000&&brighter>60&&gain>.02f&&gain<8f&&clipped<sky*.005f&&groundChanged<ground*.06f,
                    tag+"actual HDRP night cloud detail modestly brighter, no broad white sky or foreground wash");
                if(stars!=null)stars.enabled=priorStars;
                yield return draw(4);capture("night-clouds-0019-with-stars");
                // Do not re-open the old dense-overcast/midnight stale-radiance failure.
                weatherOverride=0;clock=ShiftLength*(20f/1440f);yield return draw(3);
                capture("night-clouds-dense-safe-fallback");
                Check(s17Lighting.DarkNightFallbackActive&&(cloudPass==null||cloudPass.LastDrawCount==0)&&s17Lighting.CurrentNightCloudWeight==0f&&
                      s17Lighting.CurrentCloudAmbientProbeDimmer<.0001f,
                    tag+"dense cloud fallback still protected, zero added radiance");
                weatherOverride=-1;clock=ShiftLength*(1439f/1440f);yield return draw(2);
                float e2359=s17Lighting.CurrentExposureEV;
                clock=0;yield return draw(2);
                Check(Mathf.Abs(s17Lighting.CurrentExposureEV-e2359)<.05f&&s17Lighting.CurrentLunarLux==0f&&s17Lighting.CurrentNightCloudWeight==0f,
                    tag+"23:59->00 after cloud/weather cut retains existing safe gate and exposure");
                clock=ShiftLength*(7f/24f);yield return draw(3);
                Check(s17Lighting.CurrentNightCloudWeight==0f&&s17Lighting.PhysicalNightSkyActive&&sun.intensity>0f,
                    tag+"early morning restores exact original native clouds");
            }
            finally
            {
                s17Lighting.QaDisableNightCloudEnhancement=priorDisable; if(stars!=null)stars.enabled=priorStars;
                weatherOverride=priorWeather;clock=priorClock;yaw=priorYaw;pitch=priorPitch;
                pawn.rotation=Quaternion.Euler(0,yaw,0);eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                UpdateAmbience();
            }
        }
    }
}
