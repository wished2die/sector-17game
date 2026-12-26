using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.Experimental.Rendering;

namespace Sector17
{
    internal sealed partial class MonitorEffect
    {
        // The visor is independent of HDRP's native ray tracer.
        internal Light Sun,Torch;
        internal bool River;
        internal bool CanTrace=>HdrpNativeRayTracing.Available;
        internal bool UseRays {get=>HdrpNativeRayTracing.IsEnabledFor(this);set=>HdrpNativeRayTracing.Configure(this,value);}
    }

    [System.Serializable]
    internal sealed class SectorVisorPass : CustomPass
    {
        [System.NonSerialized] internal MonitorEffect owner;
        Material mat; RTHandle copy;int lastW,lastH;
        static readonly int State=Shader.PropertyToID("_S17Visor"),Size=Shader.PropertyToID("_S17Viewport"),
            Source=Shader.PropertyToID("_S17Source"),SourceSize=Shader.PropertyToID("_S17SourceSize"),Focus=Shader.PropertyToID("_S17Focus"),Vhs=Shader.PropertyToID("_S17Vhs");
        protected override void Setup(ScriptableRenderContext renderContext,CommandBuffer cmd){
            var s=Resources.Load<Shader>("Sector17/Monitor");
            if(s && s.isSupported)mat=CoreUtils.CreateEngineMaterial(s);
            else Debug.LogError("Sector 17 | HDRP field visor shader missing or unsupported");
        }
        protected override void Execute(CustomPassContext ctx){
            if(!owner || !mat || ctx.hdCamera.camera!=owner.GetComponent<Camera>())return;
            int w=ctx.hdCamera.actualWidth,h=ctx.hdCamera.actualHeight;
            if(w<1||h<1)return;
            int subW=MonitorEffect.ResolvedWidth(w,owner.Pixels);float vhs=owner.HudHidden?0:owner.Vhs;
            bool helmet=owner.Helmet&&!owner.HudHidden;
            bool needsSource=owner.PackFocus||owner.NightVision||subW<w||vhs>0;
            if(!needsSource && !helmet && owner.Blink<=0 && owner.Stress<=0)return;
            var pb=ctx.propertyBlock;
            pb.SetVector(State,new Vector4(Mathf.Clamp01(owner.Blink),Mathf.Clamp01(owner.Stress),helmet?1:0,owner.NightVision?1:0));
            pb.SetVector(Size,new Vector4(w,h,1f/w,1f/h));
            pb.SetFloat(Vhs,Mathf.Clamp01(vhs));
            if(needsSource){
                if(owner.PackFocus)subW=Mathf.Max(1,subW/2);
                int subH=Mathf.Max(1,Mathf.RoundToInt((float)subW*h/w));
                if(copy==null||lastW!=subW||lastH!=subH){
                    copy?.Release();copy=RTHandles.Alloc(subW,subH,slices:TextureXR.slices,dimension:TextureXR.dimension,
                        colorFormat:GraphicsFormat.R16G16B16A16_SFloat,filterMode:FilterMode.Bilinear,name:"Sector17_VisorInput");
                    lastW=subW;lastH=subH;
                }
                CustomPassUtils.Copy(ctx,ctx.cameraColorBuffer,copy);
                pb.SetTexture(Source,copy.rt);pb.SetVector(SourceSize,new Vector4(subW,subH,1f/subW,1f/subH));
                pb.SetFloat(Focus,owner.PackFocus?1:0);
                CoreUtils.SetRenderTarget(ctx.cmd,ctx.cameraColorBuffer);
            }
            CoreUtils.DrawFullScreen(ctx.cmd,mat,pb,needsSource?1:0);
        }
        protected override void Cleanup(){CoreUtils.Destroy(mat);mat=null;copy?.Release();copy=null;}
    }

    internal static class SectorCapture
    {
        internal const uint StudioLayer=1u<<6;
        const int StudioVolumeLayer=30;
        static VolumeProfile studioProfile;
        // Layer25 is unused by production world29, PlayerHead26, studio30 or ordinary cameras.
        // Optics use their own sensor sensitivity; the actual world lights/exposure do not change.
        const int WorldOpticExposureLayer=25;
        internal const int WorldOpticExposureMask=1<<WorldOpticExposureLayer;
        internal const float WorldOpticEV=2.15f;
        const string WorldOpticExposureNode="CCTV | private low-light sensor exposure";
        static VolumeProfile worldOpticProfile;

        static void SetWorldOpticSensor(Camera cam,HDAdditionalCameraData source,HDAdditionalCameraData hd)
        {
            int worldMask=source.volumeLayerMask.value;
            if((worldMask&WorldOpticExposureMask)!=0)
                throw new System.InvalidOperationException("The player's world volume mask cannot contain the private CCTV exposure layer.");
            if(!worldOpticProfile)
            {
                worldOpticProfile=ScriptableObject.CreateInstance<VolumeProfile>();
                worldOpticProfile.name="CCTV fixed low-light sensor EV 2.15";
                worldOpticProfile.hideFlags=HideFlags.HideAndDontSave;
                var exposure=worldOpticProfile.Add<Exposure>(true);
                exposure.mode.Override(ExposureMode.Fixed);
                // Fixed mode ignores compensation. 6.10 -> 2.15 EV is a real ~4-stop
                // sensor exposure increase, not a second light or a brightened screenshot.
                exposure.fixedExposure.Override(WorldOpticEV);
            }
            // All opted-in lenses share one immutable tiny profile. Each registered Volume
            // lives under its real Camera and unregisters automatically on camera destruction.
            var node=cam.transform.Find(WorldOpticExposureNode);
            if(!node)
            {
                var obj=new GameObject(WorldOpticExposureNode);obj.layer=WorldOpticExposureLayer;
                node=obj.transform;node.SetParent(cam.transform,false);
            }
            var volume=node.GetComponent<Volume>();if(!volume)volume=node.gameObject.AddComponent<Volume>();
            volume.isGlobal=true;volume.priority=80f;volume.weight=1f;volume.sharedProfile=worldOpticProfile;
            hd.volumeLayerMask=worldMask|WorldOpticExposureMask;
        }

        static void SetPhotoExposure(Camera cam,HDAdditionalCameraData hd)
        {
            // A zero Volume mask still inherits the HDRP DefaultSettingsVolumeProfile:
            // its HDRI sky is EV +11. SkyReflection alone does not remove diffuse sky SH.
            // Keep the transfer function private to the photo camera. The world, CCTV
            // and AA-test cameras never use this profile or these exposure values.
            if(!studioProfile){
                studioProfile=ScriptableObject.CreateInstance<VolumeProfile>();
                studioProfile.name="Inventory studio | fixed photographic exposure";
                studioProfile.hideFlags=HideFlags.HideAndDontSave;
                var env=studioProfile.Add<VisualEnvironment>();
                env.skyType.Override(0);env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
                var indirect=studioProfile.Add<IndirectLightingController>();
                indirect.indirectDiffuseLightingMultiplier.Override(0);
                indirect.reflectionLightingMultiplier.Override(0);
                var exposure=studioProfile.Add<Exposure>();
                exposure.mode.Override(ExposureMode.Fixed);exposure.fixedExposure.Override(-.65f);
                studioProfile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            }
            cam.gameObject.layer=StudioVolumeLayer;
            var volume=cam.gameObject.AddComponent<Volume>();
            volume.isGlobal=true;volume.priority=100;volume.sharedProfile=studioProfile;
            hd.volumeLayerMask=1<<StudioVolumeLayer;
            hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;
            Set(hd,FrameSettingsField.ExposureControl,true);
            Set(hd,FrameSettingsField.Postprocess,true);
            Set(hd,FrameSettingsField.Tonemapping,true);
            Set(hd,FrameSettingsField.Bloom,false);Set(hd,FrameSettingsField.MotionBlur,false);
            Set(hd,FrameSettingsField.DepthOfField,false);Set(hd,FrameSettingsField.FilmGrain,false);
            Set(hd,FrameSettingsField.AdaptiveProbeVolume,false);Set(hd,FrameSettingsField.SSGI,false);
        }

        internal static Light StudioLamp(Light light,float strength){
            var hd=light.GetComponent<HDAdditionalLightData>();
            if(!hd)hd=light.gameObject.AddComponent<HDAdditionalLightData>();
            hd.SetLightLayer((UnityEngine.Rendering.HighDefinition.RenderingLayerMask)StudioLayer,
                             (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)StudioLayer);
            // A broad source gives polished metal a readable highlight without boosting world lighting.
            hd.shapeRadius=.65f;
            light.lightUnit=LightUnit.Candela;light.intensity=strength*15f;hd.volumetricDimmer=0;
            return light;
        }
        internal static HDAdditionalCameraData Data(Camera cam){
            var hd=cam.GetComponent<HDAdditionalCameraData>();return hd?hd:cam.gameObject.AddComponent<HDAdditionalCameraData>();
        }
        static void Set(HDAdditionalCameraData hd,FrameSettingsField field,bool on){
            hd.renderingPathCustomFrameSettings.SetEnabled(field,on);
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field]=true;
        }
        /// <summary>Real remote optics use the same world exposure/lighting volume as the player,
        /// not HDRP's default studio/daylight volume. The remote lens is its own anchor; no player visor
        /// or temporal lens effects are copied. This method never moves a lens or reports observation.</summary>
        internal static HDAdditionalCameraData SetupWorldOptic(Camera cam,Camera gameplay)
        {
            if(!cam||!gameplay)throw new System.ArgumentException("World optic requires actual gameplay and remote cameras.");
            var source=Data(gameplay);var hd=Data(cam);
            cam.allowHDR=true;cam.clearFlags=CameraClearFlags.SolidColor;
            hd.clearColorMode=HDAdditionalCameraData.ClearColorMode.Color;
            hd.backgroundColorHDR=cam.backgroundColor;
            SetWorldOpticSensor(cam,source,hd);
            hd.volumeAnchorOverride=cam.transform;
            hd.allowDynamicResolution=false;hd.dithering=false;
            hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;
            hd.customRenderingSettings=true;
            Set(hd,FrameSettingsField.ExposureControl,true);
            Set(hd,FrameSettingsField.Postprocess,true);
            Set(hd,FrameSettingsField.Tonemapping,true);
            Set(hd,FrameSettingsField.CustomPass,false);
            Set(hd,FrameSettingsField.MotionBlur,false);
            Set(hd,FrameSettingsField.DepthOfField,false);
            Set(hd,FrameSettingsField.FilmGrain,false);
            return hd;
        }

        internal static void SetupStudio(Camera cam,bool aaTest=false){
            var hd=Data(cam);hd.clearColorMode=HDAdditionalCameraData.ClearColorMode.Color;
            hd.backgroundColorHDR=cam.backgroundColor;hd.volumeLayerMask=0;hd.allowDynamicResolution=false;hd.dithering=false;
            hd.customRenderingSettings=true;Set(hd,FrameSettingsField.RayTracing,false);
            Set(hd,FrameSettingsField.AtmosphericScattering,false);
            Set(hd,FrameSettingsField.Volumetrics,false);Set(hd,FrameSettingsField.ExposureControl,false);
            Set(hd,FrameSettingsField.SkyReflection,false);Set(hd,FrameSettingsField.ReflectionProbe,false);Set(hd,FrameSettingsField.LightLayers,true);Set(hd,FrameSettingsField.Postprocess,aaTest);Set(hd,FrameSettingsField.CustomPass,aaTest);
            if(!aaTest)SetPhotoExposure(cam,hd);
        }
        internal static void Render(Camera cam,RenderTexture destination){
            if(!destination)throw new System.ArgumentNullException(nameof(destination));
            var request=new RenderPipeline.StandardRequest{ destination=destination };
            if(!RenderPipeline.SupportsRenderRequest(cam,request))
                throw new System.NotSupportedException("Active render pipeline does not support Sector 17 camera RenderPipeline.StandardRequest");
            var old=cam.targetTexture;
            try{cam.targetTexture=destination;RenderPipeline.SubmitRenderRequest(cam,request);}
            finally{cam.targetTexture=old;}
        }
    }
}
