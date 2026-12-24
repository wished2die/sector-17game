using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string RustProof="Rust night DXR: ";
        const int RustW=640,RustH=360;
        GameObject rustQaRoot;
        Material[] rustQaMaterials;
        List<Renderer> rustMaskedLocally;
        Renderer rustQaWitness;
        HDAdditionalLightData rustQaFire;
        Vector3 rustQaOrigin;
        Quaternion rustQaYaw;

        // Only reachable via the explicit test switches or the Editor Play Mode review menu.
        // Never creates, overwrites, or registers a release scene.
        bool BuildNightProofWorld()
        {
            if(!SaveDisk.TestMode || started || !eye)return false;
            verifying=verifySketchWorld=true;
            verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=5;
            if(!OpenWildFixture(1,781433))return false;
            landscapeRun=true;nightVision=0;flashOn=false;weatherOverride=1;Open(null);
            monitor.Vhs=0;monitor.Pixels=0;monitor.Helmet=false;armSpace.gameObject.SetActive(false);
            noticeUntil=0;clock=((20*60+25)/1440f)*ShiftLength;UpdateAmbience();
            var center=FlatPoint(world.Base);
            // Find actual dry terrain, not a second fake sky or lighting scene.
            float best=float.PositiveInfinity;var site=center;
            for(int i=1;i<=360;i++){
                float a=i*2.39996323f,r=42f+6f*Mathf.Sqrt(i);
                var p=center+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r;
                if(!WorldBounds.Contains(p,36)||world.Sketch.Water(p)>-22||world.Sketch.Road(p)>-11||world.Sketch.Rail(p)>-15||
                   world.SketchUrbanObstacle(p,12)||world.SketchOccupied(p))continue;
                float h=world.Height(p.x,p.y),rough=0;
                foreach(var d in new[]{Vector2.right,Vector2.left,Vector2.up,Vector2.down})
                    rough+=Mathf.Abs(h-world.Height(p.x+d.x*9,p.y+d.y*9));
                if(rough<best){best=rough;site=p;}
            }
            var lights=s17Lighting.GetComponentsInChildren<Light>(true);
            var moon=Array.Find(lights,l=>l.type==LightType.Directional && l.name.IndexOf("moon",StringComparison.OrdinalIgnoreCase)>=0);
            if(!moon || !moon.enabled)return false;
            var toMoon=-moon.transform.forward;
            rustQaYaw=Quaternion.Euler(0,Mathf.Atan2(toMoon.x,toMoon.z)*Mathf.Rad2Deg-5,0);
            var basePos=new Vector3(site.x,world.Height(site.x,site.y)+.11f,site.y);
            float maxH=basePos.y;
            foreach(float x in new[]{-6f,0f,6f})foreach(float z in new[]{0f,7f,17f}){
                var p=basePos+rustQaYaw*new Vector3(x,0,z);maxH=Mathf.Max(maxH,world.Height(p.x,p.z)+.16f);
            }
            basePos.y=maxH+1f;rustQaOrigin=basePos;
            world.LoadAround(basePos,true);Teleport(basePos,rustQaYaw.eulerAngles.y);
            rustQaRoot=new GameObject("QA only | Sector 17 wet night pull-off");rustQaRoot.transform.SetPositionAndRotation(basePos,rustQaYaw);
            var shader=Shader.Find("HDRP/Lit");if(!shader||!shader.isSupported)return false;
            Material Mat(string label,Color c,float metal,float smooth,Color emissive){
                var m=new Material(shader){name="QA "+label};m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);
                m.doubleSidedGI=false;HDMaterial.ValidateMaterial(m);HDMaterial.SetEmissiveColor(m,emissive);return m;
            }
            rustQaMaterials=new[]{
                Mat("wet polished metal",new Color(.19f,.20f,.22f),.88f,.99f,Color.black),
                Mat("rough barricade",new Color(.24f,.22f,.19f),.03f,.25f,Color.black),
                Mat("oxidized steel",new Color(.18f,.20f,.21f),.58f,.44f,Color.black),
                Mat("warm lamp lens",new Color(1f,.38f,.06f),0,.38f,new Color(22f,4f,.35f)),
                Mat("off-camera witness",Color.white,0,.4f,new Color(26f,.015f,12f))};
            GameObject Box(string n,Vector3 position,Vector3 size,int mat){
                var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(rustQaRoot.transform,false);
                o.transform.localPosition=position;o.transform.localScale=size;
                Destroy(o.GetComponent<Collider>());
                var rr=o.GetComponent<Renderer>();rr.sharedMaterial=rustQaMaterials[mat];rr.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.DynamicTransform;
                return o;
            }
            // Test platform needs an unobstructed optical path; grass can otherwise intersect
            // the mirror itself, and an unrelated generated tree can mask our offscreen witness.
            // Elevate it above procedural grass, temporarily hide only geometry intersecting
            // this disposable platform, and restore every renderer after the diagnostic.
            rustMaskedLocally=new List<Renderer>();
            foreach(var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if(!r.enabled||r.transform.IsChildOf(rustQaRoot.transform))continue;
                var b=r.bounds;var c=rustQaRoot.transform.InverseTransformPoint(b.center);
                if(b.size.y>=1.2f&&b.size.y<=24f&&b.size.x<=25f&&b.size.z<=25f&&
                   Mathf.Abs(c.x)<6.7f&&c.z>-2.5f&&c.z<17.5f){rustMaskedLocally.Add(r);r.enabled=false;}
            }
            Box("Concrete plinth",new Vector3(0,-.55f,8),new Vector3(11,1.02f,17),1);
            Box("Wet test apron",new Vector3(0,-.045f,8),new Vector3(11,.09f,17),0);
            Box("Roadside sill L",new Vector3(-5.65f,.22f,9),new Vector3(.38f,.45f,13),1);
            Box("Roadside sill R",new Vector3(5.65f,.22f,9),new Vector3(.38f,.45f,13),1);
            Box("Concrete shelter",new Vector3(3.2f,.65f,10.5f),new Vector3(2.1f,1.3f,.62f),1);
            Box("Matte lunar shadow receiver",new Vector3(3.2f,.02f,7.8f),new Vector3(2.6f,.04f,5.3f),1);
            Box("Concrete shelter low",new Vector3(-3.3f,.35f,12f),new Vector3(2.3f,.7f,.63f),1);
            Box("Matte shadow receiver",new Vector3(-2.2f,.015f,7.9f),new Vector3(3.2f,.03f,1.6f),1);
            Box("Lamp guard",new Vector3(-2.4f,.36f,7.9f),new Vector3(.35f,.66f,.4f),2);
            Box("Fire basket",new Vector3(-3.5f,.39f,7.8f),new Vector3(.68f,.78f,.68f),2);
            Box("Brazier glow",new Vector3(-3.5f,.81f,7.8f),new Vector3(.51f,.11f,.51f),3);
            // Above the view frustum, but its mirror image falls near the middle of the apron.
            rustQaWitness=Box("Offscreen magenta QA witness",new Vector3(0,6.6f,13),new Vector3(2.4f,1.5f,.7f),4).GetComponent<Renderer>();
            rustQaWitness.enabled=false;
            var lamp=new GameObject("QA brazier | production light");lamp.transform.SetParent(rustQaRoot.transform,false);
            lamp.transform.localPosition=new Vector3(-3.5f,1.1f,7.8f);
            var light=lamp.AddComponent<Light>();light.type=LightType.Point;
            rustQaFire=HdrpWorldLighting.InitFireLight(light);
            eye.transform.position=basePos+rustQaYaw*new Vector3(0,3,0);
            eye.transform.rotation=rustQaYaw*Quaternion.Euler(22,0,0);eye.fieldOfView=40;
            Physics.SyncTransforms();UpdateAmbience();return true;
        }

        // Reading the active HDCamera stack prevents an asset checkbox or a disabled Volume from passing.
        bool CheckActualRustStack(bool desired)
        {
            var hd=RustRenderedCamera();var v=hd.volumeStack;
            var gi=v.GetComponent<GlobalIllumination>();var ssr=v.GetComponent<ScreenSpaceReflection>();var ao=v.GetComponent<ScreenSpaceAmbientOcclusion>();
            var rt=hd.frameSettings.IsEnabled(FrameSettingsField.RayTracing);
            var effective=rt && gi.enable.value && ssr.enabled.value && ao.intensity.value>0 &&
                gi.tracing.value==RayCastingMode.RayTracing && ssr.tracing.value==RayCastingMode.RayTracing && ao.rayTracing.value;
            var fallback=gi.enable.value && ssr.enabled.value && gi.tracing.value==RayCastingMode.RayMarching &&
                ssr.tracing.value==RayCastingMode.RayMarching && !ao.rayTracing.value;
            var filters=gi.denoise && ssr.denoise && ao.denoise;
            Debug.Log(RustProof+"actual camera frame.RT="+rt+" GI="+gi.tracing.value+"/"+gi.mode.value+" SSR="+ssr.tracing.value+"/"+ssr.mode.value+
                " GIEnabled="+gi.enable.value+" SSREnabled="+ssr.enabled.value+" AO="+ao.rayTracing.value+" AOStrength="+ao.intensity.value+" filters="+filters+" effective="+effective+" fallback="+fallback);
            return desired?effective && filters && gi.mode.value==UnityEngine.Rendering.HighDefinition.RayTracingMode.Quality &&
                ssr.mode.value==UnityEngine.Rendering.HighDefinition.RayTracingMode.Quality:!effective&&fallback&&!rt;
        }

        void ClearNightProofWorld()
        {
            if(rustMaskedLocally!=null)foreach(var r in rustMaskedLocally)if(r)r.enabled=true;
            rustMaskedLocally=null;
            if(rustQaRoot)Destroy(rustQaRoot);
            if(rustQaMaterials!=null)foreach(var m in rustQaMaterials)if(m)Destroy(m);
            rustQaRoot=null;rustQaMaterials=null;rustQaWitness=null;rustQaFire=null;
        }

        // StandardRequest renders in a separate HDRP history channel, unlike the title/game loop.
        // Never create a missing HDCamera or inspect another camera as evidence.
        HDCamera RustRenderedCamera()
        {
            const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
            var channelType=typeof(HDCamera).GetNestedType("HistoryChannel",BindingFlags.NonPublic);
            var tryGet=typeof(HDCamera).GetMethod("TryGet",flags,null,new[]{typeof(Camera),typeof(HDCamera).MakeByRefType(),typeof(int),channelType},null);
            object[] args={eye,null,0,Enum.Parse(channelType,"CustomUserHistory0")};
            if(tryGet==null || !(bool)tryGet.Invoke(null,args))throw new InvalidOperationException("The diagnostic render request did not produce its HDRP camera history.");
            return (HDCamera)args[1];
        }

        // HDRP 17.0.4's built-in CountTracedRays reduction dispatches TextureReduction
        // before binding its input texture. Reading that buffer returns invalid numbers.
        // Instead enable genuine GPU timing recorders for the actual quality ray passes.
        sealed class RustRayPassProbe : IDisposable
        {
            static readonly string[] Names={"RaytracingIndirectDiffuseEvaluation","RaytracingReflectionEvaluation",
                "RaytracingAmbientOcclusion","RaytracingDirectionalLightShadow","RaytracingLightShadow"};
            readonly ProfilingSampler[] samplers=new ProfilingSampler[Names.Length];
            readonly int[] maxCount=new int[Names.Length];
            readonly float[] maxMs=new float[Names.Length];
            internal RustRayPassProbe(){
                try{
                    var enumType=typeof(HDRenderPipeline).Assembly.GetType("UnityEngine.Rendering.HighDefinition.HDProfileId",false);
                    var method=typeof(ProfilingSampler).GetMethod("Get",BindingFlags.Public|BindingFlags.Static);
                    if(enumType==null||method==null)return;
                    var get=method.MakeGenericMethod(enumType);
                    for(int i=0;i<Names.Length;i++){
                        samplers[i]=get.Invoke(null,new[]{Enum.Parse(enumType,Names[i])}) as ProfilingSampler;
                        if(samplers[i]!=null)samplers[i].enableRecording=true;
                    }
                }catch(Exception e){Debug.LogWarning(RustProof+"optional GPU profiler unavailable: "+e.GetType().Name);}
            }
            internal void Sample(){
                for(int i=0;i<Names.Length;i++){
                    var s=samplers[i];if(s==null)continue;
                    try{
                        maxCount[i]=Math.Max(maxCount[i],s.gpuSampleCount);
                        maxMs[i]=Math.Max(maxMs[i],s.gpuElapsedTime);
                    }catch(Exception e){
                        Debug.LogWarning(RustProof+"optional GPU marker '"+Names[i]+"' unavailable: "+e.GetType().Name);
                        try{s.enableRecording=false;}catch(Exception){}
                        samplers[i]=null;
                    }
                }
            }
            internal bool Report(){
                bool all=true;
                for(int i=0;i<Names.Length;i++){
                    bool hit=maxCount[i]>0 && maxMs[i]>0 && !float.IsInfinity(maxMs[i]) && !float.IsNaN(maxMs[i]);
                    all &= hit;
                    Debug.Log(RustProof+"actual GPU profiling "+Names[i]+" samples="+maxCount[i]+" peakMs="+maxMs[i].ToString("F4")+" observed="+hit+" available="+(samplers[i]!=null));
                }
                return all;
            }
            public void Dispose(){foreach(var s in samplers)if(s!=null)try{s.enableRecording=false;}catch(Exception e){Debug.LogWarning(RustProof+"optional profiler cleanup: "+e.GetType().Name);}}
        }

        static int RustLuma(Color32 c)=>(54*c.r+183*c.g+19*c.b)>>8;
        // A/B/A scene renders must change in the same direction relative to both surrounding
        // normal frames. Reject transient noise/drift rather than counting arbitrary pixel variation.
        static int RustChangedPixels(Color32[] a,Color32[] disabled,Color32[] b,bool brighterOnly)
        {
            int changed=0;
            for(int y=RustH/8;y<7*RustH/8;y++)for(int x=RustW/10;x<9*RustW/10;x++){
                int j=y*RustW+x;int l=RustLuma(a[j]),m=RustLuma(disabled[j]),r=RustLuma(b[j]);
                int d1=m-l,d2=m-r,limit=Math.Max(4,2*Math.Abs(l-r)+2);
                if((d1>=limit&&d2>=limit)||(!brighterOnly&&d1<=-limit&&d2<=-limit))changed++;
            }
            return changed;
        }


        IEnumerator VerifyNativeNight(bool requireDxr)
        {
            if(!SaveDisk.TestMode || started || !eye || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {Check(false,RustProof+"requires title screen in a hardware HDRP test process");yield break;}
            // Batch launches have no automatic title camera frame. Attempt a genuine render
            // request using the current pipeline asset before checking native hardware support.
            if(!(RenderPipelineManager.currentPipeline is HDRenderPipeline)){
                var warm=RenderTexture.GetTemporary(320,180,24,RenderTextureFormat.ARGB32);
                try{RenderPipeline.SubmitRenderRequest(eye,new RenderPipeline.StandardRequest{destination=warm});}
                finally{RenderTexture.ReleaseTemporary(warm);}
                yield return null;
            }
            if(!(RenderPipelineManager.currentPipeline is HDRenderPipeline pipeline))
            {Check(false,RustProof+"HDRP did not initialize; rerun the GPU diagnostic without -batchmode in a normal window");yield break;}
            var oldDir=SaveDisk.SlotTestDirectory;bool oldRun=landscapeRun,oldRays=monitor.UseRays;
            var oldTarget=eye.targetTexture;bool oldEnabled=eye.enabled;var previousRT=RenderTexture.active;
            var oldFov=eye.fieldOfView;int oldPixels=monitor.Pixels;float oldVhs=monitor.Vhs;bool oldHelmet=monitor.Helmet;
            string folder=Path.Combine(Application.temporaryCachePath,"PlayerCheck",requireDxr?"RustNightDX12":"RustNightDX11");
            Directory.CreateDirectory(folder);
            SaveDisk.SlotTestDirectory=Path.Combine(folder,"Slot-"+Guid.NewGuid().ToString("N"));
            RenderTexture rt=null;Texture2D texture=null;RustRayPassProbe passProbe=null;VolumeProfile effectControl=null;
            try
            {
                bool gpuDXR=SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D12&&SystemInfo.supportsRayTracingShaders&&monitor.CanTrace;
                Check(requireDxr?gpuDXR:SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&!monitor.CanTrace,
                    RustProof+"physical device expected DXR="+requireDxr+" device="+SystemInfo.graphicsDeviceType+" "+SystemInfo.graphicsDeviceName+
                    " native shader="+SystemInfo.supportsRayTracingShaders+" pipeline="+pipeline.rayTracingSupported);
                if(requireDxr!=gpuDXR)yield break;
                monitor.UseRays=requireDxr;
                bool opened=BuildNightProofWorld();Check(opened,RustProof+"opened disposable V5 expedition, real gameplay eye and production night lighting");
                if(!opened)yield break;
                rt=RenderTexture.GetTemporary(RustW,RustH,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                eye.targetTexture=rt;eye.enabled=false;
                texture=new Texture2D(RustW,RustH,TextureFormat.RGB24,false);
                IEnumerator Frames(int n){for(int i=0;i<n;i++){UpdateAmbience();world.SubmitFocusForManualCamera();SectorCapture.Render(eye,rt);yield return null;}}
                Color32[] Read(string label){
                    var old=RenderTexture.active;
                    try{RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,RustW,RustH),0,0,false);texture.Apply(false,false);
                        if(label!=null)File.WriteAllBytes(Path.Combine(folder,label+".png"),texture.EncodeToPNG());return texture.GetPixels32();}
                    finally{RenderTexture.active=old;}
                }
                yield return Frames(28);Read("actual-night-wet-fire");
                Check(CheckActualRustStack(requireDxr),RustProof+"resolved nighttime camera stack, RT filters/quality or screen-space fallback");
                var f=rustQaFire.GetComponent<Light>();Check(f.type==LightType.Point && f.lightUnit==LightUnit.Lumen && f.intensity>=800&&f.intensity<=1200&&
                    Mathf.Abs(f.range-12)<.02f,RustProof+"test brazier uses production punctual lighting: "+f.intensity+" lm, "+f.range+"m");
                if(!requireDxr){Debug.Log(RustProof+"DX11 requested and rendered fallback; evidence="+folder);yield break;}
                var moon=Array.Find(s17Lighting.GetComponentsInChildren<HDAdditionalLightData>(true),l=>l.name.IndexOf("moon",StringComparison.OrdinalIgnoreCase)>=0);
                Check(moon && moon.GetComponent<Light>().enabled && moon.useRayTracedShadows && moon.filterTracedShadow &&
                    rustQaFire.useRayTracedShadows&&rustQaFire.filterTracedShadow,RustProof+"both moon and brazier request real filtered traced shadows");
                // GPU command markers, not counts inferred from a shader/capability checkbox.
                passProbe=new RustRayPassProbe();
                for(int i=0;i<20;i++){yield return Frames(1);passProbe.Sample();}
                bool passes=passProbe.Report();
                if(passes)Debug.Log(RustProof+"all five GPU-timed native ray passes observed");
                else Debug.LogWarning(RustProof+"GPU profiling marker coverage incomplete on this player/driver; marker results are not used as ray-count evidence. Strict per-effect GPU image controls below remain required.");
                passProbe.Dispose();passProbe=null;
                var steadyA=Read(null);yield return Frames(1);var steadyB=Read(null);
                int ns=0,large=0;double sum=0;
                for(int y=RustH/4;y<3*RustH/4;y+=2)for(int x=RustW/5;x<4*RustW/5;x+=2){
                    int j=y*RustW+x;var a=steadyA[j];var b=steadyB[j];int dl=Math.Abs((54*(a.r-b.r)+183*(a.g-b.g)+19*(a.b-b.b))>>8);
                    ns++;sum+=dl;if(dl>15)large++;
                }
                Check(sum/ns<7 && large<ns*.08,RustProof+"settled static image: mean absolute luma change="+(sum/ns).ToString("F2")+
                    "/255, pixels >15="+large+"/"+ns+" (not a claim of zero noise on every machine)");
                // Independently disable GI and AO via one diagnostic volume over the actual
                // world layer. Both tests retain native RT and the other original effects.
                var controlHost=new GameObject("QA only | ray effect A-B control");
                controlHost.transform.SetParent(rustQaRoot.transform,false);controlHost.layer=29;
                var control=controlHost.AddComponent<Volume>();control.priority=99;control.isGlobal=true;control.weight=0;
                effectControl=ScriptableObject.CreateInstance<VolumeProfile>();control.sharedProfile=effectControl;
                var giControl=effectControl.Add<GlobalIllumination>();giControl.enable.Override(false);giControl.active=false;
                var aoControl=effectControl.Add<ScreenSpaceAmbientOcclusion>();aoControl.intensity.Override(0f);aoControl.active=false;
                var giA=Read(null);giControl.active=true;control.weight=1f;
                yield return Frames(16);var giOff=Read("rtgi-disabled-control");
                Check(!RustRenderedCamera().volumeStack.GetComponent<GlobalIllumination>().enable.value,
                    RustProof+"GI-off control actually resolved on the rendered HDRP camera");
                control.weight=0f;giControl.active=false;yield return Frames(16);var giB=Read("rtgi-restored");
                int changedGi=RustChangedPixels(giA,giOff,giB,false);
                Check(changedGi>=100,RustProof+"measured actual RTGI contribution against matched controls: "+changedGi+" stable changed pixels");
                var aoA=giB;aoControl.active=true;control.weight=1f;
                yield return Frames(16);var aoOff=Read("rtao-disabled-control");
                Check(RustRenderedCamera().volumeStack.GetComponent<ScreenSpaceAmbientOcclusion>().intensity.value<.001f,
                    RustProof+"AO-off control actually resolved on the rendered HDRP camera");
                control.weight=0f;aoControl.active=false;yield return Frames(16);var aoB=Read("rtao-restored");
                int changedAo=RustChangedPixels(aoA,aoOff,aoB,true);
                Check(changedAo>=30,RustProof+"measured actual RTAO contact darkening against matched controls: "+changedAo+" stable brighter pixels when disabled");

                // Native lunar directional shadows have their own A/B control, not a proxy
                // for the brazier and not an inference from the HDRP capability setting.
                var moonLight=moon.GetComponent<Light>();var moonShadows=moonLight.shadows;
                var moonA=aoB;moonLight.shadows=LightShadows.None;
                yield return Frames(12);var moonOff=Read("moon-shadow-disabled-control");
                moonLight.shadows=moonShadows;yield return Frames(16);var moonB=Read("moon-shadow-restored");
                int changedMoon=RustChangedPixels(moonA,moonOff,moonB,true);
                Check(changedMoon>=40,RustProof+"measured actual lunar directional shadows: "+changedMoon+" stable brighter pixels when disabled");
                // Change only the brazier shadow caster setting, not light power/color or geometry.
                // The guard blocks the punctual light onto the adjacent rough receiver.
                var warmA=Read(null);var oldShadows=f.shadows;f.shadows=LightShadows.None;
                yield return Frames(12);var unshadow=Read("point-shadow-disabled-control");
                f.shadows=oldShadows;yield return Frames(16);var warmB=Read("point-shadow-restored");
                var pad=eye.WorldToViewportPoint(rustQaOrigin+rustQaYaw*new Vector3(-1.85f,.04f,7.94f));
                int darker=0,shadowSamples=0;
                for(int y=Mathf.Max(0,(int)((pad.y-.055f)*RustH));y<Mathf.Min(RustH,(int)((pad.y+.055f)*RustH));y++)
                    for(int x=Mathf.Max(0,(int)((pad.x-.09f)*RustW));x<Mathf.Min(RustW,(int)((pad.x+.09f)*RustW));x++){
                        int j=y*RustW+x;shadowSamples++;if(unshadow[j].r-Math.Max(warmA[j].r,warmB[j].r)>7)darker++;
                    }
                Check(darker>=12,RustProof+"actual punctual shadow on matte guard apron: "+darker+"/"+shadowSamples+" pixels consistently darken against unshadowed control");
                rustQaWitness.enabled=true;
                var marker=rustQaWitness.bounds;var virtualPos=marker.center;virtualPos.y=2*rustQaOrigin.y-virtualPos.y;
                var uv=eye.WorldToViewportPoint(virtualPos);
                bool hidden=!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(eye),marker);
                Check(hidden&&uv.z>0&&uv.x>.15f&&uv.x<.85f&&uv.y>.12f&&uv.y<.85f,
                    RustProof+"entire emitter outside camera frustum; its mirror projection is visible at "+uv);
                if(!hidden||uv.y<0||uv.y>1)yield break;
                yield return Frames(20);var tracedOn=Read("offscreen-witness-traced");
                rustQaWitness.enabled=false;yield return Frames(20);var tracedOff=Read("offscreen-witness-removed");
                monitor.UseRays=false;UpdateAmbience();
                yield return Frames(16);var fallbackOff=Read(null);
                Check(CheckActualRustStack(false),RustProof+"same-camera DXR-off switches back to screen-space");
                rustQaWitness.enabled=true;yield return Frames(18);var fallbackOn=Read("offscreen-witness-screen-space");
                // Ignore raw brightness; count only the magenta witness contrast in a bounded projected ROI.
                int samples=0,hits=0;float rtSum=0,ssSum=0;
                int Signal(Color32 c)=>Math.Min(c.r,c.b)-c.g;
                for(int y=Mathf.Max(0,(int)((uv.y-.16f)*RustH));y<Mathf.Min(RustH,(int)((uv.y+.16f)*RustH));y++)
                    for(int x=Mathf.Max(0,(int)((uv.x-.12f)*RustW));x<Mathf.Min(RustW,(int)((uv.x+.12f)*RustW));x++){
                        int j=y*RustW+x;float dd=Signal(tracedOn[j])-Signal(tracedOff[j]),ss=Signal(fallbackOn[j])-Signal(fallbackOff[j]);
                        samples++;rtSum+=Mathf.Max(0,dd);ssSum+=Mathf.Max(0,ss);if(dd>12&&dd-ss>10)hits++;
                    }
                Check(hits>=50 && rtSum>ssSum+samples*.6f,RustProof+"offscreen wet-surface GPU differential: "+hits+"/"+samples+" changed pixels above fallback"+
                    " mean traced="+(rtSum/samples).ToString("F2")+" screen="+(ssSum/samples).ToString("F2"));
                Debug.Log(RustProof+"evidence="+folder);
            }
            finally{
                passProbe?.Dispose();ClearNightProofWorld();if(effectControl){foreach(var c in effectControl.components)if(c)Destroy(c);Destroy(effectControl);}eye.targetTexture=oldTarget;eye.enabled=oldEnabled;eye.fieldOfView=oldFov;
                RenderTexture.active=previousRT;if(rt)RenderTexture.ReleaseTemporary(rt);if(texture)Destroy(texture);
                monitor.UseRays=oldRays;monitor.Pixels=oldPixels;monitor.Vhs=oldVhs;monitor.Helmet=oldHelmet;
                if(started){armSpace.gameObject.SetActive(true);BackToTitle();}
                SaveDisk.SlotTestDirectory=oldDir;landscapeRun=oldRun;
            }
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Sector 17/Rust Night/Frame disposable expedition (Play Mode)")]
        public static void OpenRustNightEditorPreview()
        {
            if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode from the title scene first.");
            var game=FindFirstObjectByType<SectorGame>();
            if(!game||game.started)throw new InvalidOperationException("Requires title screen, never a user's live expedition.");
            // Restore editor-only controls even when Enter Play Mode Options disables domain reload.
            // Delay until the game has stopped so that a final simulated save cannot touch real slots.
            bool beforeMode=SaveDisk.TestMode;string beforeDirectory=SaveDisk.SlotTestDirectory;
            var priorView=UnityEditor.SceneView.lastActiveSceneView;
            bool priorLighting=priorView && priorView.sceneLighting,priorGizmos=priorView && priorView.drawGizmos;
            bool priorOrtho=priorView && priorView.orthographic,priorPost=priorView && priorView.sceneViewState.showImageEffects;
            Vector3 priorPivot=priorView?priorView.pivot:Vector3.zero;Quaternion priorRotation=priorView?priorView.rotation:Quaternion.identity;
            float priorSize=priorView?priorView.size:1f,priorFov=priorView?priorView.cameraSettings.fieldOfView:60f;
            void Restore(UnityEditor.PlayModeStateChange mode){
                if(mode!=UnityEditor.PlayModeStateChange.EnteredEditMode)return;
                UnityEditor.EditorApplication.playModeStateChanged-=Restore;
                SaveDisk.TestMode=beforeMode;SaveDisk.SlotTestDirectory=beforeDirectory;
                if(priorView){
                    priorView.sceneLighting=priorLighting;priorView.drawGizmos=priorGizmos;priorView.sceneViewState.showImageEffects=priorPost;
                    priorView.cameraSettings.fieldOfView=priorFov;priorView.orthographic=priorOrtho;priorView.LookAtDirect(priorPivot,priorRotation,priorSize);priorView.Repaint();
                }
            }
            UnityEditor.EditorApplication.playModeStateChanged+=Restore;
            SaveDisk.TestMode=true;SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"RustNightEditor",Guid.NewGuid().ToString("N"));
            game.monitor.UseRays=true;
            if(!game.BuildNightProofWorld())throw new InvalidOperationException("Could not build disposable expedition.");
            // Show sky, silhouette and puddle together for the two Editor window captures.
            game.eye.transform.rotation=game.rustQaYaw*Quaternion.Euler(0,0,0);
            game.eye.fieldOfView=63;
            game.eye.transform.position=game.rustQaOrigin+game.rustQaYaw*new Vector3(.3f,1.75f,-2.5f);
            var view=UnityEditor.SceneView.lastActiveSceneView;
            if(view){
                view.sceneLighting=true;view.drawGizmos=false;view.orthographic=false;
                view.cameraSettings.fieldOfView=game.eye.fieldOfView;view.sceneViewState.showImageEffects=true;
                view.AlignViewToObject(game.eye.transform);view.Repaint();
            }
            game.StartCoroutine(game.SettleRustNightEditor());
            UnityEditor.SceneView.RepaintAll();
            Debug.Log(RustProof+"Editor preview ready. Capture Game and Scene via MCP. Exiting Play Mode discards the fixture.");
        }
        IEnumerator SettleRustNightEditor(){
            while(Application.isPlaying && rustQaRoot && landscapeRun){
                UpdateAmbience();world.TickStreamVisualFrame(PlayerPosition);yield return null;
            }
        }
#endif
    }
}
