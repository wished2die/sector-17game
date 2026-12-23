using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    // One instance per real Expedition camera; no pre-authored showcase scene or editor-only code.
    internal sealed class HdrpWorldLighting : MonoBehaviour
    {
        const int WorldVolumeLayer = 29;
        const uint HandMask = 1u << 7;
        VolumeProfile p;
        Volume volume;
        HDAdditionalCameraData view;
        Light key, heldFill, roomBounce;
        HDAdditionalLightData hdSun;
        VisualEnvironment env;
        PhysicallyBasedSky sky;
        GradientSky roomAmbient;
        GlobalIllumination gi;
        ScreenSpaceReflection ssr;
        ScreenSpaceAmbientOcclusion ao;
        VolumetricClouds clouds;
        Exposure exposure;
        Fog fog;
        IndirectLightingController ambient;
        HDAdditionalReflectionData probe;
        int cellX=int.MinValue, cellZ=int.MinValue, phase=-1;
        float refreshAfter;
        bool inField;
        internal float ClearWeather => clouds == null ? 0f : Mathf.InverseLerp(.72f,.24f,clouds.densityMultiplier.value);
        internal bool HasPhysicalSky => sky!=null && sky.active && env!=null && exposure!=null;
        internal static float Candela(float originalStrength) => Mathf.Max(0, originalStrength) * 245f;

        internal static HDAdditionalLightData InitPunctual(Light l)
        {
            var hd=l.GetComponent<HDAdditionalLightData>() ?? l.gameObject.AddComponent<HDAdditionalLightData>();
            l.lightUnit=LightUnit.Candela;
            return hd;
        }

        internal static void MarkHeld(Renderer renderer) => renderer.renderingLayerMask |= HandMask;

        internal void Init(Camera camera, Light sun, Light fill, Transform arms)
        {
            gameObject.layer=WorldVolumeLayer;
            camera.allowHDR=true;
            view=camera.GetComponent<HDAdditionalCameraData>() ?? camera.gameObject.AddComponent<HDAdditionalCameraData>();
            view.volumeLayerMask = view.volumeLayerMask | (1 << WorldVolumeLayer);
            view.volumeAnchorOverride=camera.transform;
            // MonitorEffect is the sole owner of the saved AA toggle, including its initial state.
            view.dithering=false;
            key=sun;
            hdSun=key.GetComponent<HDAdditionalLightData>() ?? key.gameObject.AddComponent<HDAdditionalLightData>();
            key.lightUnit=LightUnit.Lux; key.color=Color.white; key.useColorTemperature=true;
            key.shadows=LightShadows.Soft; hdSun.angularDiameter=.8f; hdSun.lightAngle=.8f;
            hdSun.interactsWithSky=true; hdSun.SetShadowDimmer(.89f,.88f);
            hdSun.shadowUpdateMode=ShadowUpdateMode.EveryFrame; // Same transform drives the disc and cascades.
            hdSun.useContactShadow.useOverride=true; hdSun.useContactShadow.@override=true;
            hdSun.SetShadowResolutionOverride(false); hdSun.SetShadowResolutionLevel(3);
            RenderSettings.sun=key;
            // Low diffuse-only ceiling/wall bounce for procedural, unbaked powered interiors.
            // No cast shadows, specular hot spot, fog illumination or second solar disc.
            var bounceObject = new GameObject("Indirect local fixture bounce");
            bounceObject.transform.SetParent(transform,false);
            roomBounce=bounceObject.AddComponent<Light>(); roomBounce.type=LightType.Directional;
            var bounceData=bounceObject.GetComponent<HDAdditionalLightData>()??bounceObject.AddComponent<HDAdditionalLightData>();
            roomBounce.lightUnit=LightUnit.Lux;roomBounce.color=Color.white;roomBounce.useColorTemperature=true;roomBounce.colorTemperature=6500;
            roomBounce.intensity=33f;roomBounce.shadows=LightShadows.None;roomBounce.transform.rotation=Quaternion.Euler(43f,28f,0f);
            bounceData.interactsWithSky=false;bounceData.affectSpecular=false;bounceData.volumetricDimmer=0;roomBounce.enabled=false;
            heldFill=fill;
            var handLight=InitPunctual(fill);
            handLight.SetLightLayer((UnityEngine.Rendering.HighDefinition.RenderingLayerMask)HandMask,(UnityEngine.Rendering.HighDefinition.RenderingLayerMask)HandMask);
            handLight.volumetricDimmer=0;
            foreach(var r in arms.GetComponentsInChildren<Renderer>(true)) MarkHeld(r);

            // Art-directable, immutable shared profile. Weather is evaluated above it on the
            // same private world layer; neither the inventory nor the portrait studio sees it.
            var artProfile=WorldLookReference.Load();
            if(artProfile==null) Debug.LogError("Sector 17 world look profile is missing.");
            var artHost=new GameObject("Sector 17 | field color and contact shadows");
            artHost.layer=WorldVolumeLayer; artHost.transform.SetParent(transform,false);
            var artVolume=artHost.AddComponent<Volume>();
            artVolume.isGlobal=true; artVolume.priority=44; artVolume.weight=1; artVolume.sharedProfile=artProfile;
            volume=gameObject.AddComponent<Volume>(); volume.isGlobal=true;volume.priority=45;volume.weight=1;
            p=ScriptableObject.CreateInstance<VolumeProfile>(); p.name="Sector 17 runtime weather"; volume.sharedProfile=p;
            env=p.Add<VisualEnvironment>(); env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            env.windSpeed.Override(13f); env.windOrientation.Override(246f);
            sky=p.Add<PhysicallyBasedSky>(); sky.type.Override(PhysicallyBasedSkyModel.EarthAdvanced);
            sky.atmosphericScattering.Override(true);
            // Bound indirect sky cubemap rebuilds. The visible sky and directional shadows still move each frame.
            sky.updateMode.Override(EnvironmentUpdateMode.Realtime); sky.updatePeriod.Override(1f);
            sky.groundTint.Override(new Color(.15f,.15f,.145f));
            // A dim diffuse hemisphere, not a visible exterior sky: the interior camera still clears to Color.
            roomAmbient=p.Add<GradientSky>();roomAmbient.updateMode.Override(EnvironmentUpdateMode.OnChanged);
            roomAmbient.top.Override(new Color(.48f,.52f,.56f));roomAmbient.middle.Override(new Color(.28f,.30f,.32f));
            roomAmbient.bottom.Override(new Color(.15f,.14f,.135f));roomAmbient.skyIntensityMode.Override(SkyIntensityMode.Exposure);
            clouds=p.Add<VolumetricClouds>(true);
            clouds.enable.Override(true); clouds.cloudControl.Override(VolumetricClouds.CloudControl.Simple);
            clouds.cloudSimpleMode.Override(VolumetricClouds.CloudSimpleMode.Performance);
            clouds.cloudPreset=VolumetricClouds.CloudPresets.Cloudy;
            clouds.cloudPreset=VolumetricClouds.CloudPresets.Custom;
            clouds.shadows.Override(true);clouds.shadowDistance.Override(1800f);clouds.shadowOpacity.Override(.42f);
            fog=p.Add<Fog>(); fog.enabled.Override(true); fog.enableVolumetricFog.Override(true);
            fog.baseHeight.Override(-8f);fog.maximumHeight.Override(175f);fog.depthExtent.Override(250f);
            fog.quality.Override(1);fog.anisotropy.Override(.30f);
            // Only enclosed rooms need a local override of the asset-authored exterior occlusion.
            ao=p.Add<ScreenSpaceAmbientOcclusion>(); ao.intensity.value=.24f;
            gi=p.Add<GlobalIllumination>();gi.enable.Override(true);gi.tracing.Override(RayCastingMode.RayMarching);
            ssr=p.Add<ScreenSpaceReflection>();ssr.enabled.Override(true);ssr.enabledTransparent.Override(true);ssr.tracing.Override(RayCastingMode.RayMarching);
            ambient=p.Add<IndirectLightingController>();
            exposure=p.Add<Exposure>();exposure.mode.Override(ExposureMode.Fixed);
            // The profile, not code, owns ACES, grade, bloom, vignette and the clean-image overrides.

            // Camera-local world capture; updated on a coarse grid, not every frame or for every prop.
            var g=new GameObject("Sector 17 local reflections"); g.transform.SetParent(transform,false);
            var rp=g.AddComponent<ReflectionProbe>();rp.mode=ReflectionProbeMode.Realtime;
            rp.size=new Vector3(200,100,200);rp.nearClipPlane=.4f;rp.farClipPlane=260f;rp.hdr=true;
            rp.cullingMask=~((1<<11)|(1<<28)|(1<<30)); // exclude hands, studios and portraits
            probe=g.GetComponent<HDAdditionalReflectionData>()??g.AddComponent<HDAdditionalReflectionData>();
            probe.mode=ProbeSettings.Mode.Realtime;probe.realtimeMode=ProbeSettings.RealtimeMode.OnDemand;
            probe.timeSlicing=true;probe.influenceVolume.boxSize=rp.size;
            probe.influenceVolume.boxBlendDistancePositive=probe.influenceVolume.boxBlendDistanceNegative=Vector3.one*12f;
            probe.settingsRaw.cameraSettings.volumes.layerMask=view.volumeLayerMask;
            probe.settingsRaw.cameraSettings.culling.cullingMask=rp.cullingMask;
            probe.settingsRaw.proxySettings.useInfluenceVolumeAsProxyVolume=false;
        }

        internal void Seed(int seed)
        {
            clouds.cloudOffset.Override(new Vector2((seed&255)*.031f, ((seed>>8)&255)*.027f));
            clouds.shapeOffset.Override(new Vector3((seed&255)*.13f,0,((seed>>8)&255)*.11f));
        }

        internal void Title() => Apply(false,true,false,false,false,false,0,0,0,0,92);
        internal void Apply(bool field,bool indoor,bool isStore,bool powerless,bool nightVision,bool storeNight,
            float t,float day,float dusk,float clear,float far)
        {
            // Preview only changes the local lighting evaluation, never the game/save/network clock.
            if(field && RustMorningLight.Preview){t=RustMorningLight.DayFraction;day=1f;dusk=0f;clear=1f;}
            float morning=field?RustMorningLight.Weight(t):0f;
            key.enabled=field;
            view.clearColorMode=field?HDAdditionalCameraData.ClearColorMode.Sky:HDAdditionalCameraData.ClearColorMode.Color;
            view.backgroundColorHDR=field?Color.black:new Color(.018f,.023f,.031f);
            bool workingRoom=!field&&!powerless&&!storeNight;
            env.skyType.Override(field?SkySettings.GetUniqueID(typeof(PhysicallyBasedSky)):SkySettings.GetUniqueID(typeof(GradientSky)));
            roomAmbient.exposure.Override(workingRoom?4.7f:-5f);
            if(!field){
                roomBounce.enabled=workingRoom;
                if(workingRoom){roomBounce.colorTemperature=6500f;roomBounce.intensity=33f;}
            }
            // Few lit pixels and teleports make screen-space hits unreliable underground. The local cube
            // and diffuse hemisphere remain available; field lighting retains SSR/SSGI exactly as before.
            gi.enable.Override(field);ssr.enabled.Override(field);ssr.enabledTransparent.Override(field);
            ao.intensity.overrideState=!field; ao.temporalAccumulation.Override(field);

            clouds.enable.Override(field);
            clouds.densityMultiplier.Override(Mathf.Lerp(.72f,.24f,clear));
            clouds.shapeFactor.Override(Mathf.Lerp(.84f,.90f,clear));
            fog.colorMode.Override(field?FogColorMode.SkyColor:FogColorMode.ConstantColor);
            fog.color.Override(new Color(.14f,.155f,.18f));
            fog.tint.Override(Color.Lerp(Color.white,RustMorningLight.HazeSkyTint,morning));
            float horizon=Mathf.Lerp(275f,Mathf.Clamp(far*1.1f,620f,950f),clear);
            fog.meanFreePath.Override(field?Mathf.Lerp(horizon,Mathf.Lerp(105f,RustMorningLight.FogMeanFreePath,clear),morning):(isStore?95f:150f));
            fog.maximumHeight.Override(Mathf.Lerp(175f,RustMorningLight.FogHeight,morning));
            fog.depthExtent.Override(field?Mathf.Lerp(250f,RustMorningLight.FogDepth,morning):78f);
            // RenderSettings.ambientIntensity does not drive HDRP's dynamic sky probe.
            ambient.indirectDiffuseLightingMultiplier.Override(field?Mathf.Lerp(1.23f,RustMorningLight.Ambient,morning):.96f);
            float ev;
            if(field)
            {
                Vector3 ray=RustMorningLight.SolarRay(t);
                key.transform.rotation=Quaternion.LookRotation(ray,Vector3.up);
                // Fade the direct source over its first four degrees above the horizon. Reuse the
                // shadowless diffuse bounce for night visibility; never fake a midnight sun.
                float visibility=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(-ray.y/.06975647f));
                float nocturnalFill=(1f-visibility)*.6f;
                roomBounce.enabled=nocturnalFill>.0001f;
                if(roomBounce.enabled){ roomBounce.intensity=nocturnalFill; roomBounce.colorTemperature=8500f; }
                float naturalKelvin=day<.035f?8500f:Mathf.Lerp(Mathf.Lerp(6500f,5850f,clear),4250f,Mathf.Clamp01(dusk));
                key.colorTemperature=Mathf.Lerp(naturalKelvin,6570f,morning);
                // One chromatic adjustment at golden hour, not a warm tint multiplied by another warm temperature.
                key.useColorTemperature=morning<.999f;
                key.color=Color.Lerp(Color.white,RustMorningLight.SunColor,morning*Mathf.Lerp(.48f,1f,clear));
                float lux=Mathf.Lerp(.6f,Mathf.Lerp(39000f,RustMorningLight.SunLux,clear),Mathf.Pow(day,2.4f))*Mathf.Lerp(1f,.34f,Mathf.Clamp01(dusk));
                lux=Mathf.Lerp(lux,RustMorningLight.SunLux*Mathf.Lerp(.60f,1f,clear),morning);
                key.intensity=lux*visibility;
                ev=Mathf.Clamp(RustMorningLight.DaylightEV+Mathf.Log((key.intensity+nocturnalFill)/RustMorningLight.SunLux,2),1.85f,RustMorningLight.DaylightEV);
                // Meter for the shadowed facade as the low sun grazes the forest.
                if(!indoor)ev-=(RustMorningLight.DaylightEV-RustMorningLight.MorningEV)*morning;
                if(indoor) ev=Mathf.Min(ev,9.85f); // daylight through windows on above-ground playable research floors
            }
            else ev=isStore&&!powerless&&!storeNight?6.75f:powerless||storeNight?6.65f:6.1f;
            if(nightVision) ev-=field&&day>.5f?.4f:1.55f;
            exposure.fixedExposure.Override(ev);
            // Hands reflect the scene. The isolated accent is restrained at night, never lights a room.
            heldFill.intensity=Mathf.Clamp(Mathf.Pow(2,ev-5f)*1.5f,.2f,60f);
            var pos=view.transform.position;
            int x=Mathf.FloorToInt(pos.x/56), z=Mathf.FloorToInt(pos.z/56), lightPhase=day<.05f?0:day<.64f?1:2;
            if(inField!=field||x!=cellX||z!=cellZ||phase!=lightPhase)
            {
                // Indoor and outdoor spaces can share XZ coordinates. Never reuse their captures.
                if(inField!=field||Time.unscaledTime>=refreshAfter||cellX==int.MinValue)
                {
                    inField=field;cellX=x;cellZ=z;phase=lightPhase;refreshAfter=Time.unscaledTime+2.5f;
                    probe.transform.position=pos+Vector3.up*.25f;
                    probe.RequestRenderNextUpdate();
                }
            }
        }

        void OnDestroy()
        {
            if(p==null)return;
            foreach(var c in p.components)if(c!=null)Destroy(c);
            Destroy(p);
        }
    }
}
