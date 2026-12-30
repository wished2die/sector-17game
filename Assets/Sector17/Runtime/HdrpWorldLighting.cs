using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal ZoneWorld LightingLandscape=>started&&!Indoor?world:null;
    }

    // One instance per real Expedition camera; no pre-authored showcase scene or editor-only code.
    internal sealed class HdrpWorldLighting : MonoBehaviour
    {
        const int WorldVolumeLayer = 29;
        const uint HandMask = 1u << 7;
        const uint WorldMask = 1u;
        VolumeProfile p, nativeNightProfile;
        Volume nativeNightVolume;
        Volume volume;
        HDAdditionalCameraData view;
        Light key, moon, heldFill, roomBounce, horizonDiffuse;
        HDAdditionalLightData hdBounce;
        internal bool OriginalTwilightFillForCheck {get;set;}
        internal Light TwilightShadowKey=>roomBounce;
        internal Light TwilightAmbientLobe=>horizonDiffuse;
        static readonly Quaternion OrdinaryBounceRotation=Quaternion.Euler(43f,28f,0f), OrdinaryHorizonRotation=Quaternion.Euler(58f,208f,0f);
        const float TwilightShadowElevation=20f, TwilightDirectShare=.62f;

        // Artist colours are sRGB; the space-emission cubemap stores linear HDR radiance.
        static readonly Color MoonColor=new Color32(0x8e,0xb2,0xe5,255), HandColor=new Color(1f,.91f,.79f);
        static readonly Color NightZenith=new Color32(6,11,22,255), NightHorizon=new Color32(18,32,54,255);
        static readonly Color NightFogAlbedo=new Color32(17,30,50,255);
        // Preserve the former disc radiance / fixed meter reference, not a second world light.
        const float MoonDisplayReferenceLux=1.2f;
        const float ManualMoonSunLux=130000f; // HDRP 17's non-emitting manual celestial body's authored default.
        static readonly Color MoonDiscTint=new Color(.33f,.39f,.45f);
        internal const float ReclamationVaultEV=6.25f;
        internal const float FreightCargoEV=6.5f;
        internal const float PassengerRailEV=5.1f;
        internal float CurrentRailWeight {get;private set;}
        internal float CurrentCoveredMetroWeight {get;private set;}
        internal float CurrentSunRenderDimmer=>hdSun?hdSun.lightDimmer:float.NaN;
        internal float CurrentMoonRenderDimmer=>hdMoon?hdMoon.lightDimmer:float.NaN;
        float outdoorSunDimmer=1f,outdoorSunVolumetric=1f;
        bool undergroundRailSky;
        internal float CurrentCargoExposureWeight {get;private set;}
        internal float CurrentUnadaptedCargoEV {get;private set;}=float.NaN;
        internal float CurrentExposureEV=>exposure!=null?exposure.fixedExposure.value:float.NaN;
        // Diagnostic values for the private B2 camera only. NaN = no local B2 adaptation.
        internal float CurrentExpandedB2ExposureEV {get;private set;}=float.NaN;
        internal float CurrentUnadaptedB2ExposureEV {get;private set;}=float.NaN;
        internal float CurrentDepotExposureEV {get;private set;}=float.NaN;
        internal float CurrentUnadaptedDepotEV {get;private set;}=float.NaN;
        internal float CurrentIndirectDiffuse=>ambient!=null?ambient.indirectDiffuseLightingMultiplier.value:float.NaN;
        internal float CurrentReflectionProbe=>ambient!=null?ambient.reflectionProbeIntensityMultiplier.value:float.NaN;
        internal float CurrentSunShadowDimmer=>hdSun?hdSun.shadowDimmer:float.NaN;
        internal float CurrentMoonShadowDimmer=>hdMoon?hdMoon.shadowDimmer:float.NaN;
        internal float CurrentFogMeanFreePath=>fog!=null?fog.meanFreePath.value:float.NaN;
        internal float CurrentUnsealedFogMeanFreePath {get;private set;}
        internal float CurrentFogTintMax=>fog!=null?fog.tint.value.maxColorComponent:float.NaN;
        internal float CurrentFogAmbientProbeDimmer=>fog!=null?fog.globalLightProbeDimmer.value:float.NaN;
        internal bool HasVolumetricFog=>fog!=null&&fog.enabled.value&&fog.enableVolumetricFog.value;
        internal bool DarkNightFallbackActive=>nightSkyFallback&&env!=null&&env.skyType.value==SkySettings.GetUniqueID(typeof(HDRISky))&&
            !clouds.enable.value&&!sky.atmosphericScattering.value;
        internal bool PhysicalNightSkyActive=>env!=null&&env.skyType.value==SkySettings.GetUniqueID(typeof(PhysicallyBasedSky))&&
            sky.atmosphericScattering.value&&clouds.enable.value;
        internal bool HasNativeNightTraceVolumes=>nativeNightVolume&&nativeNightVolume.weight>.99f&&
            nightGI.enable.value&&nightGI.tracing.value==RayCastingMode.RayTracing&&
            nightReflection.enabled.value&&nightReflection.tracing.value==RayCastingMode.RayTracing;
        HDAdditionalLightData hdSun,hdMoon;
        ShatteredMoonSkyPass shatteredMoon;
        CustomPassVolume shatteredMoonVolume;
        NightCloudRadiancePass nightCloudRadiance;
        internal NightCloudRadiancePass NightCloudRadiance=>nightCloudRadiance;
        SectorStarSkyPass sectorStars;
        internal SectorStarSkyPass SectorStars=>sectorStars;
        internal ShatteredMoonSkyPass ShatteredMoon=>shatteredMoon;
        internal bool HasShatteredMoon=>shatteredMoon!=null&&shatteredMoon.Ready;
        GlobalIllumination nightGI;
        ScreenSpaceReflection nightReflection;
        Bloom nightBloom;
        ColorAdjustments outdoorGrade;
        ContactShadows contact;
        float dayContrast=12f,daySaturation=-8f;
        float dayBloom=.15f, skyReadyAt, seekDuskSkyUntil, previousTime=-1f;
        bool hadNightRays;
        /// <summary>Keeps the player-operated torch usable under outdoor dark adaptation.</summary>
        internal float OutdoorBeamScale {get; private set;}=1f;
        VisualEnvironment env;
        PhysicallyBasedSky sky;
        Cubemap nightBackdrop;
        HDRISky darkOvercastSky;
        bool nightSkyFallback, wasOrdinaryDarkNight;
        float nightCloudProbeReadyAt;
        Color originalCloudScatteringTint;
        internal float CurrentNightCloudWeight {get;private set;}
        internal float CurrentCloudAmbientProbeDimmer=>clouds!=null?clouds.ambientLightProbeDimmer.value:float.NaN;
        internal Color CurrentCloudScatteringTint=>clouds!=null?clouds.scatteringTint.value:Color.black;
        internal bool QaDisableNightCloudEnhancement {get;set;}
        SectorGame owner;
        ZoneWorld sampledLandscape,terrainShadowLandscape;
        HDShadowSettings distantSolarShadows;
        const float OrdinaryShadowDistance=144f, DistantTerrainShadowLimit=1200f;
        Vector3 horizonOrigin, horizonRay;
        float horizonSlope;
        internal float CurrentRidgeVisibility {get;private set;}=1;
        internal float CurrentLunarLux=>moon?moon.intensity:0;
        internal float CurrentSkyFill=>(roomBounce&&roomBounce.enabled?roomBounce.intensity:0f)
            +(horizonDiffuse&&horizonDiffuse.enabled?horizonDiffuse.intensity:0f);

        // Old coarse per-player horizon is retained for comparison/diagnostics only.
        // Never feed this scalar into the global light dimmer: different receivers
        // across a ridge must see different actual shadow-map occlusion.
        float RidgeVisibility(Vector3 lightDirection)
        {
            var land=owner?owner.LightingLandscape:null;
            if(land==null||!land.IsSketch||lightDirection.y<=0||lightDirection.y>=.48f)return 1;
            var at=owner.PlayerPosition+Vector3.up*1.6f;
            var bearing=Vector3.ProjectOnPlane(lightDirection,Vector3.up).normalized;
            if(land!=sampledLandscape||(at-horizonOrigin).sqrMagnitude>4f||
                Vector3.Dot(horizonRay,bearing)<.999995f){
                sampledLandscape=land;horizonOrigin=at;horizonRay=bearing;
                horizonSlope=-1;
                for(float d=132;d<1200;d*=1.085f){
                    var q=at+bearing*d;
                    if(!WorldBounds.Contains(new Vector2(q.x,q.z),2))break;
                    horizonSlope=Mathf.Max(horizonSlope,(land.Height(q.x,q.z)-at.y)/d);
                }
            }
            float elevation=lightDirection.y/Mathf.Max(.01f,Vector3.ProjectOnPlane(lightDirection,Vector3.up).magnitude);
            float open=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.026f,.026f,elevation-horizonSlope));
            // Diagnostic estimate of broad low-angle occlusion beyond the old cascades.
            return Mathf.Lerp(open,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.48f,lightDirection.y)));
        }
        // Nearby receivers can be occluded by distant peaks even at noon.
        // Keep the apron casting throughout daylight. Only low sun needs a longer
        // receiver range. The first three splits stay at 8.64 / 27.36 / 67.68 m.
        void SetDistantSolarShadows(bool exterior,float solarHeight,float far)
        {
            var land=exterior&&owner?owner.LightingLandscape:null;
            if(terrainShadowLandscape!=land){
                terrainShadowLandscape?.SetDistantReliefSolarShadows(false);
                terrainShadowLandscape=land;
            }
            bool terrainSun=land!=null&&land.IsSketch&&land.TerrainVersion>=3&&solarHeight>0f;
            land?.SetDistantReliefSolarShadows(terrainSun);
            float weight=terrainSun?
                Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.48f,.30f,solarHeight)):0f;
            float distance=Mathf.Lerp(OrdinaryShadowDistance,
                Mathf.Clamp(far,OrdinaryShadowDistance,DistantTerrainShadowLimit),weight);
            bool extended=distance>OrdinaryShadowDistance+.01f;
            if(!extended){
                distantSolarShadows.maxShadowDistance.overrideState=false;
                distantSolarShadows.cascadeShadowSplit0.overrideState=false;
                distantSolarShadows.cascadeShadowSplit1.overrideState=false;
                distantSolarShadows.cascadeShadowSplit2.overrideState=false;
                return;
            }
            distantSolarShadows.maxShadowDistance.Override(distance);
            float a=OrdinaryShadowDistance*.06f/distance,b=OrdinaryShadowDistance*.19f/distance,
                c=OrdinaryShadowDistance*.47f/distance;
            // HDRP CascadePartitionSplitParameter clamps against adjacent split values.
            // Set in monotonic order when increasing/decreasing the absolute extension.
            if(a<=distantSolarShadows.cascadeShadowSplit0.value){
                distantSolarShadows.cascadeShadowSplit0.Override(a);
                distantSolarShadows.cascadeShadowSplit1.Override(b);
                distantSolarShadows.cascadeShadowSplit2.Override(c);
            }else{
                distantSolarShadows.cascadeShadowSplit2.Override(c);
                distantSolarShadows.cascadeShadowSplit1.Override(b);
                distantSolarShadows.cascadeShadowSplit0.Override(a);
            }
        }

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
            var hd=l.GetComponent<HDAdditionalLightData>();if(!hd)hd=l.gameObject.AddComponent<HDAdditionalLightData>();
            // Real lamps, fire and daylight still illuminate the isolated viewmodel.
            hd.lightlayersMask=(UnityEngine.Rendering.HighDefinition.RenderingLayerMask)((uint)hd.lightlayersMask|HandMask);
            l.lightUnit=LightUnit.Candela;
            return hd;
        }

        /// <summary>One physical point emitter, not a second fake orange fill light.</summary>
        internal static HDAdditionalLightData InitFireLight(Light l)
        {
            var hd=InitPunctual(l);
            l.type=LightType.Point; l.useColorTemperature=false; l.color=new Color32(255,120,36,255);
            l.lightUnit=LightUnit.Lumen; l.intensity=1000f; l.range=12f; l.shadows=LightShadows.Soft;
            hd.shapeRadius=.09f; hd.volumetricDimmer=.8f; hd.includeForRayTracing=true;
            UpdateTracedShadows(hd,HdrpNativeRayTracing.Enabled);
            return hd;
        }

        /// <summary>DX11 and the explicit RT-off option retain normal shadow maps.</summary>
        internal static void UpdateTracedShadows(HDAdditionalLightData hd,bool traced)
        {
            hd.useScreenSpaceShadows=traced; hd.useRayTracedShadows=traced;
            hd.filterTracedShadow=true; hd.numRayTracingSamples=4;
        }

        // The studio is separate. Real lights and sky diffuse cover both gameplay layers.
        internal static void MarkHeld(Renderer renderer) => renderer.renderingLayerMask=HandMask;

        internal void Init(Camera camera, Light sun, Light fill, Transform arms)
        {
            gameObject.layer=WorldVolumeLayer;
            camera.allowHDR=true;
            view=camera.GetComponent<HDAdditionalCameraData>();if(!view)view=camera.gameObject.AddComponent<HDAdditionalCameraData>();
            view.volumeLayerMask = view.volumeLayerMask | (1 << WorldVolumeLayer);
            view.volumeAnchorOverride=camera.transform;
            // MonitorEffect is the sole owner of the saved AA toggle, including its initial state.
            view.dithering=false;
            owner=GetComponentInParent<SectorGame>();
            key=sun;
            hdSun=key.GetComponent<HDAdditionalLightData>();if(!hdSun)hdSun=key.gameObject.AddComponent<HDAdditionalLightData>();
            hdSun.lightlayersMask=(UnityEngine.Rendering.HighDefinition.RenderingLayerMask)((uint)hdSun.lightlayersMask|HandMask);
            key.lightUnit=LightUnit.Lux; key.color=Color.white; key.useColorTemperature=true;
            key.shadows=LightShadows.Soft; hdSun.angularDiameter=.8f;
            // HDRP 17 uses angularDiameter * softnessScale for directional PCSS.
            // A distant ridge needs a wider penumbra than the default 56 cm cap.
            hdSun.dirLightPCSSMaxPenumbraSize=2.4f;
            hdSun.dirLightPCSSFilterSampleCount=24;
            hdSun.interactsWithSky=true; hdSun.SetShadowDimmer(.89f,.88f);
            hdSun.shadowUpdateMode=ShadowUpdateMode.EveryFrame; // Same transform drives the disc and cascades.
            hdSun.useContactShadow.useOverride=true; hdSun.useContactShadow.@override=true;
            hdSun.SetShadowResolutionOverride(false); hdSun.SetShadowResolutionLevel(3);
            RenderSettings.sun=key;
            // HDRP includes enabled zero-intensity directional celestial bodies in the visible
            // sky, but excludes them from its scattering-light list. Manual shading retains
            // the disc with no world light, atmospheric scattering, cloud or fog illumination.
            var moonObject=new GameObject("Sector 17 moonlight");moonObject.transform.SetParent(transform,false);
            moon=moonObject.AddComponent<Light>();moon.type=LightType.Directional;
            hdMoon=moon.GetComponent<HDAdditionalLightData>();if(!hdMoon)hdMoon=moonObject.AddComponent<HDAdditionalLightData>();
            moon.lightUnit=LightUnit.Lux;moon.useColorTemperature=false;moon.color=MoonColor;
            moon.intensity=0f;moon.shadows=LightShadows.None;moon.enabled=false;
            hdMoon.interactsWithSky=true;hdMoon.celestialBodyShadingSource=HDAdditionalLightData.CelestialBodyShadingSource.Manual;
            hdMoon.angularDiameter=2f;hdMoon.diameterOverride=1.16f;
            hdMoon.distance=384400000f;hdMoon.surfaceTint=MoonDiscTint;
            hdMoon.moonPhase=.5f;hdMoon.earthshine=0f;hdMoon.flareMultiplier=0f;
            hdMoon.affectDiffuse=false;hdMoon.affectSpecular=false;
            hdMoon.SetLightDimmer(0f,0f);hdMoon.SetShadowDimmer(0f,0f);
            UpdateTracedShadows(hdMoon,false);
            // Add the huge fixed eastern satellite in addition to the original
            // zero-lux, naturally orbiting HDRP celestial disc.
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null){
                var skyHost=new GameObject("Sector 17 | fractured lunar satellite");
                skyHost.transform.SetParent(transform,false);
                shatteredMoonVolume=skyHost.AddComponent<CustomPassVolume>();
                shatteredMoonVolume.isGlobal=true;
                // Both passes run behind HDRP fog, native clouds and transparents.
                shatteredMoonVolume.injectionPoint=CustomPassInjectionPoint.AfterOpaqueAndSky;
                shatteredMoon=new ShatteredMoonSkyPass{name="V7 fractured 3D moon",targetColorBuffer=CustomPass.TargetBuffer.Camera,targetDepthBuffer=CustomPass.TargetBuffer.Camera};
                sectorStars=SectorStarSkyPass.Create(camera);
                shatteredMoonVolume.customPasses.Add(sectorStars);
                shatteredMoonVolume.customPasses.Add(shatteredMoon);
                shatteredMoon.Prepare(camera); // the ordinary moon still participates in HDRP sky
                // Native volumetric clouds combine during RenderTransparency, after
                // BeforePreRefraction. A local surface-only correction at
                // BeforeTransparent softens their exaggerated dark/rust imprint on
                // the anomaly, while all real fog/clouds outside it are untouched.
                var recoverHost=new GameObject("Sector 17 | native cloud nocturnal scattering");
                recoverHost.transform.SetParent(transform,false);
                var recoveryVolume=recoverHost.AddComponent<CustomPassVolume>();
                recoveryVolume.isGlobal=true;recoveryVolume.injectionPoint=CustomPassInjectionPoint.BeforeTransparent;
                nightCloudRadiance=new NightCloudRadiancePass{Eye=camera,name="Native cloud optical-depth nocturnal scattering",targetColorBuffer=CustomPass.TargetBuffer.Camera,targetDepthBuffer=CustomPass.TargetBuffer.Camera};
                recoveryVolume.customPasses.Add(nightCloudRadiance);
            }
            outdoorSunDimmer=hdSun.lightDimmer;outdoorSunVolumetric=hdSun.volumetricDimmer;
            // Low diffuse-only ceiling/wall bounce for procedural, unbaked powered interiors.
            // No cast shadows, specular hot spot, fog illumination or second solar disc.
            var bounceObject = new GameObject("Indirect local fixture bounce");
            bounceObject.transform.SetParent(transform,false);
            roomBounce=bounceObject.AddComponent<Light>(); roomBounce.type=LightType.Directional;
            hdBounce=bounceObject.GetComponent<HDAdditionalLightData>();if(!hdBounce)hdBounce=bounceObject.AddComponent<HDAdditionalLightData>();
            roomBounce.lightUnit=LightUnit.Lux;roomBounce.color=Color.white;roomBounce.useColorTemperature=true;roomBounce.colorTemperature=6500;
            roomBounce.intensity=33f;roomBounce.shadows=LightShadows.None;roomBounce.transform.rotation=OrdinaryBounceRotation;
            hdBounce.interactsWithSky=false;hdBounce.affectSpecular=false;hdBounce.volumetricDimmer=0;
            hdBounce.lightlayersMask=(UnityEngine.Rendering.HighDefinition.RenderingLayerMask)(WorldMask|HandMask);
            roomBounce.enabled=false;
            // A single diffuse lobe makes a reversed sleeve or a shaded treeline
            // turn pitch black even under an open sky. Both lobes stay in world
            // space and illuminate the same world and first-person render layers.
            horizonDiffuse=Instantiate(roomBounce,transform);
            horizonDiffuse.name="Opposite horizon diffuse";
            horizonDiffuse.transform.rotation=OrdinaryHorizonRotation;
            horizonDiffuse.enabled=false;
            // Same native shadow settings as the original solar key. This existing
            // diffuse lobe becomes the twilight ground key, never a second sun.
            hdBounce.angularDiameter=hdSun.angularDiameter;hdBounce.dirLightPCSSMaxPenumbraSize=hdSun.dirLightPCSSMaxPenumbraSize;
            hdBounce.dirLightPCSSFilterSampleCount=hdSun.dirLightPCSSFilterSampleCount;
            hdBounce.shadowUpdateMode=ShadowUpdateMode.EveryFrame;
            hdBounce.SetShadowResolutionOverride(false);hdBounce.SetShadowResolutionLevel(3);
            hdBounce.useContactShadow.useOverride=true;hdBounce.useContactShadow.@override=true;
            hdBounce.SetShadowDimmer(.97f,.88f);
            UpdateTracedShadows(hdBounce,false); // real native cascades in DX11 and DX12, irrespective of optional RTGI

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
            distantSolarShadows=p.Add<HDShadowSettings>();
            // Blend adjacent maps while moving across the near terrain and the streamed apron.
            distantSolarShadows.cascadeShadowBorder0.Override(.13f);
            distantSolarShadows.cascadeShadowBorder1.Override(.15f);
            distantSolarShadows.cascadeShadowBorder2.Override(.18f);
            distantSolarShadows.cascadeShadowBorder3.Override(.15f);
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
            Color horizonRadiance=NightHorizon.linear, zenithRadiance=NightZenith.linear;
            for(int f=0;f<6;f++)
            {
                for(int y=0;y<nightSize;y++)for(int x=0;x<nightSize;x++)
                {
                    float u=(2f*x+1)/nightSize-1f,v=(2f*y+1)/nightSize-1f;
                    float elevation=(f==2||f==3?1f:Mathf.Abs(v))/Mathf.Sqrt(1+u*u+v*v);
                    pixels[y*nightSize+x]=Color.Lerp(horizonRadiance,zenithRadiance,elevation);
                }
                nightBackdrop.SetPixels(pixels,(CubemapFace)f);
            }
            nightBackdrop.Apply(false,true);sky.spaceEmissionTexture.Override(nightBackdrop);
            sky.spaceEmissionMultiplier.Override(0f);
            sky.skyIntensityMode.Override(SkyIntensityMode.Exposure);sky.exposure.Override(0f);
            // Real HDR radiance sky for the overcast midnight fallback on either API.
            // Reuse the authored night zenith/horizon cubemap (no screen-space tint).
            // A fully overcast sky has no visible moon disc through its cloud cover;
            // clear nights retain the real orbit and celestial body of PhysicalSky.
            darkOvercastSky=p.Add<HDRISky>();
            darkOvercastSky.hdriSky.Override(nightBackdrop);
            darkOvercastSky.skyIntensityMode.Override(SkyIntensityMode.Exposure);
            darkOvercastSky.exposure.Override(-1f);
            darkOvercastSky.updateMode.Override(EnvironmentUpdateMode.OnChanged);
            // A dim diffuse hemisphere, not a visible exterior sky: the interior camera still clears to Color.
            roomAmbient=p.Add<GradientSky>();roomAmbient.updateMode.Override(EnvironmentUpdateMode.OnChanged);
            roomAmbient.top.Override(new Color(.48f,.52f,.56f));roomAmbient.middle.Override(new Color(.28f,.30f,.32f));
            roomAmbient.bottom.Override(new Color(.15f,.14f,.135f));roomAmbient.skyIntensityMode.Override(SkyIntensityMode.Exposure);
            clouds=p.Add<VolumetricClouds>(true);
            clouds.enable.Override(true); clouds.cloudControl.Override(VolumetricClouds.CloudControl.Simple);
            clouds.cloudSimpleMode.Override(VolumetricClouds.CloudSimpleMode.Performance);
            clouds.cloudPreset=VolumetricClouds.CloudPresets.Cloudy;
            clouds.cloudPreset=VolumetricClouds.CloudPresets.Custom;
            originalCloudScatteringTint=clouds.scatteringTint.value;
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
            exposure.compensation.Override(0f);
            contact=p.Add<ContactShadows>();
            contact.enable.Override(true);
            contact.length.Override(.095f);
            contact.opacity.Override(.42f);
            contact.distanceScaleFactor.Override(.22f);
            // ACES, grade, vignette and daytime bloom are authored in RustVolume.
            // Override only the nighttime bloom; unaffected cameras keep the original profile.
            if(artProfile!=null && artProfile.TryGet<Bloom>(out var artBloom))dayBloom=artBloom.intensity.value;
            nightBloom=p.Add<Bloom>(); nightBloom.threshold.Override(1.1f);
            if(artProfile!=null&&artProfile.TryGet<ColorAdjustments>(out var artGrade)){
                dayContrast=artGrade.contrast.value;daySaturation=artGrade.saturation.value;
            }
            outdoorGrade=p.Add<ColorAdjustments>();
            InitNativeNightVolume();


            // Camera-local world capture; updated on a coarse grid, not every frame or for every prop.
            var g=new GameObject("Sector 17 local reflections"); g.transform.SetParent(transform,false);
            var rp=g.AddComponent<ReflectionProbe>();rp.mode=ReflectionProbeMode.Realtime;
            rp.size=new Vector3(200,100,200);rp.nearClipPlane=.4f;rp.farClipPlane=260f;rp.hdr=true;
            rp.cullingMask=~((1<<11)|(1<<28)|(1<<30)); // exclude hands, studios and portraits
            probe=g.GetComponent<HDAdditionalReflectionData>();if(!probe)probe=g.AddComponent<HDAdditionalReflectionData>();
            probe.mode=ProbeSettings.Mode.Realtime;probe.realtimeMode=ProbeSettings.RealtimeMode.OnDemand;
            probe.timeSlicing=true;probe.influenceVolume.boxSize=rp.size;
            probe.influenceVolume.boxBlendDistancePositive=probe.influenceVolume.boxBlendDistanceNegative=Vector3.one*12f;
            probe.settingsRaw.cameraSettings.volumes.layerMask=view.volumeLayerMask;
            probe.settingsRaw.cameraSettings.culling.cullingMask=rp.cullingMask;
            probe.settingsRaw.proxySettings.useInfluenceVolumeAsProxyVolume=false;
        }

        /// <summary>Isolate native Quality overrides from day, interiors, UI and DX11. A
        /// separate profile also enables HDRP's serialized per-effect denoiser overrides
        /// without overwriting authored screen-space settings on unsupported hardware.</summary>
        void InitNativeNightVolume()
        {
            var owner=new GameObject("Sector 17 | night DXR Quality"); owner.layer=WorldVolumeLayer;
            owner.transform.SetParent(transform,false);
            nativeNightVolume=owner.AddComponent<Volume>(); nativeNightVolume.isGlobal=true;
            nativeNightVolume.priority=46f; nativeNightVolume.weight=0f;
            nativeNightProfile=ScriptableObject.CreateInstance<VolumeProfile>();
            nativeNightProfile.name="Sector 17 outdoor night | native HDRP rays";
            nativeNightVolume.sharedProfile=nativeNightProfile;
            // Keep viewmodel, inventory studio, portrait and UI out of the world AS.
            int worldMask=~((1<<5)|(1<<11)|(1<<28)|(1<<30));
            nightGI=nativeNightProfile.Add<GlobalIllumination>(true);
            nightGI.enable.Override(true); nightGI.tracing.Override(RayCastingMode.RayTracing);
            nightGI.mode.Override(RayTracingMode.Quality); nightGI.quality.Override(ScalableSettingLevelParameter.LevelCount);
            nightGI.layerMask.Override(worldMask); nightGI.rayLength=50f;
            nightGI.sampleCount.Override(2); nightGI.bounceCount.Override(1);
            nightGI.denoise=true; nightGI.secondDenoiserPass=true; nightGI.halfResolutionDenoiser=false;
            nightGI.clampValue=2f;
            nightGI.ambientProbeDimmer.Override(0f);
            nightReflection=nativeNightProfile.Add<ScreenSpaceReflection>(true);
            nightReflection.enabled.Override(true); nightReflection.enabledTransparent.Override(true);
            nightReflection.tracing.Override(RayCastingMode.RayTracing); nightReflection.mode.Override(RayTracingMode.Quality);
            nightReflection.quality.Override(ScalableSettingLevelParameter.LevelCount); nightReflection.layerMask.Override(worldMask);
            nightReflection.rayLength=150f; nightReflection.minSmoothness=.16f; nightReflection.smoothnessFadeStart=.20f;
            nightReflection.sampleCount.Override(2); nightReflection.bounceCount.Override(1);
            nightReflection.denoise=true; nightReflection.denoiserRadius=.75f; nightReflection.denoiserAntiFlickeringStrength=1f;
            nightReflection.ambientProbeDimmer.Override(0f);
            nightReflection.reflectSky.Override(false);
            var nightAO=nativeNightProfile.Add<ScreenSpaceAmbientOcclusion>(true);
            nightAO.rayTracing.Override(true); nightAO.layerMask.Override(worldMask);
            nightAO.quality.Override(ScalableSettingLevelParameter.LevelCount);
            nightAO.intensity.Override(.62f); nightAO.directLightingStrength.Override(.13f);
            nightAO.rayLength=1.25f; nightAO.sampleCount=2; nightAO.denoise=true;
        }

        internal void Seed(int seed)
        {
            sampledLandscape=null;
            previousTime=-1f;wasOrdinaryDarkNight=false;
            skyReadyAt=seekDuskSkyUntil=nightCloudProbeReadyAt=0;
            clouds.cloudOffset.Override(new Vector2((seed&255)*.031f, ((seed>>8)&255)*.027f));
            clouds.shapeOffset.Override(new Vector3((seed&255)*.13f,0,((seed>>8)&255)*.11f));
        }

        internal void Title() => Apply(false,true,false,false,false,false,0,0,0,0,92);
        internal void Apply(bool field,bool indoor,bool isStore,bool powerless,bool nightVision,bool storeNight,
            float t,float day,float dusk,float clear,float far,float nightWeather=-1f,float vaultExposureWeight=0f,float expandedB2ExposureEV=float.NaN,float cargoExposureWeight=0f,float depotExposureEV=float.NaN,float railWeight=0f,float coveredMetro=0f,bool permanentTwilight=false)
        {
            // Preview only changes the local lighting evaluation, never the game/save/network clock.
            if(field && SaveDisk.TestMode && RustMorningLight.Preview){t=RustMorningLight.DayFraction;day=1f;dusk=0f;clear=1f;}
            float morning=field?RustMorningLight.Weight(t):0f;
            Vector3 ray=RustMorningLight.SolarRay(t);
            float solarHeight=-ray.y;
            // Dusk evolves with the actual solar elevation rather than a binary game-night flag.
            float darkness=field?Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.105f,-.139f,solarHeight)):0f;
            RustVfxLighting.SetDaylight(field?1f-darkness:(!powerless&&!storeNight?.45f:.12f));
            float clearMoon=nightWeather<0f?.72f:Mathf.Clamp01(nightWeather);
            float twilight=darkness*(1-darkness)*4;
            float skyGate=field?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.17f,.015f,solarHeight)):0;
            float cloudClear=Mathf.Lerp(clear,clearMoon,darkness);
            // Faint afterglow near dusk/dawn is a background, not a directional light.
            float nightEdge=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.126f,.166f,Mathf.Abs(Mathf.Repeat(t+.5f,1f)-.5f)));
            sky.spaceEmissionMultiplier.Override(Mathf.Lerp(.33f,3.3f,nightEdge)*darkness*darkness);
            // Use circular distance so an ordinary 23:59 -> 00:00 never resets the sky.
            // A console/LAN seek, on the other hand, invalidates the old daytime lighting.
            t=Mathf.Repeat(t,1f);
            bool seek=previousTime>=0f && Mathf.Abs(Mathf.Repeat(t-previousTime+.5f,1f)-.5f)>.04f;
            bool skyCut=field&&(seek||previousTime<0f);
            // HDRP may still sample sunlit atmosphere/cloud history as this eye
            // adapts after sunset. A clock cut into dark twilight needs the same
            // bounded safe sky as midnight; ordinary continuous dusk is unchanged.
            if(skyCut)seekDuskSkyUntil=solarHeight<=0f&&darkness>.5f?Time.unscaledTime+2.5f:0f;
            if(!field||solarHeight>0f)seekDuskSkyUntil=0f;
            previousTime=field?t:-1f;
            CurrentCargoExposureWeight=field&&!indoor?Mathf.Clamp01(cargoExposureWeight):0f;
            CurrentRailWeight=field&&!indoor&&vaultExposureWeight<=0f&&CurrentCargoExposureWeight<=0f&&float.IsNaN(expandedB2ExposureEV)&&float.IsNaN(depotExposureEV)?Mathf.Clamp01(railWeight):0f;
            CurrentCoveredMetroWeight=Mathf.Min(CurrentRailWeight,Mathf.Clamp01(coveredMetro));
            bool sealedSky=CurrentCoveredMetroWeight>.5f, undergroundSkyChanged=undergroundRailSky!=sealedSky;
            undergroundRailSky=sealedSky;
            if(undergroundSkyChanged)skyReadyAt=Time.unscaledTime+2.5f;
            bool nightRays=field && darkness>.15f && HdrpNativeRayTracing.Enabled;
            if(nightRays!=hadNightRays)
            {
                nativeNightVolume.weight=nightRays?1f:0f;
                hadNightRays=nightRays; // The celestial disc has no light ray or shadow pass.
                // When a command jumps noon -> midnight, the old sunlit probe may still be
                // rendering. Trace real surface hits immediately and keep the physical sky separate.
                skyReadyAt=Time.unscaledTime+2.5f;
            }
            if(seek && field)skyReadyAt=Time.unscaledTime+2.5f;
            if(nightRays)
            {
                // An elapsed timer does not certify the contents of the time-sliced
                // reflection probe. Keep real traced hits and the visible physical sky.
                // The physically shaded hits (fire, lamp and their bounces) still illuminate
                // real surfaces. Never multiply a cached solar cubemap into nighttime GI.
                var giMiss=RayMarchingFallbackHierarchy.None;
                var reflectionMiss=RayTracingFallbackHierachy.None;
                nightGI.rayMiss.Override(giMiss); nightGI.lastBounceFallbackHierarchy.Override(giMiss);
                nightReflection.rayMiss.Override(reflectionMiss); nightReflection.lastBounceFallbackHierarchy.Override(reflectionMiss);
            }
            nightBloom.intensity.Override(Mathf.Lerp(dayBloom,.115f,darkness));
            nightBloom.threshold.Override(Mathf.Lerp(1.1f,1.38f,darkness));
            // Compensate only for the new outdoor night exposure, not for camera direction.
            OutdoorBeamScale=field&&!indoor?Mathf.Lerp(1f,.24f,darkness):1f;
            // HDRP draws atmospheric scattering/halo with the dark-adapted camera exposure.
            // Scale the sky radiance independently of the visible-only lunar disc.
            // Ordinary surface art intentionally leaves 11% solar light in shadow.
            // That leaks thousands of lux through a closed metal roof at interior
            // adaptation. Respect full physical occlusion in this actual vault;
            // reset the exact ordinary shadow settings outside (direct sun stays).
            // The real deep railway has metres of terrain overhead. A shadow map alone
            // cannot represent that cover (culled terrain, one-sided tube mesh, cascades).
            // Preserve the actual orbital rotations/lux for time and weather; only the
            // world camera's rendered celestial contribution follows the physical seal.
            // This also restores the exact authored dimmers on every ordinary evaluation.
            float skyTransmission=1f-CurrentCoveredMetroWeight;
            if(shatteredMoon!=null){
                sectorStars?.Evaluate(field&&!sealedSky,darkness,cloudClear,skyTransmission);
                shatteredMoon.Evaluate(field&&!sealedSky,t,darkness,cloudClear,skyTransmission);
                // The ordinary 1.16-degree HDRP moon and its authored natural orbit
                // remain exactly as 0.102. The separate eastern mesh adds no lux.
                // Prepare retries only after HDRP tears down its resource generation.
                if(shatteredMoonVolume&&shatteredMoonVolume.isActiveAndEnabled)
                    shatteredMoon.Prepare(shatteredMoon.Eye);
            }
            bool ordinaryExterior=field&&!indoor&&CurrentRailWeight<=0&&CurrentCargoExposureWeight<=0&&vaultExposureWeight<=0;
            // The sampled horizon is only a QA witness; native cascades below provide
            // actual shadows. Avoid terrain-height walks in the shipping frame loop.
            CurrentRidgeVisibility=SaveDisk.TestMode&&ordinaryExterior?RidgeVisibility(-ray):1f;
            SetDistantSolarShadows(ordinaryExterior,solarHeight,far);
            // Global sun intensity follows only the established covered-metro seal.
            // Outside it, each receiver gets actual directional shadow-map occlusion.
            float solarTransmission=skyTransmission;
            hdSun.SetLightDimmer(outdoorSunDimmer*solarTransmission,outdoorSunVolumetric*solarTransmission);
            // The moon remains a visible-only celestial body even outside the metro.
            float fullVaultShadow=field?Mathf.Max(Mathf.Max(Mathf.Clamp01(vaultExposureWeight),CurrentCargoExposureWeight),CurrentRailWeight):0f;
            float duskGrade=ordinaryExterior&&t>.5f?
                Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.40f,.02f,solarHeight))*
                Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.08f,0f,solarHeight))*.65f:0f;
            float outdoorFade=ordinaryExterior&&!nightVision?Mathf.Max(darkness,duskGrade):0f;
            bool twilightExterior=permanentTwilight&&ordinaryExterior&&float.IsNaN(expandedB2ExposureEV)&&float.IsNaN(depotExposureEV);
            sky.exposure.Override(-1.25f*darkness-.45f*duskGrade*(1f-darkness)+(twilightExterior?1.55f:0f));
            // Day and enclosed optics keep their exact authored grade.
            outdoorGrade.contrast.overrideState=outdoorFade>0f;
            outdoorGrade.saturation.overrideState=outdoorFade>0f;
            outdoorGrade.contrast.value=Mathf.Lerp(dayContrast,-3f,outdoorFade);
            outdoorGrade.saturation.value=Mathf.Lerp(daySaturation,-51f,outdoorFade);
            float lowSun=ordinaryExterior?skyGate*(1f-darkness):0f;
            contact.length.Override(Mathf.Lerp(.095f,.16f,lowSun));
            contact.opacity.Override(Mathf.Lerp(.42f,.60f,lowSun));
            hdSun.softnessScale=Mathf.Lerp(1.62f,1.8f,lowSun);
            hdSun.SetShadowDimmer(Mathf.Lerp(.89f,1f,fullVaultShadow),Mathf.Lerp(.88f,1f,fullVaultShadow));

            if(key.enabled!=field)key.enabled=field;
            bool restoreTwilightShadows=twilightExterior&&!(SaveDisk.TestMode&&OriginalTwilightFillForCheck);
            // Do not change the actual celestial sun, its azimuth, sky exposure or
            // atmospheric light. Hand off the one directional shadow map from the
            // grazing sun to the existing sky-diffuse lobe for this fixed afterglow.
            LightShadows wantedBounceShadows=restoreTwilightShadows?LightShadows.Soft:LightShadows.None;
            if(roomBounce.shadows!=wantedBounceShadows)roomBounce.shadows=wantedBounceShadows;
            Quaternion wantedBounceRotation=restoreTwilightShadows?
                Quaternion.LookRotation(Vector3.ProjectOnPlane(ray,Vector3.up).normalized*Mathf.Cos(TwilightShadowElevation*Mathf.Deg2Rad)
                  -Vector3.up*Mathf.Sin(TwilightShadowElevation*Mathf.Deg2Rad),Vector3.up):OrdinaryBounceRotation;
            if(roomBounce.transform.rotation!=wantedBounceRotation)roomBounce.transform.rotation=wantedBounceRotation;
            // Under the fixed sunset the authored 208-degree fill happened to be
            // on the SAME side as the new grazing key (roughly 220 degrees). Move
            // the remaining fill to the true opposite hemisphere, otherwise
            // faces and the shadowed side of the forest become near black.
            Quaternion wantedHorizonRotation=restoreTwilightShadows?
                Quaternion.LookRotation(-Vector3.ProjectOnPlane(ray,Vector3.up).normalized*Mathf.Cos(58f*Mathf.Deg2Rad)
                  -Vector3.up*Mathf.Sin(58f*Mathf.Deg2Rad),Vector3.up):OrdinaryHorizonRotation;
            if(horizonDiffuse.transform.rotation!=wantedHorizonRotation)horizonDiffuse.transform.rotation=wantedHorizonRotation;
            if(hdBounce.softnessScale!=hdSun.softnessScale)hdBounce.softnessScale=hdSun.softnessScale;

            if(!field){if(moon.intensity!=0f)moon.intensity=0f;if(moon.enabled)moon.enabled=false;}
            view.clearColorMode=field&&!sealedSky?HDAdditionalCameraData.ClearColorMode.Sky:HDAdditionalCameraData.ClearColorMode.Color;
            view.backgroundColorHDR=field?Color.black:new Color(.018f,.023f,.031f);
            bool workingRoom=!field&&!powerless&&!storeNight;
            // PhysicalSky aerial perspective is independent of volumetric/analytic
            // fog. On both render paths, a heavily overcast night can scatter old
            // daylight immediately after a clock/weather seek. Temporarily represent
            // the fully dark transition with authored dark HDR radiance while the
            // sky cache settles, or continuously during heavy overcast. Clear weather
            // restores the actual PBR lunar disc after the one transition deadline.
            // Only a clock cut into dark twilight can use this temporary fallback;
            // ordinary dusk/day, covered optics and native ray hits are not replaced.
            bool ordinaryDarkNight=field&&!indoor&&fullVaultShadow<=0f&&darkness>.94f;
            if(ordinaryDarkNight&&!wasOrdinaryDarkNight)skyReadyAt=Time.unscaledTime+2.5f;
            wasOrdinaryDarkNight=ordinaryDarkNight;
            bool heavyCloud=clearMoon<.55f;
            bool useNightSkyFallback=field&&!indoor&&fullVaultShadow<=0f&&
                ((heavyCloud&&darkness>.72f)||(ordinaryDarkNight&&Time.unscaledTime<skyReadyAt)||
                 (solarHeight<=0f&&darkness>.5f&&Time.unscaledTime<seekDuskSkyUntil));
            bool nightSkyChanged=nightSkyFallback!=useNightSkyFallback;
            nightSkyFallback=useNightSkyFallback;
            // Do not sample stale noon sky radiance when the protected fallback changes
            // to physical sky, nor on clock seeks, world/rail transitions or RT resets.
            if(nightSkyChanged||skyCut||undergroundSkyChanged||inField!=field)
                nightCloudProbeReadyAt=Time.unscaledTime+NightCloudReadability.SettleSeconds;
            sky.atmosphericScattering.Override(!nightSkyFallback);
            env.skyType.Override(field&&!sealedSky?
                SkySettings.GetUniqueID(nightSkyFallback?typeof(HDRISky):typeof(PhysicallyBasedSky)):
                SkySettings.GetUniqueID(typeof(GradientSky)));
            roomAmbient.exposure.Override(sealedSky?-12f:workingRoom?4.7f:-5f);
            if(!field){
                horizonDiffuse.enabled=false;

                roomBounce.enabled=workingRoom;
                if(workingRoom){roomBounce.color=Color.white;roomBounce.colorTemperature=6500f;roomBounce.intensity=33f;}
            }
            // Few lit pixels and teleports make screen-space hits unreliable underground. The local cube
            // and diffuse hemisphere remain available; field lighting retains SSR/SSGI exactly as before.
            gi.enable.Override(field);ssr.enabled.Override(field);ssr.enabledTransparent.Override(field);
            ao.intensity.overrideState=!field; ao.temporalAccumulation.Override(field);

            // The fallback radiance represents full dark overcast; physical fog and direct moon/torch scattering remain.
            clouds.enable.Override(field&&!sealedSky&&!nightSkyFallback);
            clouds.densityMultiplier.Override(Mathf.Lerp(.72f,.24f,cloudClear));
            clouds.shapeFactor.Override(Mathf.Lerp(.84f,.90f,cloudClear));
            // Night clouds reflect restrained moonlight rather than a noon-white billow.
            clouds.sunLightDimmer.Override(Mathf.Lerp(1f,.30f,darkness)*Mathf.Lerp(1f,.65f,duskGrade));
            clouds.shadowOpacity.Override(Mathf.Lerp(.42f,.08f,skyGate));
            // Do not use the stale daytime sky mip as the night haze background.
            // Volumetric RGB albedo controls coloured scattering, not sky brightness.
            bool nightHaze=field && (nightSkyFallback||darkness>.94f);
            // Dry enclosed vault air should not contain the bright exterior haze
            // when the eye adapts to its low indoor light. Only its actual cavity
            // weight changes these private camera fog parameters.
            fog.colorMode.Override(field&&!nightHaze&&fullVaultShadow<.999f?FogColorMode.SkyColor:FogColorMode.ConstantColor);
            var unsealedFogColor=nightHaze?NightHorizon.linear*.095f:new Color(.14f,.155f,.18f);
            var unsealedFogAlbedo=Color.Lerp(Color.white,NightFogAlbedo,darkness);
            fog.color.Override(Color.Lerp(unsealedFogColor,new Color(.009f,.010f,.012f),fullVaultShadow));
            fog.albedo.Override(Color.Lerp(unsealedFogAlbedo,unsealedFogAlbedo*.10f,fullVaultShadow));
            var fieldFogTint=Color.Lerp(Color.white,RustMorningLight.HazeSkyTint,morning);
            float horizon=Mathf.Lerp(275f,Mathf.Clamp(far*1.1f,620f,950f),cloudClear);
            float dayPath=Mathf.Lerp(horizon,Mathf.Lerp(105f,RustMorningLight.FogMeanFreePath,clear),morning);
            CurrentUnsealedFogMeanFreePath=field?Mathf.Lerp(dayPath,Mathf.Lerp(80f,120f,clearMoon),darkness):(isStore?95f:150f);
            fog.meanFreePath.Override(Mathf.Lerp(CurrentUnsealedFogMeanFreePath,4000f,fullVaultShadow));
            fog.maximumHeight.Override(Mathf.Lerp(Mathf.Lerp(175f,RustMorningLight.FogHeight,morning),92f,darkness));
            fog.depthExtent.Override(field?Mathf.Lerp(250f,RustMorningLight.FogDepth,morning):78f);
            // A fully overcast sky allows one stop of extra dark adaptation.
            // Do not change indoor/sealed-cargo/rail optics or the clear-sky tune.
            float cloudNightReadability=field&&!indoor&&fullVaultShadow<=0f?
                Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.72f,1f,darkness))*Mathf.InverseLerp(.55f,0f,clearMoon):0f;
            float ev;
            if(field)
            {
                Quaternion solarRotation=Quaternion.LookRotation(ray,Vector3.up);if(key.transform.rotation!=solarRotation)key.transform.rotation=solarRotation;
                float visibility=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(solarHeight/.06975647f));
                // Independent orbital rotation passes directly overhead at midnight, rather
                // than LookRotation with a collinear up vector that can snap the shadow roll.
                Quaternion lunarRotation=RustMorningLight.MoonRotation(permanentTwilight?RustMorningLight.MoonReferenceTime:t);
                if(moon.transform.rotation!=lunarRotation)moon.transform.rotation=lunarRotation;
                float lunarHeight=-moon.transform.forward.y;
                float moonVisibility=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(lunarHeight/.105f));
                // DX11/RT-off has no fresh ray-traced bounce in the shadow of dense trees.
                // A subdued diffuse-only hemisphere preserves silhouettes there without
                // reopening daylight exposure or introducing a fictitious second sun.
                // Diffuse sky fill is independent of the portion of the forest
                // still on screen. Crossfade through the gap between the two orbits.
                float nightFill=Mathf.Lerp(.26f,.68f,clearMoon);
                float rtBlend=nightRays?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,1f,darkness)):0;
                float nocturnalFill=darkness*Mathf.Lerp(nightFill,Mathf.Lerp(.14f,.29f,clearMoon),rtBlend)
                    +twilight*Mathf.Lerp(.22f,.43f,clearMoon)
                    +cloudNightReadability*Mathf.Lerp(.29f,.08f,rtBlend);
                float moonDisplay=moonVisibility*Mathf.Lerp(.26f,MoonDisplayReferenceLux,clearMoon);
                if(moon.intensity!=0f)moon.intensity=0f;
                bool moonVisible=moonDisplay>.0001f;if(moon.enabled!=moonVisible)moon.enabled=moonVisible;
                // Convert the former emission-mode disc's luminance to the zero-lux
                // Lambertian manual moon (full face, no flare). Only the sky consumes this tint.
                // Preserve 0.106 surface radiance per pixel while enlarging only the disk.
                float solidAngle=2f*Mathf.PI*(1f-Mathf.Cos(.58f*.5f*Mathf.Deg2Rad));
                float discScale=moonDisplay*Mathf.PI/(Mathf.Max(.000001f,solidAngle)*ManualMoonSunLux);
                Color moonTint=(MoonDiscTint.linear*MoonColor.linear*discScale).gamma;if(!hdMoon.surfaceTint.Equals(moonTint))hdMoon.surfaceTint=moonTint;
                // Weak diffuse sky fill is shared by the landscape, sleeves and held props.
                // Keep its exposed level independent of the moon orbit, view and RT mode.
                float nightEV=-3.50f+1.4f*Mathf.Log(Mathf.Max(.27f,lunarHeight)/.27f,2f)-cloudNightReadability;
                float minEV=Mathf.Lerp(1.85f,nightEV,darkness);
                float deepNight=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.24f,.62f,darkness));
                // More diffuse twilight after sunset, with exactly the same midnight and dawn anchors.
                float horizonTwilight=t>.5f?2.16f:1.73f;
                float skyReference=Mathf.Lerp(1.76f,2.24f,clearMoon)*Mathf.Lerp(1f,horizonTwilight,nightEdge);
                float skyFill=Mathf.Lerp(nocturnalFill,skyReference*Mathf.Pow(2f,minEV),deepNight);
                float naturalKelvin=day<.035f?8500f:Mathf.Lerp(Mathf.Lerp(6500f,5850f,clear),4250f,Mathf.Clamp01(dusk));
                float keyTemperature=Mathf.Lerp(naturalKelvin,6570f,morning);if(key.colorTemperature!=keyTemperature)key.colorTemperature=keyTemperature;
                // One chromatic adjustment at golden hour, not a warm tint multiplied by another warm temperature.
                bool useTemperature=morning<.999f;if(key.useColorTemperature!=useTemperature)key.useColorTemperature=useTemperature;
                Color keyColor=Color.Lerp(Color.white,RustMorningLight.SunColor,morning*Mathf.Lerp(.48f,1f,clear));if(!key.color.Equals(keyColor))key.color=keyColor;
                float lux=Mathf.Lerp(.6f,Mathf.Lerp(39000f,RustMorningLight.SunLux,clear),Mathf.Pow(day,2.4f))*Mathf.Lerp(1f,.34f,Mathf.Clamp01(dusk));
                lux=Mathf.Lerp(lux,RustMorningLight.SunLux*Mathf.Lerp(.60f,1f,clear),morning);
                // At dawn day is already near one. Ramp the first four degrees in stops:
                // a linear fraction of tens of thousands of lux jumps several EV in seconds.
                float sunLux=t<.5f&&visibility>0f&&visibility<1f?
                    Mathf.Pow(1f+lux,visibility)-1f:lux*visibility;
                if(key.intensity!=sunLux)key.intensity=sunLux;
                LightShadows wantedKeyShadows=!restoreTwilightShadows&&key.intensity>.001f?LightShadows.Soft:LightShadows.None;
                if(key.shadows!=wantedKeyShadows)key.shadows=wantedKeyShadows;
                // Compensate for lost diffuse sky at grazing incidence only.
                // Keep terrain eclipse out of the exposure calculation.
                bool bounceEnabled=!indoor&&skyTransmission>0&&(skyFill>0||key.intensity*skyGate>0);
                bool horizonEnabled=bounceEnabled&&(twilightExterior||deepNight>.001f);
                // At fixed twilight the old code disabled this light at the top and
                // immediately re-enabled it below every single frame. HDRP never
                // needed that registration churn, nor intermediate intensity writes.
                // Preserve the original sequence only for the baseline diagnostic.
                bool legacyLightWrites=SaveDisk.TestMode&&OriginalTwilightFillForCheck;
                if(legacyLightWrites){roomBounce.enabled=bounceEnabled;horizonDiffuse.enabled=bounceEnabled&&deepNight>.001f;}
                else{
                    if(roomBounce.enabled!=bounceEnabled)roomBounce.enabled=bounceEnabled;
                    if(horizonDiffuse.enabled!=horizonEnabled)horizonDiffuse.enabled=horizonEnabled;
                }
                if(bounceEnabled){
                    Color bounceColor=Color.Lerp(new Color(.84f,.89f,1f),Color.Lerp(MoonColor,new Color(.72f,.76f,.81f),.65f),darkness);
                    if(!roomBounce.color.Equals(bounceColor))roomBounce.color=bounceColor;
                    if(roomBounce.colorTemperature!=6500f)roomBounce.colorTemperature=6500f;
                    float diffuse=skyFill*skyTransmission;
                    float bounceLux=diffuse*Mathf.Lerp(1f,.75f,deepNight)
                        +key.intensity*skyGate*Mathf.Lerp(.075f,.035f,outdoorFade)*skyTransmission;
                    float horizonLux=diffuse*.65f*deepNight;
                    if(legacyLightWrites)roomBounce.intensity=bounceLux;
                    if(twilightExterior){
                        bounceLux=Mathf.Max(bounceLux,(key.intensity*.58f+2.5f)*skyTransmission);
                        horizonLux=bounceLux*.65f;
                        if(legacyLightWrites){roomBounce.intensity=bounceLux;horizonDiffuse.enabled=true;}
                        // Reallocate, rather than add, the pre-existing horizontal diffuse
                        // illuminance. Give the dusk-facing, shadow-casting lobe the direct
                        // share, retaining the remainder in the opposite ambient lobe.
                        if(restoreTwilightShadows){
                            float horizontal=bounceLux*Mathf.Sin(43f*Mathf.Deg2Rad)+
                                horizonLux*Mathf.Sin(58f*Mathf.Deg2Rad);
                            bounceLux=horizontal*TwilightDirectShare/Mathf.Sin(TwilightShadowElevation*Mathf.Deg2Rad);
                            horizonLux=horizontal*(1f-TwilightDirectShare)/Mathf.Sin(58f*Mathf.Deg2Rad);
                            // HDRP's native cloud integrator uses the shadow caster
                            // as its main sun even when that lobe does not illuminate
                            // the sky. Retain the former atmospheric solar strength
                            // instead of lighting clouds with the much stronger ground key.
                            float priorCloudGain=Mathf.Lerp(1f,.30f,darkness)*Mathf.Lerp(1f,.65f,duskGrade);
                            clouds.sunLightDimmer.Override(priorCloudGain*Mathf.Clamp01(key.intensity/Mathf.Max(.001f,bounceLux)));
                        }
                    }
                    if(roomBounce.intensity!=bounceLux)roomBounce.intensity=bounceLux;
                    if(horizonEnabled){
                        if(!horizonDiffuse.color.Equals(bounceColor))horizonDiffuse.color=bounceColor;
                        if(horizonDiffuse.intensity!=horizonLux)horizonDiffuse.intensity=horizonLux;
                    }
                }
                // Keep the accepted, clock/weather-only exposure curve. Do not brighten the
                // darker night by metering the now-zero lunar lux or lowering the exposure.
                float totalLux=Mathf.Max(.001f,key.intensity+moonDisplay+nocturnalFill);
                // The same photometric light looks too dark with the daytime grade at EV3.
                // A dark-adapted eye opens the exposure, accounting for the higher moon around
                // midnight, while indirect daylight history remains isolated below.
                ev=Mathf.Clamp(RustMorningLight.DaylightEV+Mathf.Log(totalLux/RustMorningLight.SunLux,2),
                    minEV,RustMorningLight.DaylightEV);
                // Meter for the shadowed facade as the low sun grazes the forest.
                if(!indoor)ev-=(RustMorningLight.DaylightEV-RustMorningLight.MorningEV)*morning;
                if(ordinaryExterior&&!nightVision)ev+=.8f*darkness+.35f*duskGrade*(1f-darkness);
                if(indoor) ev=Mathf.Min(ev,9.85f); // daylight through windows on above-ground playable research floors
            }
            else ev=isStore&&!powerless&&!storeNight?6.75f:powerless||storeNight?6.65f:6.1f;
            // The environment/probe capture is time-sliced, while exposure responds immediately.
            // Suppress any sunlit cached radiance before opening the exposure at dusk; otherwise
            // an already black sky can leave the ground and hands looking like broad daylight.
            float protect=field?Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.20f,0f,solarHeight)):0f;
            float exposureRatio=Mathf.Pow(2f,Mathf.Min(0f,ev-RustMorningLight.DaylightEV));
            float indirectSafe=Mathf.Lerp(1f,exposureRatio,Mathf.Max(protect,skyGate))*Mathf.Pow(1f-darkness,3f);
            // Screen-space and ray-traced miss paths must never reintroduce a
            // daylight sky cache after the eye has adapted to moonlight.
            gi.ambientProbeDimmer.Override(field?indirectSafe:1f);
            ssr.ambientProbeDimmer.Override(field?indirectSafe:1f);
            // At grazing light SSR can switch from a terrain hit to a bright sky
            // pixel simply by pitching the camera. Stop sky hits as it fades out.
            ssr.reflectSky.Override(!field||indirectSafe>.08f);
            // Native traced hits are freshly shaded with lamps/fire. Suppress stale probe
            // captures separately: zeroing all indirect lighting also kills real RTGI/RTR.
            float diffuseGain=nightRays?Mathf.Max(indirectSafe,.78f*darkness):indirectSafe;
            float specularGain=nightRays?Mathf.Max(indirectSafe,.94f*darkness):indirectSafe;
            // A sealed unbaked surface vault has no sky visibility through its roof.
            // Suppress leaking exterior probe/indirect light in this eye's private
            // volume only. Every Apply restores the exact original exterior factors
            // at zero weight; the actual outdoor sky, sun, moon, clouds and fog stay.
            // The open container receives real daylight through its door. Preserve
            // substantial indirect/probe light unlike a sealed vault; only limit the
            // sky probe leaking through its unbaked opaque walls.
            float vaultOpticalGain=field?Mathf.Lerp(1f,.02f,Mathf.Clamp01(vaultExposureWeight))*Mathf.Lerp(1f,.50f,CurrentCargoExposureWeight)*Mathf.Lerp(1f,.12f,CurrentRailWeight):1f;
            // At rail EV an old solar cubemap would be amplified up to roughly a
            // hundredfold. Suppress stale probe radiance during the transition;
            // keep local lamps and actual screen-space reflection hits enabled.
            float metroDiffuseGate=Mathf.Lerp(1f,.05f,CurrentCoveredMetroWeight);
            float metroProbeGate=Mathf.Lerp(1f,.002f,CurrentCoveredMetroWeight);
            float highSunAmbient=1.23f+.39f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.34f,.65f,solarHeight));
            ambient.indirectDiffuseLightingMultiplier.Override(field?Mathf.Lerp(highSunAmbient,RustMorningLight.Ambient,morning)*diffuseGain*vaultOpticalGain*metroDiffuseGate:.96f);
            ambient.reflectionLightingMultiplier.Override(field?specularGain*vaultOpticalGain:1f);
            ambient.reflectionProbeIntensityMultiplier.Override(field?indirectSafe*vaultOpticalGain*metroProbeGate:1f);
            float oldCloudProbe=field?indirectSafe:1f;
            bool enhanceNightClouds=field&&!indoor&&!sealedSky&&fullVaultShadow<=0f&&!(SaveDisk.TestMode&&QaDisableNightCloudEnhancement);
            CurrentNightCloudWeight=NightCloudReadability.Weight(enhanceNightClouds,clouds.enable.value&&!nightSkyFallback,darkness,
                Time.unscaledTime-Mathf.Max(nightCloudProbeReadyAt,skyReadyAt));
            // Restore the exact previous gain and tint at every day, interior, sky
            // transition or dense-overcast fallback. No new cloud layers, fog or lights.
            clouds.ambientLightProbeDimmer.Override(NightCloudReadability.Ambient(oldCloudProbe,CurrentNightCloudWeight,cloudClear));
            if(nightCloudRadiance!=null)nightCloudRadiance.Weight=CurrentNightCloudWeight;
            var coolCloudTint=new Color(NightCloudReadability.TintRed,NightCloudReadability.TintGreen,0f,originalCloudScatteringTint.a);
            clouds.scatteringTint.Override(CurrentNightCloudWeight>0f?
                Color.Lerp(originalCloudScatteringTint,coolCloudTint,CurrentNightCloudWeight):originalCloudScatteringTint);
            // Sky-coloured fog also samples a filtered environment. Preserve local scattering,
            // not the old sunlit cubemap's orange glow on a distant hillside.
            fog.tint.Override(field?Color.Lerp(fieldFogTint,MoonColor,darkness)*indirectSafe*vaultOpticalGain:Color.white);
            // HDRP's volumetric SH probe is separate from sky-tinted analytic fog, cloud
            // ambient and surface indirect multipliers above. Cached sunlit/overcast
            // radiance can light every fog voxel through the eye's dark adaptation.
            // Limit the outdoor probe on both APIs throughout dusk and night,
            // preserving direct lunar/punctual scattering and true
            // native surface RTGI/RTR. Sealed-room/cargo/rail adaptation is unchanged.
            float outdoorFogProtection=field&&!indoor?Mathf.Max(skyGate,darkness)*(1f-fullVaultShadow):0f;
            fog.globalLightProbeDimmer.Override(Mathf.Lerp(1f,indirectSafe,outdoorFogProtection));
            // Camera-only adaptation in the actual sealed V7 vault, independent
            // of power. The local optical seal above never changes outdoor lights.
            if(field&&vaultExposureWeight>0)ev=Mathf.Lerp(ev,ReclamationVaultEV,Mathf.Clamp01(vaultExposureWeight));
            float visionGain=nightVision?(field&&day>.5f?.4f:1.55f):0f;
            CurrentUnadaptedCargoEV=ev-visionGain;
            // Adapt a daylight eye to the dark cargo only. At night the outdoor eye
            // may already use lower EV; entering a container never makes it darker.
            if(CurrentCargoExposureWeight>0f)ev=Mathf.Lerp(ev,Mathf.Min(ev,FreightCargoEV),CurrentCargoExposureWeight);
            CurrentUnadaptedB2ExposureEV=ev-visionGain;
            // Only a camera physically inside the V8 B2 deck supplies a local EV.
            // Every other eye evaluation keeps exactly the baseline above.
            CurrentExpandedB2ExposureEV=!field&&indoor&&!float.IsNaN(expandedB2ExposureEV)?expandedB2ExposureEV:float.NaN;
            if(!float.IsNaN(CurrentExpandedB2ExposureEV))ev=CurrentExpandedB2ExposureEV;
            CurrentUnadaptedDepotEV=ev-visionGain;
            // Depot private eye adaptation only; leave V8 B2, V9 cargo/V7 vault,
            // exterior and all prior dungeons on their existing independent values.
            CurrentDepotExposureEV=!field&&indoor&&float.IsNaN(CurrentExpandedB2ExposureEV)&&!float.IsNaN(depotExposureEV)?depotExposureEV:float.NaN;
            if(!float.IsNaN(CurrentDepotExposureEV))ev=CurrentDepotExposureEV;
            // Adapt the actual local camera to coach/station lighting, not the world clock.
            if(CurrentRailWeight>0f)ev=Mathf.Lerp(ev,PassengerRailEV,CurrentRailWeight);
            ev-=visionGain;
            exposure.fixedExposure.Override(ev);
            // The camera accent is reserved for interiors.
            float handAccent=Mathf.Lerp(Mathf.Clamp(Mathf.Pow(2,ev-5f)*1.5f,.2f,60f),.012f,darkness);
            if(field&&!indoor)handAccent=0f;
            if(heldFill.intensity!=handAccent)heldFill.intensity=handAccent;
            bool handLightEnabled=handAccent>.00001f;if(heldFill.enabled!=handLightEnabled)heldFill.enabled=handLightEnabled;
            Color handColor=Color.Lerp(HandColor,MoonColor,darkness);if(!heldFill.color.Equals(handColor))heldFill.color=handColor;
            var pos=view.transform.position;
            int x=Mathf.FloorToInt(pos.x/56), z=Mathf.FloorToInt(pos.z/56), lightPhase=field?(darkness>.9f?0:(darkness>.02f||duskGrade>.02f)?1:2):3;
            bool lightChanged=inField!=field||phase!=lightPhase||seek||undergroundSkyChanged||nightSkyChanged;
            if(lightChanged && RenderPipelineManager.currentPipeline is HDRenderPipeline pipeline){
                // Only real cuts/fallback transitions, never view pitch or ordinary frames.
                // HDRP 17's public Reset invalidates stale camera-local post/fog/color history.
                if(skyCut||nightSkyChanged)HDCamera.GetOrCreate(view.GetComponent<Camera>()).Reset();
                pipeline.RequestSkyEnvironmentUpdate();
            }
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
            sectorStars?.Shutdown();
            sectorStars=null;
            nightCloudRadiance?.Shutdown();
            nightCloudRadiance=null;
            shatteredMoon?.Shutdown();
            shatteredMoon=null;
            terrainShadowLandscape?.SetDistantReliefSolarShadows(false);
            terrainShadowLandscape=null;
            if(nightBackdrop)Destroy(nightBackdrop);
            ReleaseProfile(nativeNightProfile); ReleaseProfile(p);
        }

        static void ReleaseProfile(VolumeProfile profile)
        {
            if(!profile)return;
            foreach(var c in profile.components)if(c)Destroy(c);
            Destroy(profile);
        }
    }
}
