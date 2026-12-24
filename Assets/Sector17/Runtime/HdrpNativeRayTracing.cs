using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    /// <summary>Native HDRP DXR availability and the live player's selection, not evidence that a ray hit a pixel.</summary>
    internal static class HdrpNativeRayTracing
    {
        static MonitorEffect owner;
        static bool requested;
        internal static bool Available => SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D12 &&
            SystemInfo.supportsRayTracingShaders && RenderPipelineManager.currentPipeline is HDRenderPipeline pipeline &&
            pipeline.rayTracingSupported;
        internal static bool Enabled => owner && requested && Available;
        internal static void Bind(MonitorEffect camera)
        {
            owner=camera;
            requested=SaveDisk.TestMode || PlayerPrefs.GetInt("s17.dxr",1)!=0;
            Configure(camera,requested);
        }

        internal static bool IsEnabledFor(MonitorEffect camera) => owner==camera && Enabled;

        internal static void Configure(MonitorEffect camera,bool on)
        {
            if(owner==camera)requested=on;
            // Inventory and isolated AA cameras can override their own frame without
            // changing the player's saved selection. HDRP sanitizes unsupported hardware.
            var hd=camera.GetComponent<HDAdditionalCameraData>();
            if(!hd)return;
            hd.customRenderingSettings=true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.RayTracing,on);
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.RayTracing]=true;
        }
    }
}
