using UnityEngine;
using UnityEngine.Rendering;
using Accel = UnityEngine.Rendering.RayTracingAccelerationStructure;

namespace Sector17
{
    internal sealed partial class MonitorEffect
    {
        internal Light Sun, Torch;
        internal bool River;
        internal bool ProbeRiver;
        internal int ReflectedPixels { get; private set; }
        internal bool UseRays;
        internal bool CanTrace => trace!=null;
        internal bool HasRayScene => world!=null;
        internal bool RayFrameVerified { get; private set; }
        Camera view;
        Material trace;
        Accel world;
        bool probe;
        int rayFrame;
        float nextSearch;
        Light nearest;

        void Awake()
        {
            view=GetComponent<Camera>();
            probe=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-check")>=0;
            var shader=SystemInfo.supportsInlineRayTracing ? Resources.Load<Shader>("Sector17/ContactRays") : null;
            if(shader!=null && shader.isSupported)
                trace=new Material(shader);
            UseRays=CanTrace && (probe || PlayerPrefs.GetInt("s17.dxr",1)!=0);
            Debug.Log($"Sector 17 lighting | {SystemInfo.graphicsDeviceType} | inline DXR {SystemInfo.supportsInlineRayTracing} | shader {CanTrace} | active {UseRays}");
        }

        Vector4 PointSource()
        {
            if(Torch!=null && Torch.isActiveAndEnabled) return LampVector(Torch);
            if(Sun!=null && Sun.isActiveAndEnabled) return Vector4.zero;
            if(Time.unscaledTime>=nextSearch)
            {
                nextSearch=Time.unscaledTime+.33f;
                nearest=null;
                float best=float.PositiveInfinity;
                foreach(var lamp in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if(!lamp.isActiveAndEnabled || lamp.type!=LightType.Point ||
                       (lamp.cullingMask&1)==0 || lamp.intensity<.1f) continue;
                    Vector3 delta=lamp.transform.position-transform.position;
                    float score=delta.sqrMagnitude/Mathf.Max(.2f,lamp.intensity);
                    if(score>=best || delta.sqrMagnitude>lamp.range*lamp.range*2.25f) continue;
                    best=score;
                    nearest=lamp;
                }
            }
            return nearest!=null && nearest.isActiveAndEnabled ? LampVector(nearest) : Vector4.zero;
        }

        static Vector4 LampVector(Light lamp)
        {
            var p=lamp.transform.position;
            return new Vector4(p.x,p.y,p.z,lamp.range);
        }

        RenderTexture Trace(RenderTexture source,int width,int height)
        {
            material.SetFloat("_Traced",0);
            if(!CanTrace || !UseRays)
            {
                ReleaseWorld();
                return null;
            }
            if(world==null)
            {
                // Exclude the portrait, equipment studio and camera-relative sleeves from world shadows.
                var settings=new Accel.Settings(Accel.ManagementMode.Automatic,Accel.RayTracingModeMask.Everything,
                    view.cullingMask & ~((1<<11)|(1<<28)|(1<<30)));
                world=new Accel(settings);
            }
            world.Build();
            uint count=world.GetInstanceCount();
            if(probe) rayFrame++;
            if(count==0) return null;
            Shader.SetGlobalRayTracingAccelerationStructure("_SectorScene",world);
            // Resolve the visibility buffer at a capped width even on high-resolution visors.
            if(width>960){height=Mathf.Max(1,Mathf.RoundToInt(height*960f/width));width=960;}
            float slope=Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            
            trace.SetVector("_SourceSize",new Vector4(source.width,source.height,0,0));
            trace.SetVector("_StepUV",new Vector4(1f/width,1f/height,0,0));
            Vector4 pos=transform.position;
            pos.w=River?SketchRegion.WaterLevel+.008f:-10000;
            trace.SetVector("_CameraOrigin",pos);
            trace.SetVector("_EyeRay",transform.forward);
            trace.SetVector("_RightRay",transform.right*(slope*view.aspect));
            trace.SetVector("_UpRay",transform.up*slope);
            Vector4 sun=Vector4.zero;
            if(Sun!=null && Sun.isActiveAndEnabled)
            {
                sun=-Sun.transform.forward; sun.w=Mathf.Clamp01(Sun.intensity);
            }
            trace.SetVector("_SolarRay",sun);
            trace.SetVector("_LocalRay",PointSource());
            var mask=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            mask.filterMode=FilterMode.Point;
            mask.wrapMode=TextureWrapMode.Clamp;
            Graphics.Blit(source,mask,trace,0);
            material.SetTexture("_Visibility",mask);
            material.SetFloat("_Traced",1);
            if(probe && ((!RayFrameVerified && rayFrame%32==3) || ProbeRiver))
            {
                var old=RenderTexture.active;
                RenderTexture.active=mask;
                var pixels=new Texture2D(width,height,TextureFormat.RGBA32,false,true);
                pixels.ReadPixels(new Rect(0,0,width,height),0,0);
                var data=pixels.GetRawTextureData<Color32>();
                int shadowed=0,clear=0,hits=0,wet=0;
                foreach(var pixel in data)
                {
                    if(pixel.r<251 && pixel.r>130) shadowed++;
                    if(pixel.r==255) clear++;
                    if(pixel.a>3) wet++;
                    if(pixel.a>3 && pixel.g>0) hits++;
                }
                if(ProbeRiver)
                {
                    Debug.Log($"Sector 17 DXR | water geometry hits {wet} | reflection hits with visible colour {hits} | camera {pos}");
                    ReflectedPixels=hits;
                    ProbeRiver=false;
                }
                RenderTexture.active=old;
                Destroy(pixels);
                if(!RayFrameVerified) RayFrameVerified=shadowed>300 && clear>100;
                Debug.Log($"Sector 17 DXR | {count} instances | {shadowed} occluded, {clear} clear | verified {RayFrameVerified}");
            }
            return mask;
        }
        void ReleaseWorld()
        {
            if(probe) RayFrameVerified=false;
            world?.Release();
            world=null;
        }
    }
}
