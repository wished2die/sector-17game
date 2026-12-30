using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string TwilightShadowTag="TWILIGHT_SHADOW ";
        IEnumerator VerifyTwilightShadows()
        {
            if(!SaveDisk.TestMode||started||LegacyDayCycle||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){
                Check(false,TwilightShadowTag+"requires the shipping fixed twilight path in a real disposable world");yield break;
            }
            string before=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","TwilightShadow-"+Guid.NewGuid().ToString("N"));
            string folder=Environment.GetEnvironmentVariable("SECTOR17_TWILIGHT_SHADOW_QA_OUTPUT")??Path.Combine(Application.temporaryCachePath,"PlayerCheck","TwilightShadow");
            Directory.CreateDirectory(folder);
            GameObject rig=null;Material matte=null;RenderTexture target=null;Texture2D image=null;
            Action restore=null;bool ran=landscapeRun;
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                if(!OpenWildFixture(1,781433)){Check(false,TwilightShadowTag+"world startup");yield break;}
                landscapeRun=true;weatherOverride=1;UpdateAmbience();
                var casterLight=s17Lighting.TwilightShadowKey;var diffuse=s17Lighting.TwilightAmbientLobe;
                var moon=Array.Find(s17Lighting.GetComponentsInChildren<Light>(true),l=>l.name.IndexOf("moonlight",StringComparison.OrdinalIgnoreCase)>=0);
                var actual=sun.GetComponent<HDAdditionalLightData>();var shadow=casterLight.GetComponent<HDAdditionalLightData>();
                var solarRotation=sun.transform.rotation;var lunarRotation=moon.transform.rotation;float originalClock=clock;
                float ev=s17Lighting.CurrentExposureEV;var runtime=s17Lighting.GetComponent<Volume>().sharedProfile;runtime.TryGet<PhysicallyBasedSky>(out var sky);
                float skyEV=sky.exposure.value, sunLux=sun.intensity;
                float Horizontal()=>sun.intensity*Mathf.Max(0,-sun.transform.forward.y)+
                    casterLight.intensity*Mathf.Max(0,-casterLight.transform.forward.y)+
                    diffuse.intensity*Mathf.Max(0,-diffuse.transform.forward.y);
                float fixedEnergy=Horizontal();
                Check(casterLight.enabled&&casterLight.shadows==LightShadows.Soft&&sun.shadows==LightShadows.None&&diffuse.shadows==LightShadows.None&&
                    !shadow.interactsWithSky&&!shadow.useRayTracedShadows&&shadow.shadowUpdateMode==ShadowUpdateMode.EveryFrame,
                    TwilightShadowTag+"one native shadow-map directional affects the real world, with the old sun still serving the sky");
                Check(Vector3.Dot(Vector3.ProjectOnPlane(casterLight.transform.forward,Vector3.up).normalized,
                    Vector3.ProjectOnPlane(sun.transform.forward,Vector3.up).normalized)>.99999f,
                    TwilightShadowTag+"shadow direction uses the fixed sunset azimuth");
                Check(Vector3.Dot(Vector3.ProjectOnPlane(casterLight.transform.forward,Vector3.up).normalized,
                    Vector3.ProjectOnPlane(diffuse.transform.forward,Vector3.up).normalized)<-.99999f,
                    TwilightShadowTag+"ambient lobe comes from the opposite azimuth, keeping the shadowed face readable");
                s17Lighting.OriginalTwilightFillForCheck=true;UpdateAmbience();float oldEnergy=Horizontal();
                Check(Mathf.Abs(fixedEnergy-oldEnergy)<.0025f*Mathf.Max(1f,oldEnergy)&&Mathf.Abs(sunLux-sun.intensity)<.00001f&&
                    sky.exposure.value==skyEV&&s17Lighting.CurrentExposureEV==ev&&sun.transform.rotation==solarRotation&&moon.transform.rotation==lunarRotation&&
                    clock==originalClock&&!Night&&moon.enabled&&moon.intensity==0,
                    TwilightShadowTag+"same horizontal illuminance, celestial moon/sky/sun, camera exposure, fixed clock; old="+oldEnergy.ToString("F4")+" new="+fixedEnergy.ToString("F4"));
                s17Lighting.OriginalTwilightFillForCheck=false;UpdateAmbience();
                // Native camera stages. Capture the ordinary production world first,
                // using all configured graphics features and natural HDRP exposure.
                var cam=eye;var hd=SectorCapture.Data(cam);
                Vector3 overlook=world.Base+new Vector3(110f,0f,20f);
                overlook.y=world.Height(overlook.x,overlook.z)+20f;world.LoadAround(overlook,true);Physics.SyncTransforms();Teleport(overlook,90f);
                pitch=-12f;eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
                var playerPos=cam.transform.position;var playerRot=cam.transform.rotation;
                UpdateAmbience();
                const int w=1280,h=720;
                target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
                image=new Texture2D(w,h,TextureFormat.RGB24,false);
                var prior=RenderTexture.active;
                Color32[] ReadFrame(string file)
                {
                    if(RenderTexture.active!=target)RenderTexture.active=target;
                    try{
                        image.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);image.Apply(false);
                        if(file!=null)File.WriteAllBytes(Path.Combine(folder,file),image.EncodeToPNG());
                        return image.GetPixels32();
                    }finally{RenderTexture.active=prior;}
                }
                for(int mode=0;mode<2;mode++){
                    s17Lighting.OriginalTwilightFillForCheck=mode==0;UpdateAmbience();
                    for(int i=0;i<32;i++){world.TickStreamVisualFrame(pawn.position);SectorCapture.Render(cam,target);yield return null;}
                    ReadFrame(mode==0?"01-original-exterior.png":"02-restored-exterior.png");
                }
                RenderTexture.ReleaseTemporary(target);target=null;Destroy(image);image=null;

                // Isolate only known casters on an actual opaque pad. Native shadow
                // maps are proven by toggling the post's shadow-casting while its
                // visible silhouette, renderer and material stay exactly the same.
                const int layer=31,size=640;
                const float halfView=13f, postHeight=3f;
                Vector3 center=world.Base+Vector3.up*3f;
                rig=new GameObject("QA fixed twilight native shadow survey");
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.SetParent(rig.transform);floor.layer=layer;
                floor.transform.position=center-Vector3.up*.10f;floor.transform.localScale=new Vector3(42,.2f,42);
                var post=GameObject.CreatePrimitive(PrimitiveType.Cube);post.transform.SetParent(rig.transform);post.layer=layer;
                post.transform.position=center+Vector3.up*(postHeight*.5f);post.transform.localScale=new Vector3(.65f,postHeight,.65f);
                var shader=Shader.Find("HDRP/Lit");if(!shader||!shader.isSupported){Check(false,TwilightShadowTag+"native HDRP material unavailable");yield break;}
                matte=new Material(shader);matte.SetColor("_BaseColor",new Color(.5f,.5f,.5f));matte.SetFloat("_Smoothness",.05f);
                var floorR=floor.GetComponent<MeshRenderer>();var postR=post.GetComponent<MeshRenderer>();
                floorR.sharedMaterial=postR.sharedMaterial=matte;const uint qaCaster=1u<<5;floorR.renderingLayerMask|=qaCaster;postR.renderingLayerMask|=qaCaster;
                int originalSolarLayers=sun.renderingLayerMask,originalShadowLayers=casterLight.renderingLayerMask;
                bool originalSolarLinked=actual.linkShadowLayers,originalShadowLinked=shadow.linkShadowLayers;
                var originalSolarLightMask=actual.lightlayersMask;var originalShadowLightMask=shadow.lightlayersMask;
                actual.SetLightLayer(originalSolarLightMask,(UnityEngine.Rendering.HighDefinition.RenderingLayerMask)qaCaster);
                shadow.SetLightLayer(originalShadowLightMask,(UnityEngine.Rendering.HighDefinition.RenderingLayerMask)qaCaster);
                int oldMask=cam.cullingMask;float sizeBefore=cam.orthographicSize,farBefore=cam.farClipPlane,nearBefore=cam.nearClipPlane,aspectBefore=cam.aspect;
                bool oldOrtho=cam.orthographic,oldController=controller.enabled,oldCustom=hd.customRenderingSettings,oldDither=hd.dithering;
                var oldAA=hd.antialiasing;var oldSettings=hd.renderingPathCustomFrameSettings;var oldOverrides=hd.renderingPathCustomFrameSettingsOverrideMask;
                runtime.TryGet<Fog>(out var surveyFog);
                bool oldFog=surveyFog.enabled.value,oldScatter=sky.atmosphericScattering.value;
                restore=()=>{
                    controller.enabled=oldController;cam.orthographic=oldOrtho;cam.orthographicSize=sizeBefore;cam.aspect=aspectBefore;cam.nearClipPlane=nearBefore;cam.farClipPlane=farBefore;cam.cullingMask=oldMask;
                    cam.transform.SetPositionAndRotation(playerPos,playerRot);hd.customRenderingSettings=oldCustom;hd.dithering=oldDither;hd.antialiasing=oldAA;
                    hd.renderingPathCustomFrameSettings=oldSettings;hd.renderingPathCustomFrameSettingsOverrideMask=oldOverrides;
                    surveyFog.enabled.value=oldFog;sky.atmosphericScattering.value=oldScatter;
                    actual.linkShadowLayers=false;actual.lightlayersMask=originalSolarLightMask;sun.renderingLayerMask=originalSolarLayers;actual.linkShadowLayers=originalSolarLinked;
                    shadow.linkShadowLayers=false;shadow.lightlayersMask=originalShadowLightMask;casterLight.renderingLayerMask=originalShadowLayers;shadow.linkShadowLayers=originalShadowLinked;
                };
                controller.enabled=false;cam.orthographic=true;cam.orthographicSize=halfView;cam.aspect=1;cam.nearClipPlane=.5f;cam.cullingMask=1<<layer;
                cam.transform.SetPositionAndRotation(center+Vector3.up*32f,Quaternion.LookRotation(Vector3.down,Vector3.forward));
                hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;hd.dithering=false;hd.customRenderingSettings=true;
                foreach(var field in new[]{FrameSettingsField.SSGI,FrameSettingsField.SSAO,FrameSettingsField.Volumetrics,FrameSettingsField.CustomPass,
                    FrameSettingsField.MotionBlur,FrameSettingsField.AtmosphericScattering,FrameSettingsField.SSR,FrameSettingsField.RayTracing,FrameSettingsField.ScreenSpaceShadows}){
                    hd.renderingPathCustomFrameSettings.SetEnabled(field,false);
                    hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field]=true;
                }
                surveyFog.enabled.value=false;sky.atmosphericScattering.value=false;
                target=RenderTexture.GetTemporary(size,size,24,RenderTextureFormat.ARGB32);
                image=new Texture2D(size,size,TextureFormat.RGB24,false);
                var horiz=new Vector2(casterLight.transform.forward.x,casterLight.transform.forward.z).normalized;
                float predicted=postHeight*Mathf.Sqrt(1-casterLight.transform.forward.y*casterLight.transform.forward.y)/-casterLight.transform.forward.y;
                float pixelSize=2*halfView/size;
                int[] measured=new int[2];float[] contrast=new float[2];
                for(int mode=0;mode<2;mode++){
                    s17Lighting.OriginalTwilightFillForCheck=mode==0;
                    UpdateAmbience();surveyFog.enabled.value=false;sky.atmosphericScattering.value=false;
                    postR.shadowCastingMode=ShadowCastingMode.On;
                    for(int i=0;i<24;i++){SectorCapture.Render(cam,target);yield return null;}
                    var on=ReadFrame(mode==0?"03-original-shadow-on.png":"05-restored-shadow-on.png");
                    postR.shadowCastingMode=ShadowCastingMode.Off;
                    for(int i=0;i<24;i++){SectorCapture.Render(cam,target);yield return null;}
                    var off=ReadFrame(mode==0?"04-original-shadow-off.png":"06-restored-shadow-off.png");
                    int count=0,samples=0;float diffSum=0,furthest=0;Vector2 moment=Vector2.zero;
                    for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                        Vector2 d=new Vector2((x+.5f-size*.5f)*pixelSize,(y+.5f-size*.5f)*pixelSize);
                        float along=Vector2.Dot(d,horiz),side=Mathf.Abs(d.x*horiz.y-d.y*horiz.x);
                        if(along<.65f||along>predicted+1.25f||side>.75f)continue;
                        int index=y*size+x;Color32 a=on[index],b=off[index];
                        float delta=(54*(b.r-a.r)+183*(b.g-a.g)+19*(b.b-a.b))/256f;
                        if(delta>5){count++;furthest=Mathf.Max(furthest,along);moment+=d*delta;}
                        if(along>1.0f&&along<predicted*.75f&&side<.15f){samples++;diffSum+=delta;}
                    }
                    measured[mode]=count;contrast[mode]=diffSum/Mathf.Max(1,samples);
                    Debug.Log(TwilightShadowTag+(mode==0?"LEGACY":"RESTORED")+" caster pixels="+count+" core contrast="+contrast[mode].ToString("F3")+" projected length="+predicted.ToString("F2")+" measured="+furthest.ToString("F2"));
                    if(mode==1)Check(count>160&&contrast[mode]>10&&furthest>predicted*.65f&&furthest<predicted+1.25f&&Vector2.Dot(moment.normalized,horiz)>.92f,
                        TwilightShadowTag+"real returning shadow map: visible depth, silhouette and geometric direction");
                }
                Check(contrast[1]>contrast[0]+7f&&measured[1]>measured[0]*2,
                    TwilightShadowTag+"native ground shadow contrast measurably recovered from identical legacy dusk test");
                Check(clock==originalClock&&sky.exposure.value==skyEV&&moon.transform.rotation==lunarRotation,
                    TwilightShadowTag+"fixed twilight sky/celestial configuration retained after both real GPU tests");
            }finally{
                if(restore!=null)restore();
                s17Lighting.OriginalTwilightFillForCheck=false;
                if(image)Destroy(image);if(target)RenderTexture.ReleaseTemporary(target);if(matte)Destroy(matte);if(rig){rig.SetActive(false);Destroy(rig);}
                landscapeRun=ran;if(started)BackToTitle();SaveDisk.SlotTestDirectory=before;
            }
        }
    }
}
