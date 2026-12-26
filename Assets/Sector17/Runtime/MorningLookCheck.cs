using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Opt-in check on the real exterior game camera. No game save or global settings persist.
        IEnumerator VerifyMorningLook()
        {
            if (!SaveDisk.TestMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
            { Check(false, "Morning look requires the standalone windowed GPU player"); yield break; }
            var directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Morning-check");
            Directory.CreateDirectory(directory);
            bool baseline = Array.IndexOf(Environment.GetCommandLineArgs(), "-sector17-morning-baseline") >= 0;
            int cap = Application.targetFrameRate, vsync = QualitySettings.vSyncCount, oldWeather = weatherOverride;
            float oldClock = clock;
            bool oldEdgeAA=monitor.EdgeAA;
            try
            {
                Screen.SetResolution(1280,720,FullScreenMode.Windowed);
                Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
                weatherOverride = 1; Open(null); SelectBelt(BeltCount - 1);
                // This preset check requires TAA; use the actual in-game setting, not
                // whatever preference was written by an earlier isolated QA run.
                monitor.EdgeAA=true;
                Vector3 p = world.Base;
                world.LoadAround(p,true); Physics.SyncTransforms();
                Teleport(p,0); pitch=2; eye.transform.localRotation=Quaternion.Euler(2,0,0);
                noticeUntil=0; clock=ShiftLength*(434.25f/1440f); UpdateAmbience(); PoseHeldHand(0);
                // Let streaming, TAA, sky and GPU pipeline settle. Keep actual gameplay sim active.
                for(int i=0;i<100;i++){ clock=ShiftLength*(434.25f/1440f); yield return null; }
                var steps=new float[600]; var watch=System.Diagnostics.Stopwatch.StartNew();
                for(int i=0;i<steps.Length;i++)
                {
                    clock=ShiftLength*(434.25f/1440f);
                    double t=watch.Elapsed.TotalMilliseconds; yield return null;
                    steps[i]=(float)(watch.Elapsed.TotalMilliseconds-t);
                }
                Array.Sort(steps);
                Debug.LogFormat("MORNING_PERF GPU={0} graphics={1} size={2}x{3} quality={4} vsync={5} cap={6} n={7} medianMs={8:F3} p95Ms={9:F3} meanMs={10:F3}",
                    SystemInfo.graphicsDeviceName,SystemInfo.graphicsDeviceType,Screen.width,Screen.height,
                    QualitySettings.names[QualitySettings.GetQualityLevel()],QualitySettings.vSyncCount,Application.targetFrameRate,steps.Length,steps[300],steps[569],steps.Average());
                // Fixed reference transform for comparable pixels, without modifying ordinary gameplay.
                captureWeaponPose=true; Teleport(p,0);pitch=2;eye.transform.localRotation=Quaternion.Euler(2,0,0);
                clock=ShiftLength*(434.25f/1440f);eye.transform.localPosition=Vector3.up*1.58f;UpdateAmbience();PoseHeldHand(0);
                for(int i=0;i<32;i++)yield return null;
                yield return new WaitForEndOfFrame();
                var shot=HeroReadScreen();
                try
                {
                    File.WriteAllBytes(Path.Combine(directory,"Site17-0714.png"),shot.EncodeToPNG());
                    var px=shot.GetPixels32();var lum=px.Where((_,i)=>i%199==0).Select(c=>(54*c.r+183*c.g+19*c.b)>>8).OrderBy(n=>n).ToArray();
                    Check(shot.width==1280 && shot.height==720 && lum[lum.Length*9/10]-lum[lum.Length/10]>18,
                        "Morning look: actual window frame has contrast and the expected dimensions");
                    if(!baseline)
                    {
                        int magenta=0;for(int i=0;i<px.Length;i+=13){var c=px[i];if(c.r>145 && c.b>135 && c.g<30 && c.r>c.g*3)magenta++;}
                        Check(magenta < px.Length/13000,"Morning look: no error-magenta renders in the actual frame");
                        Check(lum[lum.Length/10]>=4 && lum[lum.Length/2]>=33 && lum[lum.Length*9/10]>=85,
                            "Morning look: shadowed entrance and foreground remain legible");
                    }
                    Debug.LogFormat("MORNING_FRAME seed={0} minutes=434 camera={1} direction={2} rgbL10/50/90={3}/{4}/{5}",
                        state.seed,eye.transform.position.ToString("F3"),eye.transform.forward.ToString("F3"),lum[lum.Length/10],lum[lum.Length/2],lum[lum.Length*9/10]);
                }finally{Destroy(shot);}
                var hd=eye.GetComponent<HDAdditionalCameraData>();
                Check(hd && GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset && QualitySettings.activeColorSpace==ColorSpace.Linear,
                    "Morning look: live HDRP Linear camera");
                if(!baseline)
                {
                    // The saved editor preview must not create another set of world lights or
                    // volumes in the shipped procedural Expedition. Include inactive preview rigs.
                    Check(FindObjectsByType<GraphicsMorningRig>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length==0,
                        "Morning look: editor-only scene preview stripped from the player");
                    var worldVolumes=FindObjectsByType<Volume>(FindObjectsSortMode.None)
                        .Where(v=>v.isActiveAndEnabled && v.isGlobal && v.gameObject.layer==29 && v.weight>0f).ToArray();
                    var worldArt=WorldLookReference.Load();
                    Check(worldArt && worldVolumes.Count(v=>v.sharedProfile==worldArt && Mathf.Approximately(v.priority,44f))==1 &&
                        worldVolumes.Count(v=>v.sharedProfile && Mathf.Approximately(v.priority,45f))==1 && worldVolumes.Length==2,
                        "Morning look: exactly one live world art volume and one live weather volume");
                    // Evaluate the eye's own layer mask, not the last off-screen studio/render request.
                    var vm=VolumeManager.instance;var vs=vm.CreateStack();
                    try
                    {
                        vm.Update(vs,eye.transform,hd.volumeLayerMask);
                        var tone=vs.GetComponent<Tonemapping>();var grade=vs.GetComponent<ColorAdjustments>();var bloom=vs.GetComponent<Bloom>();
                        var vig=vs.GetComponent<Vignette>();var fog=vs.GetComponent<Fog>();var ao=vs.GetComponent<ScreenSpaceAmbientOcclusion>();
                        var shadows=vs.GetComponent<HDShadowSettings>();
                        Check(tone.mode.value==TonemappingMode.ACES,"Morning look: gameplay ACES");
                        Check(Mathf.Abs(grade.contrast.value-12f)<.5f && Mathf.Abs(grade.saturation.value+8f)<.5f,"Morning look: grade +12/-8");
                        Check(Mathf.Abs(bloom.threshold.value-1.1f)<.05f && Mathf.Abs(bloom.intensity.value-.15f)<.025f &&
                            Mathf.Abs(vig.intensity.value-.22f)<.025f,"Morning look: gentle bloom and vignette");
                        Check(ao.intensity.value>0 && shadows.cascadeShadowSplitCount.value==4 && hd.antialiasing==HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing,
                            "Morning look: SSAO, four cascades, TAA");
                        monitor.EdgeAA=false;
                        Check(hd.antialiasing==HDAdditionalCameraData.AntialiasingMode.None,"Morning look: saved AA-off behavior respected");
                        monitor.EdgeAA=true;
                        Check(hd.antialiasing==HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing,"Morning look: AA-on restores TAA");
                        Check(fog.enabled.value && RenderSettings.sun && RenderSettings.sun.enabled,"Morning look: exterior sun and HDRP fog");
                        var sun=RenderSettings.sun;
                        Check(sun && Mathf.Abs(Mathf.DeltaAngle(sun.transform.eulerAngles.x,14f)) < 1f &&
                            sun.lightUnit==LightUnit.Lux && Mathf.Abs(sun.intensity-90000f) < 800f,"Morning look: 07:14 low physical sun angle and illuminance");
                        Check(vs.GetComponent<ScreenSpaceReflection>().enabled.value && fog.enableVolumetricFog.value &&
                            vs.GetComponent<ContactShadows>().enable.value && sun.shadows==LightShadows.Soft,
                            "Morning look: reflections, volumetric fog, soft and contact shadows");
                        var amb=vs.GetComponent<IndirectLightingController>();
                        Check(Mathf.Abs(amb.indirectDiffuseLightingMultiplier.value-.65f)<.06f &&
                            Mathf.Abs(fog.meanFreePath.value-130f)<12f,"Morning look: controlled ambient bounce and aerial depth");
                    }finally{vm.DestroyStack(vs);}
                }
            }
            finally
            {
                captureWeaponPose=false;clock=oldClock;weatherOverride=oldWeather;
                monitor.EdgeAA=oldEdgeAA;
                QualitySettings.vSyncCount=vsync;Application.targetFrameRate=cap;
            }
        }
    }
}
