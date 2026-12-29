# CPU test invokes the exact production cloud-only helper. No Unity, GPU or network.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$runtime=Join-Path $root 'Assets/Sector17/Runtime'
$source=[IO.File]::ReadAllText((Join-Path $runtime 'NightCloudReadability.cs'))
$harness=@'
namespace Sector17
{
    public static class NightCloudReadabilityOracle
    {
        static int checks;
        static void Check(bool yes,string message){checks++;if(!yes)throw new System.Exception(message);}
        public static string Run()
        {
            // Exact day + shallow twilight, all weather weights and every legal baseline.
            for(int d=0;d<=94;d++)
            for(int weather=0;weather<=20;weather++)
            for(int baseline=0;baseline<=20;baseline++)
            {
                float old=baseline/20f;
                float w=NightCloudReadability.Weight(true,true,d/100f,20);
                Check(w==0&&NightCloudReadability.Ambient(old,w,weather/20f)==old,"day/early dusk exact");
            }
            // All unsafe conditions remain precisely unchanged even at full darkness.
            for(int i=0;i<256;i++)
            {
                float old=i/255f;
                foreach(float w in new[]{NightCloudReadability.Weight(false,true,1,100),
                    NightCloudReadability.Weight(true,false,1,100),NightCloudReadability.Weight(true,true,1,0),
                    NightCloudReadability.Weight(true,true,1,-2.5f)})
                    Check(w==0&&NightCloudReadability.Ambient(old,w,0)==old,"interior, fallback and stale-probe gates");
            }
            float prior=0;
            for(int i=0;i<=1500;i++)
            {
                float w=NightCloudReadability.Weight(true,true,1,i*.001f);
                Check(w>=prior&&w>=0&&w<=1&&w-prior<.002f,"bounded smooth 1.5s settle fade");prior=w;
            }
            Check(prior>.999f,"full darkness settled");
            float max=0,min=1;
            for(int d=94;d<=100;d++)
            for(int w=0;w<=100;w++)
            {
                float f=NightCloudReadability.Weight(true,true,d/100f,10);
                float gain=NightCloudReadability.Ambient(0,f,w/100f);
                Check(gain>=0&&gain<=NightCloudReadability.CloudierProbe+.00001f,"no boosted or overflowing night radiance");
                if(d==100){min=System.Math.Min(min,gain);max=System.Math.Max(max,gain);}
            }
            Check(System.Math.Abs(min-.28f)<.00001f&&System.Math.Abs(max-.36f)<.00001f,
                "night ambient bounded to authored 28-36 percent");
            Check(NightCloudReadability.TintRed<=.10f&&NightCloudReadability.TintGreen<=.045f,"subtle cool scattering tint");
            return "NIGHT_CLOUD_READABILITY_PASS assertions="+checks+" day=bit-exact nightProbe="+min+".."+max;
        }
    }
}
'@
if(-not ('Sector17.NightCloudReadabilityOracle' -as [type])){Add-Type -TypeDefinition ($source+"`n"+$harness)}
[Sector17.NightCloudReadabilityOracle]::Run()
$game=[IO.File]::ReadAllText((Join-Path $runtime 'HdrpWorldLighting.cs'))
$protected=@(
 'clouds.enable.Override(field&&!sealedSky&&!nightSkyFallback);',
 'clouds.densityMultiplier.Override(Mathf.Lerp(.72f,.24f,cloudClear));',
 'clouds.shapeFactor.Override(Mathf.Lerp(.84f,.90f,cloudClear));',
 'clouds.sunLightDimmer.Override(Mathf.Lerp(1f,.30f,darkness)*Mathf.Lerp(1f,.65f,duskGrade));',
 'clouds.shadowOpacity.Override(Mathf.Lerp(.42f,.08f,skyGate));',
 'sky.atmosphericScattering.Override(!nightSkyFallback);',
 '!clouds.enable.value&&!sky.atmosphericScattering.value;',
 'float oldCloudProbe=field?indirectSafe:1f;',
 'field&&!indoor&&!sealedSky&&fullVaultShadow<=0f',
 'clouds.enable.value&&!nightSkyFallback,darkness,',
 'Time.unscaledTime-Mathf.Max(nightCloudProbeReadyAt,skyReadyAt)',
 'Color.Lerp(originalCloudScatteringTint,coolCloudTint,CurrentNightCloudWeight):originalCloudScatteringTint',
 'fog.globalLightProbeDimmer.Override(Mathf.Lerp(1f,indirectSafe,outdoorFogProtection));',
 'ambient.reflectionProbeIntensityMultiplier.Override(field?indirectSafe*vaultOpticalGain*metroProbeGate:1f);'
)
foreach($s in $protected){if(!$game.Contains($s)){throw "Protected native cloud/fog/lighting source changed: $s"}}
'NIGHT_CLOUD_NATIVE_SAFETY_SOURCE_PASS'
