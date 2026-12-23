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
        Light key, moon, heldFill, roomBounce;
        static readonly Color MoonColor=new Color(.73f,.84f,1f), HandColor=new Color(1f,.91f,.79f);
        const float MoonMaxLux=.85f;
        HDAdditionalLightData hdSun;
        VisualEnvironment env;
        PhysicallyBasedSky sky;
        Cubemap nightBackdrop;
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
            // A second physical celestial body, never a camera-following spotlight. The disc,
            // halo, cloud illumination and moon shadows all share the same world direction.
            var moonObject=new GameObject("Sector 17 moonlight");moonObject.transform.SetParent(transform,false);
            moon=moonObject.AddComponent<Light>();moon.type=LightType.Directional;
            var hdMoon=moon.GetComponent<HDAdditionalLightData>()??moonObject.AddComponent<HDAdditionalLightData>();
            moon.lightUnit=LightUnit.Lux;moon.useColorTemperature=false;moon.color=MoonColor;
            moon.intensity=0f;moon.shadows=LightShadows.Soft;moon.enabled=false;
            hdMoon.interactsWithSky=true;hdMoon.celestialBodyShadingSource=HDAdditionalLightData.CelestialBodyShadingSource.Emission;
            hdMoon.angularDiameter=1.5f;hdMoon.lightAngle=1.5f;hdMoon.diameterOverride=.58f;
            hdMoon.distance=384400000f;hdMoon.surfaceTint=new Color(.33f,.39f,.45f);
            hdMoon.flareSize=.65f;hdMoon.flareMultiplier=.00025f;hdMoon.flareFalloff=4f;hdMoon.flareTint=MoonColor;
            hdMoon.shadowUpdateMode=ShadowUpdateMode.EveryFrame;hdMoon.SetShadowDimmer(.93f,.93f);
            hdMoon.SetShadowResolutionOverride(false);hdMoon.SetShadowResolutionLevel(2);hdMoon.volumetricDimmer=.45f;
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
            // Faint night-sky radiance (linear HDR, not a screen overlay). Atmospheric
            // transmittance, clouds and the real full-moon disc remain owned by HDRP.
            const int nightSize=8;
            nightBackdrop=new Cubemap(nightSize,TextureFormat.RGBAHalf,false){name="Sector 17 midnight sky",wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[nightSize*nightSize];
            for(int f=0;f<6;f++)
            {
                for(int y=0;y<nightSize;y++)for(int x=0;x<nightSize;x++)
                {
                    float u=(2f*x+1)/nightSize-1f,v=(2f*y+1)/nightSize-1f;
                    float elevation=(f==2||f==3?1f:Mathf.Abs(v))/Mathf.Sqrt(1+u*u+v*v);
                    pixels[y*nightSize+x]=Color.Lerp(new Color(.005f,.0078f,.014f),new Color(.0028f,.0048f,.011f),elevation);
                }
                nightBackdrop.SetPixels(pixels,(CubemapFace)f);
            }
            nightBackdrop.Apply(false,true);sky.spaceEmissionTexture.Override(nightBackdrop);
            sky.spaceEmissionMultiplier.Override(0f);
            sky.skyIntensityMode.Override(SkyIntensityMode.Exposure);sky.exposure.Override(0f);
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
            float t,float day,float dusk,float clear,float far,float nightWeather=-1f)
        {
            // Preview only changes the local lighting evaluation, never the game/save/network clock.
            if(field && RustMorningLight.Preview){t=RustMorningLight.DayFraction;day=1f;dusk=0f;clear=1f;}
            float morning=field?RustMorningLight.Weight(t):0f;
            Vector3 ray=RustMorningLight.SolarRay(t);
            float solarHeight=-ray.y;
            // Dusk evolves with the actual solar elevation rather than a binary game-night flag.
            float darkness=field?Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.105f,-.139f,solarHeight)):0f;
            float clearMoon=nightWeather<0f?.72f:Mathf.Clamp01(nightWeather);
            float cloudClear=Mathf.Lerp(clear,clearMoon,darkness);
            sky.spaceEmissionMultiplier.Override(.38f*darkness*darkness);
            // HDRP draws atmospheric scattering/halo with the dark-adapted camera exposure.
            // Scale the sky radiance, not the physical moonlight illuminating the terrain.
            sky.exposure.Override(-2f*darkness);
            key.enabled=field;
            if(!field){moon.intensity=0f;moon.enabled=false;}
            view.clearColorMode=field?HDAdditionalCameraData.ClearColorMode.Sky:HDAdditionalCameraData.ClearColorMode.Color;
            view.backgroundColorHDR=field?Color.black:new Color(.018f,.023f,.031f);
            bool workingRoom=!field&&!powerless&&!storeNight;
            env.skyType.Override(field?SkySettings.GetUniqueID(typeof(PhysicallyBasedSky)):SkySettings.GetUniqueID(typeof(GradientSky)));
            roomAmbient.exposure.Override(workingRoom?4.7f:-5f);
            if(!field){
                roomBounce.enabled=workingRoom;
                if(workingRoom){roomBounce.color=Color.white;roomBounce.colorTemperature=6500f;roomBounce.intensity=33f;}
            }
            // Few lit pixels and teleports make screen-space hits unreliable underground. The local cube
            // and diffuse hemisphere remain available; field lighting retains SSR/SSGI exactly as before.
            gi.enable.Override(field);ssr.enabled.Override(field);ssr.enabledTransparent.Override(field);
            ao.intensity.overrideState=!field; ao.temporalAccumulation.Override(field);

            clouds.enable.Override(field);
            clouds.densityMultiplier.Override(Mathf.Lerp(.72f,.24f,cloudClear));
            clouds.shapeFactor.Override(Mathf.Lerp(.84f,.90f,cloudClear));
            // Night clouds reflect restrained moonlight rather than a noon-white billow.
            clouds.sunLightDimmer.Override(Mathf.Lerp(1f,.30f,darkness));
            fog.colorMode.Override(field?FogColorMode.SkyColor:FogColorMode.ConstantColor);
            fog.color.Override(new Color(.14f,.155f,.18f));
            var fieldFogTint=Color.Lerp(Color.white,RustMorningLight.HazeSkyTint,morning);
            float horizon=Mathf.Lerp(275f,Mathf.Clamp(far*1.1f,620f,950f),cloudClear);
            fog.meanFreePath.Override(field?Mathf.Lerp(horizon,Mathf.Lerp(105f,RustMorningLight.FogMeanFreePath,clear),morning):(isStore?95f:150f));
            fog.maximumHeight.Override(Mathf.Lerp(175f,RustMorningLight.FogHeight,morning));
            fog.depthExtent.Override(field?Mathf.Lerp(250f,RustMorningLight.FogDepth,morning):78f);
            float ev;
            if(field)
            {
                key.transform.rotation=Quaternion.LookRotation(ray,Vector3.up);
                float visibility=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(solarHeight/.06975647f));
                key.shadows=visibility>.0001f?LightShadows.Soft:LightShadows.None;
                // Full moon follows the opposite celestial arc and fades as it rises over the horizon.
                // A weak cool diffuse accent preserves silhouettes of objects in shadow.
                float moonVisibility=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(-solarHeight/.105f));
                float nocturnalFill=darkness*Mathf.Lerp(.10f,.21f,clearMoon);
                moon.transform.rotation=Quaternion.LookRotation(-ray,Vector3.up);
                moon.intensity=moonVisibility*Mathf.Lerp(.26f,MoonMaxLux,clearMoon);
                moon.enabled=moon.intensity>.0001f;
                roomBounce.enabled=!indoor&&nocturnalFill>.0001f;
                if(roomBounce.enabled){
                    roomBounce.intensity=nocturnalFill;roomBounce.color=MoonColor;roomBounce.colorTemperature=6500f;
                }
                float naturalKelvin=day<.035f?8500f:Mathf.Lerp(Mathf.Lerp(6500f,5850f,clear),4250f,Mathf.Clamp01(dusk));
                key.colorTemperature=Mathf.Lerp(naturalKelvin,6570f,morning);
                // One chromatic adjustment at golden hour, not a warm tint multiplied by another warm temperature.
                key.useColorTemperature=morning<.999f;
                key.color=Color.Lerp(Color.white,RustMorningLight.SunColor,morning*Mathf.Lerp(.48f,1f,clear));
                float lux=Mathf.Lerp(.6f,Mathf.Lerp(39000f,RustMorningLight.SunLux,clear),Mathf.Pow(day,2.4f))*Mathf.Lerp(1f,.34f,Mathf.Clamp01(dusk));
                lux=Mathf.Lerp(lux,RustMorningLight.SunLux*Mathf.Lerp(.60f,1f,clear),morning);
                key.intensity=lux*visibility;
                float totalLux=Mathf.Max(.001f,key.intensity+moon.intensity+nocturnalFill);
                // The same photometric light looks too dark with the daytime grade at EV3.
                // A dark-adapted eye opens the exposure, accounting for the higher moon around
                // midnight, while indirect daylight history remains isolated below.
                float nightEV=-3.65f+1.4f*Mathf.Log(Mathf.Max(.27f,-solarHeight)/.27f,2f);
                ev=Mathf.Clamp(RustMorningLight.DaylightEV+Mathf.Log(totalLux/RustMorningLight.SunLux,2),
                    Mathf.Lerp(1.85f,nightEV,darkness),RustMorningLight.DaylightEV);
                // Meter for the shadowed facade as the low sun grazes the forest.
                if(!indoor)ev-=(RustMorningLight.DaylightEV-RustMorningLight.MorningEV)*morning;
                if(indoor) ev=Mathf.Min(ev,9.85f); // daylight through windows on above-ground playable research floors
            }
            else ev=isStore&&!powerless&&!storeNight?6.75f:powerless||storeNight?6.65f:6.1f;
            // The environment/probe capture is time-sliced, while exposure responds immediately.
            // Suppress any sunlit cached radiance before opening the exposure at dusk; otherwise
            // an already black sky can leave the ground and hands looking like broad daylight.
            float protect=field?Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.20f,0f,solarHeight)):0f;
            float exposureRatio=Mathf.Pow(2f,Mathf.Min(0f,ev-RustMorningLight.DaylightEV));
            float indirectSafe=Mathf.Lerp(1f,exposureRatio,protect)*Mathf.Pow(1f-darkness,3f);
            ambient.indirectDiffuseLightingMultiplier.Override(field?Mathf.Lerp(1.23f,RustMorningLight.Ambient,morning)*indirectSafe:.96f);
            ambient.reflectionLightingMultiplier.Override(field?indirectSafe:1f);
            ambient.reflectionProbeIntensityMultiplier.Override(field?indirectSafe:1f);
            clouds.ambientLightProbeDimmer.Override(field?indirectSafe:1f);
            // Sky-coloured fog also samples a filtered environment. Preserve direct moon scattering,
            // not the old sunlit cubemap's orange glow on a distant hillside.
            fog.tint.Override(field?Color.Lerp(fieldFogTint,MoonColor,darkness)*indirectSafe:Color.white);
            if(nightVision) ev-=field&&day>.5f?.4f:1.55f;
            exposure.fixedExposure.Override(ev);
            // Hands reflect the scene. No warm camera lamp painted on the player's fingers at night.
            heldFill.intensity=Mathf.Lerp(Mathf.Clamp(Mathf.Pow(2,ev-5f)*1.5f,.2f,60f),.012f,darkness);
            heldFill.color=Color.Lerp(HandColor,MoonColor,darkness);
            var pos=view.transform.position;
            int x=Mathf.FloorToInt(pos.x/56), z=Mathf.FloorToInt(pos.z/56), lightPhase=field?(darkness>.9f?0:darkness>.02f?1:2):3;
            bool lightChanged=inField!=field||phase!=lightPhase;
            if(lightChanged && RenderPipelineManager.currentPipeline is HDRenderPipeline pipeline) pipeline.RequestSkyEnvironmentUpdate();
            if(lightChanged||x!=cellX||z!=cellZ)
            {
                // Indoor and outdoor spaces can share XZ coordinates. Never reuse their captures.
                if(lightChanged||Time.unscaledTime>=refreshAfter||cellX==int.MinValue)
                {
                    inField=field;cellX=x;cellZ=z;phase=lightPhase;refreshAfter=Time.unscaledTime+2.5f;
                    probe.transform.position=pos+Vector3.up*.25f;
                    probe.RequestRenderNextUpdate();
                }
            }
        }

        void OnDestroy()
        {
            if(nightBackdrop)Destroy(nightBackdrop);
            if(p==null)return;
            foreach(var c in p.components)if(c!=null)Destroy(c);
            Destroy(p);
        }
    }
}
