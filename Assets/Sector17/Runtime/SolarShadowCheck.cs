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
        const string SolarProof = "Solar shadows: ";

        // This is an opt-in standalone check; normal games never construct a test object.
        IEnumerator VerifySolarShadowMotion()
        {
            if (!SaveDisk.TestMode || started || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            { Check(false, SolarProof+"requires a disposable world and a real GPU"); yield break; }

            string oldSlot = SaveDisk.SlotTestDirectory;
            bool oldRun = landscapeRun;
            SaveDisk.SlotTestDirectory = Path.Combine(Application.temporaryCachePath,"PlayerCheck","Sun-"+Guid.NewGuid().ToString("N"));
            GameObject rig=null;
            Material matte=null;
            RenderTexture target=null;
            Texture2D image=null;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;
                if(!OpenWildFixture(1,781433)){Check(false,SolarProof+"failed to open real exterior world");yield break;}
                landscapeRun=true;weatherOverride=1;
                Vector3 Sample(float t)
                {
                    clock=Mathf.Repeat(t,1)*ShiftLength;UpdateAmbience();
                    return sun.transform.forward;
                }
                Sample(RustMorningLight.DayFraction);
                var lightData=sun.GetComponent<HDAdditionalLightData>();
                Check(RenderSettings.sun==sun && sun.enabled && sun.type==LightType.Directional && lightData &&
                      lightData.interactsWithSky && s17Lighting.HasPhysicalSky && sun.shadows!=LightShadows.None,
                      SolarProof+"actual exterior key casts shadows and supplies the physical sky disc");
                float morningPitch=Mathf.Asin(-sun.transform.forward.y)*Mathf.Rad2Deg;
                Check(Mathf.Abs(morningPitch-RustMorningLight.SunPitch)<1.1f,SolarProof+"07:14 art direction retained: "+morningPitch.ToString("F2")+" deg");
                int changed=0;float maxStep=0;
                Vector3 previous=Sample(.38f);
                for(int i=1;i<=120;i++)
                {
                    Vector3 now=Sample(.38f+i/(60f*ShiftLength));
                    // Chord length resolves sub-0.01-degree changes that Vector3.Angle rounds to zero.
                    float delta=(now-previous).magnitude*Mathf.Rad2Deg;
                    if(delta>.000015f) changed++;
                    maxStep=Mathf.Max(maxStep,delta);previous=now;
                }
                Check(changed>=114 && maxStep<.12f,SolarProof+"120 consecutive 60 Hz clock steps, moving="+changed+", largest="+maxStep.ToString("F4")+" deg");
                float maxArc=0;previous=Sample(0);
                for(int i=1;i<=1440;i++){var next=Sample(i/1440f);maxArc=Mathf.Max(maxArc,(next-previous).magnitude*Mathf.Rad2Deg);previous=next;}
                Check(maxArc<2.5f,SolarProof+"no day/night or midnight snap over a full day, largest 1-minute arc="+maxArc.ToString("F3")+" deg");

                // Survey camera uses the gameplay sky/exposure and its real directional key. Isolate
                // a known-height vertical object above the map so trees, terrain slope and moving
                // characters cannot masquerade as shadow motion. GPU A/B toggles only the post's
                // shadow casting; its visible silhouette and every material are unchanged.
                const int size=640;
                const float halfView=22f, postHeight=3f;
                rig=new GameObject("QA solar shadow survey");
                Vector3 center=world.Base+Vector3.up*300;
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.SetParent(rig.transform);floor.transform.position=center-Vector3.up*.1f;
                floor.transform.localScale=new Vector3(80,.2f,80);
                var post=GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.transform.SetParent(rig.transform);post.transform.position=center+Vector3.up*(postHeight*.5f);
                post.transform.localScale=new Vector3(.65f,postHeight,.65f);
                var shader=Shader.Find("HDRP/Lit");
                if(!shader||!shader.isSupported){Check(false,SolarProof+"HDRP/Lit unavailable");yield break;}
                matte=new Material(shader);matte.SetColor("_BaseColor",new Color(.5f,.5f,.5f));matte.SetFloat("_Smoothness",.05f);
                floor.GetComponent<MeshRenderer>().sharedMaterial=matte;var caster=post.GetComponent<MeshRenderer>();caster.sharedMaterial=matte;
                var survey=new GameObject("QA orthographic sunlight measurement");survey.transform.SetParent(rig.transform);
                var cam=survey.AddComponent<Camera>();cam.enabled=false;
                cam.orthographic=true;cam.orthographicSize=halfView;cam.aspect=1;
                cam.nearClipPlane=.5f;cam.farClipPlane=95;cam.allowHDR=true;cam.cullingMask=1;
                cam.transform.SetPositionAndRotation(center+Vector3.up*32f,Quaternion.LookRotation(Vector3.down,Vector3.forward));
                var hd=SectorCapture.Data(cam);hd.volumeLayerMask=eye.GetComponent<HDAdditionalCameraData>().volumeLayerMask;
                hd.volumeAnchorOverride=eye.transform;hd.allowDynamicResolution=false;
                hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;hd.dithering=false;
                // Keep directional shadow maps and exposure intact; disable only effects that can
                // change between captures independently of the test caster.
                hd.customRenderingSettings=true;
                foreach(var field in new[]{FrameSettingsField.SSGI,FrameSettingsField.SSAO,
                    FrameSettingsField.Volumetrics,FrameSettingsField.CustomPass,FrameSettingsField.MotionBlur})
                {
                    hd.renderingPathCustomFrameSettings.SetEnabled(field,false);
                    hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field]=true;
                }
                target=RenderTexture.GetTemporary(size,size,24,RenderTextureFormat.ARGB32);
                image=new Texture2D(size,size,TextureFormat.RGB24,false);
                string folder=Path.Combine(Application.temporaryCachePath,"PlayerCheck");Directory.CreateDirectory(folder);
                Color32[] ReadFrame(string file)
                {
                    var previousActive=RenderTexture.active;
                    try{
                        RenderTexture.active=target;image.ReadPixels(new Rect(0,0,size,size),0,0,false);image.Apply(false);
                        if(file!=null)File.WriteAllBytes(Path.Combine(folder,file),image.EncodeToPNG());
                        return image.GetPixels32();
                    }finally{RenderTexture.active=previousActive;}
                }

                float[] times={RustMorningLight.DayFraction,.5f,17f/24f};
                string[] labels={"0714","1200","1700"};
                var centers=new Vector2[3];var lengths=new float[3];
                float pixelSize=2*halfView/size;
                for(int k=0;k<times.Length;k++)
                {
                    Vector3 ray=Sample(times[k]);
                    var horizontal=new Vector2(ray.x,ray.z);
                    float predicted=postHeight*horizontal.magnitude/Mathf.Max(.001f,-ray.y);
                    Vector2 dir=horizontal.normalized;
                    if(ray.y>=-.025f || predicted>=halfView-1f){Check(false,SolarProof+labels[k]+" sun is below or too close to the horizon for the surveyed pad, pitch="+Mathf.Asin(-ray.y)*Mathf.Rad2Deg);continue;}
                    caster.shadowCastingMode=ShadowCastingMode.On;
                    for(int i=0;i<5;i++){yield return null;SectorCapture.Render(cam,target);}
                    var withShadow=ReadFrame("solar-shadow-"+labels[k]+".png");
                    caster.shadowCastingMode=ShadowCastingMode.Off;
                    for(int i=0;i<5;i++){yield return null;SectorCapture.Render(cam,target);}
                    var withoutShadow=ReadFrame(null);
                    float weight=0;Vector2 moment=Vector2.zero;int count=0;float furthest=0;
                    for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                    {
                        Vector2 fromBase=new Vector2((x+.5f-size*.5f)*pixelSize,(y+.5f-size*.5f)*pixelSize);
                        if(fromBase.sqrMagnitude<.55f*.55f||fromBase.sqrMagnitude>(predicted+1.6f)*(predicted+1.6f))continue;
                        int index=y*size+x;Color32 a=withShadow[index],b=withoutShadow[index];
                        float difference=(54*(b.r-a.r)+183*(b.g-a.g)+19*(b.b-a.b))/256f;
                        if(difference<10)continue;
                        count++;moment+=fromBase*difference;weight+=difference;
                        if(Mathf.Abs(fromBase.x*dir.y-fromBase.y*dir.x)<.65f)furthest=Mathf.Max(furthest,Vector2.Dot(fromBase,dir));
                    }
                    var mean=weight>0?moment/weight:Vector2.zero;
                    centers[k]=mean;lengths[k]=furthest;
                    float alignment=Vector2.Dot(mean.normalized,dir);
                    Check(count>=16 && alignment>.9f && furthest>predicted*.65f && furthest<predicted+1.5f,
                          SolarProof+labels[k]+" GPU shadow pixels="+count+", agreement="+alignment.ToString("F3")+
                          ", measured="+furthest.ToString("F2")+" m, projected="+predicted.ToString("F2")+" m, centroid="+mean.ToString("F2"));
                }
                Check(lengths[0]>lengths[1]*1.3f && lengths[2]>lengths[1]*1.3f && Vector2.Distance(centers[0],centers[2])>2f,
                    SolarProof+"GPU morning/evening shadows are longer than noon and displaced across the ground");
                // Also retain the ordinary external player's fixed viewpoint, without the test
                // fixtures, at the same three clock readings. These are illustrative only; the
                // image assertions above isolate the shadows from exposure and sky changes.
                rig.SetActive(false);
                Teleport(world.Base,0);pitch=2;eye.transform.localRotation=Quaternion.Euler(2f,0f,0f);
                for(int k=0;k<times.Length;k++)
                {
                    Sample(times[k]);
                    for(int i=0;i<16;i++)yield return null;
                    Texture2D shot=CleanFrame(eye,960,540);
                    try{File.WriteAllBytes(Path.Combine(folder,"solar-game-"+labels[k]+".png"),shot.EncodeToPNG());}
                    finally{Destroy(shot);}
                }
                Debug.Log(SolarProof+"GPU="+SystemInfo.graphicsDeviceName+" "+SystemInfo.graphicsDeviceType+"; evidence="+folder);
            }
            finally
            {
                if(rig)Destroy(rig);if(matte)Destroy(matte);if(image)Destroy(image);if(target)RenderTexture.ReleaseTemporary(target);
                if(started)BackToTitle();landscapeRun=oldRun;SaveDisk.SlotTestDirectory=oldSlot;
            }
        }
    }
}
