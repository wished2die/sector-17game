using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.Experimental.Rendering;

namespace Sector17
{
    internal sealed partial class MonitorEffect
    {
        // Legacy inline ray tracer depended on the Built-in camera's implicit G-buffer.
        // HDRP lighting owns AO/reflections/contact shadows. These are compatibility
        // capability fields, not fabricated GPU evidence for the old DXR regression.
        internal Light Sun,Torch;
        internal bool River,ProbeRiver,UseRays;
        internal int ReflectedPixels=>0;
        internal bool CanTrace=>false;
        internal bool HasRayScene=>false;
        internal bool RayFrameVerified=>false;
    }

    [System.Serializable]
    internal sealed class SectorVisorPass : CustomPass
    {
        [System.NonSerialized] internal MonitorEffect owner;
        Material mat; RTHandle copy;int lastW,lastH;
        static readonly int State=Shader.PropertyToID("_S17Visor"),Size=Shader.PropertyToID("_S17Viewport"),
            Source=Shader.PropertyToID("_S17Source"),SourceSize=Shader.PropertyToID("_S17SourceSize"),Focus=Shader.PropertyToID("_S17Focus");
        protected override void Setup(ScriptableRenderContext renderContext,CommandBuffer cmd){
            var s=Resources.Load<Shader>("Sector17/Monitor");
            if(s && s.isSupported)mat=CoreUtils.CreateEngineMaterial(s);
            else Debug.LogError("Sector 17 | HDRP field visor shader missing or unsupported");
        }
        protected override void Execute(CustomPassContext ctx){
            if(!owner || !mat || ctx.hdCamera.camera!=owner.GetComponent<Camera>())return;
            int w=ctx.hdCamera.actualWidth,h=ctx.hdCamera.actualHeight;
            if(w<1||h<1)return;
            int subW=MonitorEffect.ResolvedWidth(w,owner.Pixels);bool needsSource=owner.PackFocus||owner.NightVision||subW<w;
            if(!needsSource && !owner.Helmet && owner.Blink<=0 && owner.Stress<=0)return;
            var pb=ctx.propertyBlock;
            pb.SetVector(State,new Vector4(Mathf.Clamp01(owner.Blink),Mathf.Clamp01(owner.Stress),owner.Helmet?1:0,owner.NightVision?1:0));
            pb.SetVector(Size,new Vector4(w,h,1f/w,1f/h));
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
        internal static Light StudioLamp(Light light,float strength){
            var hd=light.GetComponent<HDAdditionalLightData>();
            if(!hd)hd=light.gameObject.AddComponent<HDAdditionalLightData>();
            hd.SetLightLayer((UnityEngine.Rendering.HighDefinition.RenderingLayerMask)StudioLayer,
                             (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)StudioLayer);
            // Studio deliberately bypasses world exposure. At 3-4m these give a few lux, not outdoor EV13.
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
        internal static void SetupStudio(Camera cam,bool aaTest=false){
            var hd=Data(cam);hd.clearColorMode=HDAdditionalCameraData.ClearColorMode.Color;
            hd.backgroundColorHDR=cam.backgroundColor;hd.volumeLayerMask=0;hd.allowDynamicResolution=false;hd.dithering=false;
            hd.customRenderingSettings=true;Set(hd,FrameSettingsField.AtmosphericScattering,false);
            Set(hd,FrameSettingsField.Volumetrics,false);Set(hd,FrameSettingsField.ExposureControl,false);
            Set(hd,FrameSettingsField.SkyReflection,false);Set(hd,FrameSettingsField.ReflectionProbe,false);Set(hd,FrameSettingsField.LightLayers,true);Set(hd,FrameSettingsField.Postprocess,aaTest);Set(hd,FrameSettingsField.CustomPass,aaTest);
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
