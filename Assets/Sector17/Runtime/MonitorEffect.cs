using UnityEngine;

namespace Sector17
{
    internal sealed partial class MonitorEffect : MonoBehaviour
    {
        internal const int StandardWidth=0,MaxWidth=2560;
        internal static int ResolvedWidth(int source,int selected)=>selected<=0?source:Mathf.Min(source,Mathf.Clamp(selected,300,MaxWidth));
        internal int Pixels=StandardWidth;
        internal float Blink,Stress,Vhs;
        internal bool Helmet,PackFocus,NightVision,HudHidden;
        bool edgeAA=true;
        internal bool EdgeAA {get=>edgeAA;set{edgeAA=value;ApplyAA();}}
        UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData hd;
        UnityEngine.Rendering.HighDefinition.CustomPassVolume visorVolume;
        SectorVisorPass visor;
        void Awake(){
            var cam=GetComponent<Camera>();
            hd=cam.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
            if(!hd)hd=cam.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
            cam.allowMSAA=false;cam.allowDynamicResolution=false;hd.allowDynamicResolution=false;hd.dithering=false;ApplyAA();
            visorVolume=gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.CustomPassVolume>();
            visorVolume.injectionPoint=UnityEngine.Rendering.HighDefinition.CustomPassInjectionPoint.AfterPostProcess;
            visorVolume.targetCamera=cam;
            visor=new SectorVisorPass{ owner=this, name="Sector 17 | Field visor",
                targetColorBuffer=UnityEngine.Rendering.HighDefinition.CustomPass.TargetBuffer.Camera,
                targetDepthBuffer=UnityEngine.Rendering.HighDefinition.CustomPass.TargetBuffer.None};
            visorVolume.customPasses.Add(visor);
        }
        void ApplyAA(){
            if(!hd)return;
            // Orthographic instrument panels need stable texel edges without temporal jitter.
            hd.antialiasing=!edgeAA?UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.AntialiasingMode.None:
                GetComponent<Camera>().orthographic?UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing:
                UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            hd.TAAQuality=UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.TAAQualityLevel.Medium;
            hd.taaSharpenStrength=.16f;
        }
        void OnEnable(){if(visorVolume)visorVolume.enabled=true;}
        void OnDisable(){if(visorVolume)visorVolume.enabled=false;}
        void OnDestroy(){if(visorVolume)Destroy(visorVolume);}
    }
}
