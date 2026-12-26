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

        // Match the resolution and SRP request used by the measured frame. Waiting
        // only for Update does not advance this camera's shadow or sky histories.
        static IEnumerator WarmRidgeReceiver(Camera camera)
        {
            var previous=camera.targetTexture;
            var target=RenderTexture.GetTemporary(128,128,24,RenderTextureFormat.ARGB32);
            try {
                for(int frame=0;frame<24;frame++) {
                    SectorCapture.Render(camera,target);
                    yield return null;
                }
            } finally { camera.targetTexture=previous;RenderTexture.ReleaseTemporary(target); }
        }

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
            Action restoreSurvey=null;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                bool ridgeAudit=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-ridge-audit")>=0;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=ridgeAudit?SketchRegion.CurrentLayout:5;
                if(!OpenWildFixture(1,781433)){Check(false,SolarProof+"failed to open real exterior world");yield break;}
                landscapeRun=true;weatherOverride=1;
                if(ridgeAudit){yield return VerifyRidgeSpatialIsolation();yield break;}
                bool surveyActive=false;Fog surveyFog=null;PhysicallyBasedSky surveySky=null;HDAdditionalCameraData surveyCamera=null;
                Vector3 Sample(float t)
                {
                    clock=Mathf.Repeat(t,1)*ShiftLength;UpdateAmbience();
                    if(surveyActive){
                        // The synthetic direct-shadow pad excludes atmospheric history;
                        // ordinary gameplay captures and native ridge proof use full optics.
                        if(surveyFog!=null)surveyFog.enabled.Override(false);
                        if(surveySky!=null)surveySky.atmosphericScattering.Override(false);
                        if(surveyCamera)surveyCamera.clearColorMode=HDAdditionalCameraData.ClearColorMode.Color;
                    }
                    return sun.transform.forward;
                }
                // Exercise the real EV meter at the maximum gameplay tick (20 Hz).
                float dawn=RustMorningLight.SunriseFraction,peakStep=0f;
                Sample(dawn);float lastEV=s17Lighting.CurrentExposureEV;
                for(int i=1;i<=360;i++){
                    Sample(dawn+i*.05f/ShiftLength);
                    float ev=s17Lighting.CurrentExposureEV;
                    peakStep=Mathf.Max(peakStep,Mathf.Abs(ev-lastEV));lastEV=ev;
                }
                Check(peakStep<.12f,SolarProof+"continuous dawn, max EV step per 50 ms="+peakStep);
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
                const int size=640,surveyLayer=31;
                const float halfView=22f, postHeight=3f;
                rig=new GameObject("QA solar shadow survey");
                // Actual low-altitude receiver: the old 300 m airborne camera sampled
                // atmospheric haze outside the player's surface-lighting regime. Keep
                // the test objects isolated on a QA layer, so world scenery cannot occlude them.
                Vector3 center=world.Base+Vector3.up*3f;
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.SetParent(rig.transform);floor.transform.position=center-Vector3.up*.1f;
                floor.transform.localScale=new Vector3(80,.2f,80);
                floor.layer=surveyLayer;
                var post=GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.transform.SetParent(rig.transform);post.transform.position=center+Vector3.up*(postHeight*.5f);
                post.transform.localScale=new Vector3(.65f,postHeight,.65f);
                post.layer=surveyLayer;
                var shader=Shader.Find("HDRP/Lit");
                if(!shader||!shader.isSupported){Check(false,SolarProof+"HDRP/Lit unavailable");yield break;}
                matte=new Material(shader);matte.SetColor("_BaseColor",new Color(.5f,.5f,.5f));matte.SetFloat("_Smoothness",.05f);
                floor.GetComponent<MeshRenderer>().sharedMaterial=matte;var caster=post.GetComponent<MeshRenderer>();caster.sharedMaterial=matte;
                // Culling the camera is not enough: HDRP still submits off-screen
                // terrain shadows. Isolate shadow *casters*, preserving the actual sun
                // illumination and the receiver's normal world light layer.
                const uint qaCaster=1u<<5;
                floor.GetComponent<MeshRenderer>().renderingLayerMask|=qaCaster;caster.renderingLayerMask|=qaCaster;
                var originalLightLayers=lightData.lightlayersMask;
                int originalShadowLayers=sun.renderingLayerMask;bool originalLinked=lightData.linkShadowLayers;
                lightData.SetLightLayer(originalLightLayers,(UnityEngine.Rendering.HighDefinition.RenderingLayerMask)qaCaster);
                // Use the enabled player camera (and its resolved volume stack), then
                // restore every setting before recording normal gameplay frames.
                var cam=eye;var hd=SectorCapture.Data(cam);surveyCamera=hd;
                var runtime=s17Lighting.GetComponent<Volume>().sharedProfile;
                runtime.TryGet<Fog>(out surveyFog);runtime.TryGet<PhysicallyBasedSky>(out surveySky);
                bool oldFog=surveyFog!=null&&surveyFog.enabled.value,oldFogOverride=surveyFog!=null&&surveyFog.enabled.overrideState;
                bool oldScatter=surveySky!=null&&surveySky.atmosphericScattering.value,oldScatterOverride=surveySky!=null&&surveySky.atmosphericScattering.overrideState;
                var oldClear=hd.clearColorMode;surveyActive=true;
                Vector3 originalPos=cam.transform.position;Quaternion originalRot=cam.transform.rotation;
                int originalMask=cam.cullingMask;bool originalOrtho=cam.orthographic,originalController=controller.enabled;
                float originalSize=cam.orthographicSize,originalAspect=cam.aspect,originalNear=cam.nearClipPlane,originalFar=cam.farClipPlane;
                var originalAA=hd.antialiasing;bool originalCustom=hd.customRenderingSettings,originalDither=hd.dithering;
                var originalFrameSettings=hd.renderingPathCustomFrameSettings;
                var originalFrameMask=hd.renderingPathCustomFrameSettingsOverrideMask;
                restoreSurvey=()=>{
                    surveyActive=false;
                    if(surveyFog!=null){surveyFog.enabled.value=oldFog;surveyFog.enabled.overrideState=oldFogOverride;}
                    if(surveySky!=null){surveySky.atmosphericScattering.value=oldScatter;surveySky.atmosphericScattering.overrideState=oldScatterOverride;}
                    hd.clearColorMode=oldClear;
                    cam.transform.SetPositionAndRotation(originalPos,originalRot);cam.cullingMask=originalMask;
                    cam.orthographic=originalOrtho;cam.orthographicSize=originalSize;cam.aspect=originalAspect;
                    cam.nearClipPlane=originalNear;cam.farClipPlane=originalFar;controller.enabled=originalController;
                    hd.antialiasing=originalAA;hd.customRenderingSettings=originalCustom;hd.dithering=originalDither;
                    hd.renderingPathCustomFrameSettings=originalFrameSettings;hd.renderingPathCustomFrameSettingsOverrideMask=originalFrameMask;
                    lightData.linkShadowLayers=false;lightData.lightlayersMask=originalLightLayers;sun.renderingLayerMask=originalShadowLayers;lightData.linkShadowLayers=originalLinked;
                };
                controller.enabled=false;cam.orthographic=true;cam.orthographicSize=halfView;cam.aspect=1;
                cam.nearClipPlane=.5f;cam.cullingMask=1<<surveyLayer;
                cam.transform.SetPositionAndRotation(center+Vector3.up*32f,Quaternion.LookRotation(Vector3.down,Vector3.forward));
                hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;hd.dithering=false;
                // Compare the native directional cascade directly on either graphics API.
                // DXR and screen-space shadows can still include other world casters;
                // normal camera and ridge proofs retain their production settings.
                hd.customRenderingSettings=true;
                foreach(var field in new[]{FrameSettingsField.SSGI,FrameSettingsField.SSAO,
                    FrameSettingsField.Volumetrics,FrameSettingsField.CustomPass,FrameSettingsField.MotionBlur})
                {
                    hd.renderingPathCustomFrameSettings.SetEnabled(field,false);
                    hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field]=true;
                }
                // The DX12 path can submit ray-traced casters outside the survey layer.
                // DX11 already uses native maps; retain its normal non-RT settings.
                if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D12)
                {
                    foreach(var field in new[]{FrameSettingsField.AtmosphericScattering,FrameSettingsField.SSR,
                        FrameSettingsField.RayTracing,FrameSettingsField.ScreenSpaceShadows})
                    {
                        hd.renderingPathCustomFrameSettings.SetEnabled(field,false);
                        hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field]=true;
                    }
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
                    // Allow physical-sky environment updates to settle at this clock before A/B.
                    float settledAt=Time.unscaledTime+1.25f;
                    while(Time.unscaledTime<settledAt){yield return null;Sample(times[k]);SectorCapture.Render(cam,target);}
                    for(int i=0;i<30;i++){yield return null;Sample(times[k]);SectorCapture.Render(cam,target);}
                    var withShadow=ReadFrame("solar-shadow-"+labels[k]+".png");
                    caster.shadowCastingMode=ShadowCastingMode.Off;
                    for(int i=0;i<30;i++){yield return null;Sample(times[k]);SectorCapture.Render(cam,target);}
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
                // A legacy grass card is a temporary QA mesh only, never a game asset.
                // Actual Heath shader + authored alpha texture must trim the same geometry
                // in the native render, not merely report a material flag.
                floor.SetActive(false);post.SetActive(false);
                var cardMesh=new Mesh{name="QA grass-card UV contract"};
                Material cardMat=null;GameObject card=null;
                try{
                    var heath=Resources.Load<Shader>("Sector17/Heath");
                    var atlas=Resources.Load<Texture2D>("Sector17/MeadowTufts");
                    Check(heath&&heath.isSupported&&atlas,SolarProof+"real legacy grass shader and texture loaded");
                    if(heath&&heath.isSupported&&atlas){
                        cardMesh.vertices=new[]{new Vector3(-3,0,-3),new Vector3(3,0,-3),new Vector3(-3,0,3),new Vector3(3,0,3)};
                        cardMesh.uv=new[]{new Vector2(1.01f,.01f),new Vector2(1.49f,.01f),new Vector2(1.01f,.49f),new Vector2(1.49f,.49f)};
                        cardMesh.colors=new[]{Color.white,Color.white,Color.white,Color.white};
                        cardMesh.triangles=new[]{0,2,1,1,2,3};cardMesh.RecalculateNormals();
                        cardMat=new Material(heath);card=new GameObject("QA grass alpha card");
                        card.transform.SetParent(rig.transform);card.transform.position=center+Vector3.up*2;card.layer=surveyLayer;
                        card.AddComponent<MeshFilter>().sharedMesh=cardMesh;
                        var cardRenderer=card.AddComponent<MeshRenderer>();cardRenderer.sharedMaterial=cardMat;cardRenderer.renderingLayerMask|=qaCaster;
                        cam.orthographicSize=8f;Sample(.5f);card.SetActive(false);
                        for(int i=0;i<8;i++){yield return null;Sample(.5f);SectorCapture.Render(cam,target);}
                        var empty=ReadFrame(null);card.SetActive(true);cardMat.SetTexture("_BladeTuft",Texture2D.whiteTexture);
                        for(int i=0;i<8;i++){yield return null;Sample(.5f);SectorCapture.Render(cam,target);}
                        var opaque=ReadFrame("heath-card-opaque.png");cardMat.SetTexture("_BladeTuft",atlas);
                        for(int i=0;i<8;i++){yield return null;Sample(.5f);SectorCapture.Render(cam,target);}
                        var cutout=ReadFrame("heath-card-cutout.png");
                        int solid=0,visible=0;
                        int Difference(Color32 a,Color32 b)=>Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);
                        for(int i=0;i<empty.Length;i++){
                            if(Difference(opaque[i],empty[i])>36){solid++;if(Difference(cutout[i],empty[i])>36)visible++;}
                        }
                        Check(solid>1000&&visible>solid*.04f&&visible<solid*.65f,
                            SolarProof+"actual grass alpha cutout GPU coverage="+visible+" / "+solid);
                    }
                }finally{if(card)Destroy(card);if(cardMat)Destroy(cardMat);Destroy(cardMesh);}
                // Also retain the ordinary external player's fixed viewpoint, without the test
                // fixtures, at the same three clock readings. These are illustrative only; the
                // image assertions above isolate the shadows from exposure and sky changes.
                restoreSurvey?.Invoke();restoreSurvey=null;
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
                restoreSurvey?.Invoke();
                if(rig)Destroy(rig);if(matte)Destroy(matte);if(image)Destroy(image);if(target)RenderTexture.ReleaseTemporary(target);
                if(started)BackToTitle();landscapeRun=oldRun;SaveDisk.SlotTestDirectory=oldSlot;
            }
        }

        // Opt-in regression reproducer, NOT part of the production light patch. Find a
        // real ridge eclipse and keep the receiver and its camera completely stationary.
        // Moving the player alone must not black out a different, unshadowed receiver.
        IEnumerator VerifyRidgeSpatialIsolation()
        {
            bool natural=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-ridge-natural-proof")>=0;
            const float receiverHeight=2.6f;
            var centre=world.Sketch.PrototypeAnchor(4);
            var positions=new System.Collections.Generic.List<Vector3>();
            for(int i=0;i<720;i++){
                float angle=i*2.39996323f,r=30f+Mathf.Sqrt(i)*19f;
                var p=centre+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*r;
                if(WorldBounds.Contains(p,60)&&world.Sketch.Water(p)<-22f)
                    positions.Add(new Vector3(p.x,world.Height(p.x,p.y)+.22f,p.y));
            }
            // Independent, receiver-centred geometry. The sample distances mirror the
            // existing coarse horizon approximation only to locate a counterexample.
            float FarVisibilityAt(Vector3 feet,Vector3 sunDirection){
                Vector3 at=feet+Vector3.up*(natural?receiverHeight:1.6f),bearing=Vector3.ProjectOnPlane(sunDirection,Vector3.up).normalized;
                float horizon=-1f;
                for(float d=132f;d<1200f;d*=1.085f){
                    var q=at+bearing*d;
                    if(!WorldBounds.Contains(new Vector2(q.x,q.z),2))break;
                    horizon=Mathf.Max(horizon,(world.Height(q.x,q.z)-at.y)/d);
                }
                float elevation=sunDirection.y/Mathf.Max(.01f,Vector3.ProjectOnPlane(sunDirection,Vector3.up).magnitude);
                return Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.026f,.026f,elevation-horizon));
            }
            bool NearTerrainOpen(Vector3 feet,Vector3 sunDirection){
                // Local terrain must not already block this receiver; the QA is
                // intended to measure shadows from the distant procedural terrain.
                Vector3 at=feet+Vector3.up*receiverHeight;
                var bearing=Vector3.ProjectOnPlane(sunDirection,Vector3.up).normalized;
                float elevation=sunDirection.y/Mathf.Max(.01f,Vector3.ProjectOnPlane(sunDirection,Vector3.up).magnitude);
                for(float d=2f;d<132f;d+=3f){
                    var q=at+bearing*d;
                    if(world.Height(q.x,q.z)>at.y+d*elevation-.35f)return false;
                }
                return true;
            }
            Vector3 shade=default,lit=default;float solarTime=0f;
            bool found=false;
            foreach(float t in new[]{.20f,.23f,.26f,.29f,.69f,.72f,.74f}){
                Vector3 dir=-RustMorningLight.SolarRay(t);
                if(dir.y<.065f||dir.y>.295f)continue;
                var shaded=new System.Collections.Generic.List<Vector3>();var exposed=new System.Collections.Generic.List<Vector3>();
                for(int i=0;i<positions.Count;i++){
                    var p=positions[i];float v=FarVisibilityAt(p,dir);
                    if((v<.025f||v>.975f)&&(!natural||NearTerrainOpen(p,dir))){
                        if(v<.025f)shaded.Add(p);else exposed.Add(p);
                    }
                    if((i&63)==0)yield return null;
                }
                foreach(var a in shaded){
                    foreach(var b in exposed){
                        if((a-b).sqrMagnitude>(natural?220f*220f:280f*280f)||(a-b).sqrMagnitude<25f)continue;
                        shade=a;lit=b;solarTime=t;found=true;break;
                    }
                    if(found)break;
                }
                if(found)break;
            }
            Check(found,SolarProof+"ridge audit located separated shaded and exposed terrain points on the same real seed");
            if(!found)yield break;

            GameObject rig=null;Material matte=null;Texture2D image=null;
            Vector3 oldPlayer=pawn.position,oldEyeLocal=eye.transform.localPosition;
            Quaternion oldEyeRotation=eye.transform.localRotation;
            bool oldController=controller.enabled;
            try{
                // Place an opaque matte test receiver high over the exposed location.
                // No object other than this pad is rendered by the survey camera. Actual
                // gameplay sun, weather and exposure are not replaced with a QA light.
                const int receiverLayer=27;
                var receiver=lit+Vector3.up*70f;
                rig=new GameObject("QA fixed spatial sunlight receiver");
                var pad=GameObject.CreatePrimitive(PrimitiveType.Cube);
                pad.transform.SetParent(rig.transform);pad.transform.position=receiver;
                // Face the real low-angle sun. A horizontal Lambertian plate receives
                // only the grazing cosine of sunlight and can be intrinsically too dim
                // for the original >25 luma signal threshold even when unobstructed.
                var solarDirection=-RustMorningLight.SolarRay(solarTime);
                pad.transform.rotation=Quaternion.LookRotation(solarDirection,Vector3.up);
                pad.transform.localScale=new Vector3(12f,12f,.15f);pad.layer=receiverLayer;
                var shader=Shader.Find("HDRP/Lit");
                if(!shader||!shader.isSupported){Check(false,SolarProof+"ridge audit requires HDRP/Lit");yield break;}
                matte=new Material(shader);matte.SetColor("_BaseColor",new Color(.5f,.5f,.5f));matte.SetFloat("_Metallic",0f);matte.SetFloat("_Smoothness",.05f);
                HDMaterial.ValidateMaterial(matte);
                var renderer=pad.GetComponent<MeshRenderer>();renderer.sharedMaterial=matte;renderer.shadowCastingMode=ShadowCastingMode.Off;
                var survey=new GameObject("QA fixed spatial sunlight camera");survey.transform.SetParent(rig.transform);
                var cam=survey.AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=4f;
                cam.aspect=1f;cam.nearClipPlane=.1f;cam.farClipPlane=35f;cam.allowHDR=true;cam.cullingMask=1<<receiverLayer;
                cam.transform.SetPositionAndRotation(receiver+solarDirection*9f,Quaternion.LookRotation(-solarDirection,Vector3.up));
                var hd=SectorCapture.Data(cam);hd.volumeLayerMask=eye.GetComponent<HDAdditionalCameraData>().volumeLayerMask;
                hd.volumeAnchorOverride=cam.transform;hd.allowDynamicResolution=false;
                hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.None;hd.dithering=false;
                hd.customRenderingSettings=true;
                foreach(var f in new[]{FrameSettingsField.SSGI,FrameSettingsField.SSAO,FrameSettingsField.Volumetrics,
                    FrameSettingsField.CustomPass,FrameSettingsField.MotionBlur,FrameSettingsField.SSR}){
                    hd.renderingPathCustomFrameSettings.SetEnabled(f,false);
                    hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f]=true;
                }
                // Keep both gameplay and survey camera positions fixed. Only the player
                // coordinate fed into existing RidgeVisibility changes here. This is a
                // render QA fixture, not a gameplay teleport or production mutation.
                var fixedEye=receiver+Vector3.up*8f;var fixedRotation=eye.transform.rotation;
                var points=new[]{lit,shade,lit};var means=new float[3];var evs=new float[3];var dims=new float[3];
                string folder=Path.Combine(Application.temporaryCachePath,"PlayerCheck");Directory.CreateDirectory(folder);
                controller.enabled=false;clock=solarTime*ShiftLength;weatherOverride=1;
                for(int k=0;k<points.Length;k++){
                    pawn.position=points[k];eye.transform.SetPositionAndRotation(fixedEye,fixedRotation);
                    UpdateAmbience();dims[k]=s17Lighting.CurrentSunRenderDimmer;evs[k]=s17Lighting.CurrentExposureEV;
                    yield return WarmRidgeReceiver(cam);
                    image=CleanFrame(cam,128,128);var px=image.GetPixels32();long sum=0;int count=0;
                    for(int y=44;y<84;y++)for(int x=44;x<84;x++){
                        var c=px[y*128+x];sum+=(54*c.r+183*c.g+19*c.b)>>8;count++;
                    }
                    means[k]=(float)sum/count;
                    File.WriteAllBytes(Path.Combine(folder,"ridge-spatial-"+k+".png"),image.EncodeToPNG());Destroy(image);image=null;
                    Debug.Log(SolarProof+"ridge spatial "+k+" seed="+state.seed+" solarTime="+solarTime+" player="+points[k]+
                        " fixedCamera="+cam.transform.position+" fixedReceiver="+receiver+" ridge="+s17Lighting.CurrentRidgeVisibility+
                        " sunDimmer="+dims[k]+" EV="+evs[k]+" mean="+means[k]);
                }
                Check(Mathf.Abs(evs[0]-evs[1])<.02f&&Mathf.Abs(evs[0]-evs[2])<.02f&&Mathf.Abs(means[0]-means[2])<=5f,
                    SolarProof+"ridge A/B/A fixed exposure and stable repeat "+means[0]+" / "+means[1]+" / "+means[2]);
                Check(means[0]>25f&&Mathf.Abs(means[0]-means[1])<=5f,
                    SolarProof+"a distant eclipse at the player must not shade this separately exposed stationary receiver (global dimmer regression)");
                if(natural){
                    pad.SetActive(false);survey.SetActive(false);
                    yield return VerifyNaturalTerrainRidge(shade,lit,solarTime,receiverHeight,rig.transform,matte,folder);
                }
            }
            finally{
                if(image)Destroy(image);if(rig)Destroy(rig);if(matte)Destroy(matte);
                controller.enabled=false;pawn.position=oldPlayer;
                eye.transform.SetLocalPositionAndRotation(oldEyeLocal,oldEyeRotation);controller.enabled=oldController;
            }
        }

        // Two separate stationary world receivers at the SAME solar time, created
        // over actual generated terrain. Their only A/B toggle is Vista/Apron mesh
        // submission to native directional shadow maps; the sun itself never dims.
        IEnumerator VerifyNaturalTerrainRidge(Vector3 shade,Vector3 lit,float solarTime,float receiverHeight,
            Transform rig,Material matte,string folder)
        {
            Vector3 dir=-RustMorningLight.SolarRay(solarTime);
            var mid=(shade+lit)*.5f;mid.y=world.Height(mid.x,mid.z)+.22f;
            pawn.position=mid;eye.transform.SetPositionAndRotation(mid+Vector3.up*1.6f,Quaternion.LookRotation(dir,Vector3.up));
            world.LoadAround(mid,true);Physics.SyncTransforms();
            clock=solarTime*ShiftLength;weatherOverride=1;UpdateAmbience();
            Check(world.DistantReliefSolarCasterCount==2&&Mathf.Abs(s17Lighting.CurrentSunRenderDimmer-1f)<.001f,
                SolarProof+"two actual distant terrain casters active and global solar dimmer remains one");
            // Locate a true shadow ray on the visible Vista/Apron mesh. A coarse
            // height sample can cross a smoothed ridge which isn't in the native mesh.
            var query=world.CreateDistantReliefQaColliders(rig);
            float RayDistance(Vector3 point){
                float nearest=float.PositiveInfinity;
                foreach(var collider in query)if(collider.Raycast(new Ray(point,dir),out var hit,1200f))nearest=Mathf.Min(nearest,hit.distance);
                return nearest;
            }
            Vector3 atShade=shade+Vector3.up*receiverHeight,atLit=lit+Vector3.up*receiverHeight;
            float initialShade=RayDistance(atShade),initialLit=RayDistance(atLit);
            Debug.Log(SolarProof+"real terrain triangle initial ray distances shade="+initialShade+" lit="+initialLit);
            // Keep the receiver inside the loaded area and require a substantial
            // separation from the local terrain; no weaker pixel assertion.
            if(float.IsInfinity(initialShade)||initialShade<132f||!float.IsInfinity(initialLit)){
                bool nearOpen(Vector3 start){
                    for(float d=2;d<132;d+=3){var q=start+dir*d;if(world.Height(q.x,q.z)>q.y-.35f)return false;}
                    return true;
                }
                bool newShade=false,newLit=false;
                for(int z=-90;z<=90;z+=6)for(int x=-90;x<=90;x+=6){
                    if(newShade&&newLit)break;
                    var point=new Vector3(mid.x+x,0,mid.z+z);point.y=world.Height(point.x,point.z)+receiverHeight;
                    if(!nearOpen(point))continue;
                    float hit=RayDistance(point);
                    if(!newShade&&!float.IsInfinity(hit)&&hit>132f&&hit<1150f){atShade=point;newShade=true;}
                    if(!newLit&&float.IsInfinity(hit)){atLit=point;newLit=true;}
                }
            }
            float rayShade=RayDistance(atShade),rayLit=RayDistance(atLit);
            foreach(var collider in query)if(collider){collider.enabled=false;Destroy(collider.gameObject);}
            Check(!float.IsInfinity(rayShade)&&rayShade>=132f&&float.IsInfinity(rayLit),
                SolarProof+"actual triangulated distant terrain ray: shaded hit m="+rayShade+" exposed="+rayLit);
            if(float.IsInfinity(rayShade)||rayShade<132f||!float.IsInfinity(rayLit))yield break;
            var centres=new[]{atShade,atLit};
            string[] labels={"shaded","sunlit"};
            // Use the real enabled player camera and its actual HDRP volume stack. A
            // disabled StandardRequest-only camera can expose the default cached stack.
            int oldMask=eye.cullingMask;float oldFov=eye.fieldOfView,oldNear=eye.nearClipPlane;
            eye.cullingMask=(1<<0)|(1<<8)|(1<<27);eye.fieldOfView=55f;eye.nearClipPlane=.1f;
            for(int i=0;i<2;i++){
                var node=GameObject.CreatePrimitive(PrimitiveType.Cube);node.name="QA stationary "+labels[i]+" ground receiver";
                node.layer=27;node.transform.SetParent(rig);
                node.transform.SetPositionAndRotation(centres[i],Quaternion.LookRotation(dir,Vector3.up));
                node.transform.localScale=new Vector3(1f,1f,.04f);
                node.GetComponent<Collider>().enabled=false;
                var renderer=node.GetComponent<MeshRenderer>();renderer.sharedMaterial=matte;renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            void AimReceiver(int i)=>eye.transform.SetPositionAndRotation(centres[i]+dir*1.05f,Quaternion.LookRotation(-dir,Vector3.up));
            try{
            float ev=s17Lighting.CurrentExposureEV;
            var lumas=new float[3,2];
            const int size=128;
            float Snapshot(Camera camera,string label)
            {
                var image=CleanFrame(camera,size,size);
                try{
                    File.WriteAllBytes(Path.Combine(folder,label+".png"),image.EncodeToPNG());
                    var px=image.GetPixels32();long sum=0;int count=0;
                    for(int y=44;y<84;y++)for(int x=44;x<84;x++){
                        var c=px[y*size+x];sum+=(54*c.r+183*c.g+19*c.b)>>8;count++;
                    }
                    return (float)sum/count;
                }finally{Destroy(image);}
            }
            void CheckCascades(Camera camera,bool extended,string label)
            {
                var sh=HDCamera.GetOrCreate(camera).volumeStack.GetComponent<HDShadowSettings>();
                float d=sh.maxShadowDistance.value;
                Check(sh.cascadeShadowBorder0.value>0f&&sh.cascadeShadowBorder1.value>0f&&
                    sh.cascadeShadowBorder2.value>0f&&sh.cascadeShadowBorder3.value>0f,
                    SolarProof+label+" resolved cascade transitions are blended");
                bool firstThree=sh.cascadeShadowSplitCount.value==4&&Mathf.Abs(d*sh.cascadeShadowSplit0.value-8.64f)<.06f&&
                    Mathf.Abs(d*sh.cascadeShadowSplit1.value-27.36f)<.06f&&Mathf.Abs(d*sh.cascadeShadowSplit2.value-67.68f)<.06f;
                Check(firstThree&&(extended?d>200f:Mathf.Abs(d-144f)<.06f),
                    SolarProof+label+" resolved native cascade distance="+d+" first three splits="+
                    (d*sh.cascadeShadowSplit0.value)+" / "+(d*sh.cascadeShadowSplit1.value)+" / "+(d*sh.cascadeShadowSplit2.value));
            }
            for(int k=0;k<3;k++){
                bool casts=k!=1;
                world.SetDistantReliefSolarShadows(casts); // actual mesh caster-only control, not a light toggle
                for(int frame=0;frame<12;frame++)yield return null;
                Check(world.DistantReliefSolarCasterCount==(casts?2:0)&&
                    Mathf.Abs(s17Lighting.CurrentSunRenderDimmer-1f)<.001f&&Mathf.Abs(s17Lighting.CurrentExposureEV-ev)<.02f,
                    SolarProof+"natural ridge A/B/A only changed distant terrain casting "+casts);
                for(int i=0;i<2;i++){
                    AimReceiver(i);yield return WarmRidgeReceiver(eye);
                    CheckCascades(eye,true,"actual low solar camera "+labels[i]);
                    lumas[k,i]=Snapshot(eye,"ridge-natural-"+labels[i]+"-"+k);
                    Debug.Log(SolarProof+"natural ridge "+labels[i]+" caster state="+casts+" receiver="+centres[i]+" mean="+lumas[k,i]);
                }
            }
            float shadedMean=(lumas[0,0]+lumas[2,0])*.5f,litMean=(lumas[0,1]+lumas[2,1])*.5f;
            Check(Mathf.Abs(lumas[0,0]-lumas[2,0])<=5f&&Mathf.Abs(lumas[0,1]-lumas[2,1])<=5f,
                SolarProof+"two separately stationary natural terrain receivers reproduce the same shadow results");
            Check(lumas[1,0]>25f&&lumas[1,1]>25f&&lumas[1,0]-shadedMean>=5f&&
                Mathf.Abs(lumas[1,1]-litMean)<=5f&&litMean-shadedMean>=5f,
                SolarProof+"actual distant terrain casts only on occluded receiver: shadowed "+shadedMean+
                "→"+lumas[1,0]+" while sunlit "+litMean+"→"+lumas[1,1]);

            // The very same actual scene returns to the original cascade configuration
            // when the sun is high or the player enters an enclosed (no field) room.
            clock=ShiftLength*.5f;UpdateAmbience();AimReceiver(1);for(int settle=0;settle<5;settle++)yield return null;
            CheckCascades(eye,false,"actual exterior noon");Snapshot(eye,"ridge-natural-noon");
            Check(world.DistantReliefSolarCasterCount==2&&sun.intensity>10000f&&Mathf.Abs(s17Lighting.CurrentSunRenderDimmer-1f)<.001f,
                SolarProof+"noon restores normal receiver range with both terrain casters and no global ridge gate");
            eye.cullingMask=oldMask;eye.fieldOfView=oldFov;eye.nearClipPlane=oldNear;
            MoveTo(Location.Maze,"test/spatial-ridge");UpdateAmbience();
            yield return null;Snapshot(eye,"ridge-natural-indoor");CheckCascades(eye,false,"sealed indoor camera");
            Check(Indoor&&!FieldVisible&&!sun.enabled&&world.DistantReliefSolarCasterCount==0,
                SolarProof+"sealed indoor retains no exterior sunlight or extended terrain shadow casters");
            Leave();UpdateAmbience();
            }finally{eye.cullingMask=oldMask;eye.fieldOfView=oldFov;eye.nearClipPlane=oldNear;}
        }
    }
}
