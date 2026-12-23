using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Sector17.EditorTools
{
    /// <summary>Renders production geometry into a transient, isolated camera scene; never saves over the open level.</summary>
    public sealed class RadtownPreview : EditorWindow
    {
        enum Subject { Building,Facade,Compound }
        Subject subject=Subject.Building;
        RadtownArchetype type=RadtownArchetype.Residential5;
        RadtownFootprint plan=RadtownFootprint.L;
        RadtownComplexKind district=RadtownComplexKind.Microdistrict;
        RadtownArchetypePreset custom;
        int seed=175;float decay=.55f,yaw=-34;
        Texture2D frame;string status="";bool stale=true;
        [MenuItem("Tools/Sector 17/Radtown Preview")]
        static void Open()=>GetWindow<RadtownPreview>("Radtown Preview");
        // Batch twin of the menu's Render actual geometry button. No edits to the open scene.
        public static void CaptureForReview()
        {
            var window=CreateInstance<RadtownPreview>();
            try{
                string dir=Path.GetFullPath("Build/RadtownRelease019/Editor-views");
                Directory.CreateDirectory(dir);
                void Save(Subject what,RadtownArchetype style,string name){
                    window.subject=what;window.type=style;window.seed=175;window.decay=.54f;window.yaw=-21f;
                    window.RenderFrame();
                    if(window.stale || !window.frame)throw new InvalidOperationException(window.status);
                    var pix=window.frame.GetPixels32();var distinct=new System.Collections.Generic.HashSet<int>();
                    int pink=0;
                    for(int i=0;i<pix.Length;i+=37){var c=pix[i];distinct.Add((c.r<<16)|(c.g<<8)|c.b);
                        if(c.r>237&&c.b>237&&c.g<28)pink++;}
                    if(distinct.Count<80 || pink>pix.Length/3700)throw new InvalidOperationException("Preview lacks a supported, nonempty render: "+name+" colours="+distinct.Count+", pink="+pink);
                    File.WriteAllBytes(Path.Combine(dir,name+".png"),window.frame.EncodeToPNG());
                    Debug.Log("RADTOWN_EDITOR_PREVIEW "+name+" colours="+distinct.Count+" pink="+pink+" "+window.status);
                }
                Save(Subject.Facade,RadtownArchetype.Residential9,"radtown-facade");
                Save(Subject.Building,RadtownArchetype.Administration,"radtown-administration");
            }finally{DestroyImmediate(window);}
        }
        void OnDisable(){if(frame)DestroyImmediate(frame);}
        void OnGUI()
        {
            EditorGUI.BeginChangeCheck();subject=(Subject)EditorGUILayout.EnumPopup("Preview",subject);
            if(subject==Subject.Compound)district=(RadtownComplexKind)EditorGUILayout.EnumPopup("Compound",district);
            else {type=(RadtownArchetype)EditorGUILayout.EnumPopup("Archetype",type);custom=(RadtownArchetypePreset)EditorGUILayout.ObjectField("Optional preset",custom,typeof(RadtownArchetypePreset),false);}
            if(subject==Subject.Building)plan=(RadtownFootprint)EditorGUILayout.EnumPopup("Footprint",plan);
            seed=EditorGUILayout.IntField("Seed",seed);
            if(subject!=Subject.Compound)decay=EditorGUILayout.Slider("Decay",decay,0,1);
            yaw=EditorGUILayout.Slider("Orbit angle",yaw,-180,180);
            if(EditorGUI.EndChangeCheck())stale=true;
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Button("Render actual geometry"))RenderFrame();
                using(new EditorGUI.DisabledScope(!frame||stale))if(GUILayout.Button("Save current PNG")){
                    string path=EditorUtility.SaveFilePanel("Save rendered HDRP frame","","Radtown-"+subject+"-"+seed,"png");
                    if(!string.IsNullOrEmpty(path))File.WriteAllBytes(path,frame.EncodeToPNG());}}
            EditorGUILayout.HelpBox(string.IsNullOrEmpty(status)?"Isolated HDRP preview. No change to your active scene.":status,MessageType.Info);
            if(frame){var rect=GUILayoutUtility.GetAspectRect(16f/9);GUI.DrawTexture(rect,frame,ScaleMode.ScaleToFit,false);}
        }
        void RenderFrame()
        {
            if(!(GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset)){status="Select the project HDRP quality before rendering.";return;}
            Scene scene=default;VolumeProfile profile=null;RenderTexture rt=null;Texture2D captured=null;var previous=RenderTexture.active;
            try{
                scene=EditorSceneManager.NewPreviewScene();
                var root=new GameObject("Radtown preview scene");SceneManager.MoveGameObjectToScene(root,scene);
                GameObject Child(string name){var o=new GameObject(name);o.transform.SetParent(root.transform,false);return o;}
                var model=Child("Production geometry");var mats=RadtownMaterialGenerator.GetMaterials();var style=custom?custom.Values:RadtownArchetypePreset.For(type);
                if(subject==Subject.Facade){
                    var module=model.AddComponent<RadtownModuleBuilder>();module.Materials=mats;
                    var m=new RadtownModuleSettings{Width=style.ModuleWidth,Height=style.FloorHeight,Decay=decay};
                    style.Apply(ref m,seed,true);module.Settings=m;module.Generate();
                }else if(subject==Subject.Compound)RadtownComplexGenerator.Build(model.transform,district,seed,new Vector2(108,96));
                else{
                    var kind=style.Archetype==RadtownArchetype.Factory?RadtownBuildingKind.Industrial:style.Archetype==RadtownArchetype.Military?RadtownBuildingKind.Military:
                        style.Archetype==RadtownArchetype.Railway?RadtownBuildingKind.Depot:style.Archetype==RadtownArchetype.Administration?RadtownBuildingKind.Administrative:RadtownBuildingKind.Residential;
                    var s=new RadtownBuildingSettings{Width=25,Depth=20,Floors=style.Floors(seed),Kind=kind,Archetype=style.Archetype,Preset=custom,Seed=seed,Decay=decay,Shape=plan};
                    RadtownBuildingGenerator.Build(model.transform,s,mats);
                }
                var draw=model.GetComponentsInChildren<Renderer>(true);if(draw.Length==0)throw new InvalidOperationException("Generator emitted no renderer.");
                var bounds=draw[0].bounds;foreach(var r in draw)bounds.Encapsulate(r.bounds);
                var cam=Child("Preview camera").AddComponent<Camera>();cam.enabled=false;cam.scene=scene;cam.fieldOfView=38;cam.allowHDR=true;
                var view=cam.GetComponent<HDAdditionalCameraData>()??cam.gameObject.AddComponent<HDAdditionalCameraData>();
                view.clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
                view.antialiasing=HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                view.volumeLayerMask=1<<27;view.volumeAnchorOverride=cam.transform;
                var normal=Quaternion.Euler(0,yaw,0)*new Vector3(0,subject==Subject.Facade?.18f:.52f,-1).normalized;
                float distance=Mathf.Max(5,bounds.extents.magnitude*3.1f);
                cam.transform.position=bounds.center+normal*distance;cam.transform.LookAt(bounds.center);cam.nearClipPlane=.1f;cam.farClipPlane=distance*4+100;
                var sun=Child("Key").AddComponent<Light>();sun.type=LightType.Directional;
                var h=sun.GetComponent<HDAdditionalLightData>()??sun.gameObject.AddComponent<HDAdditionalLightData>();sun.lightUnit=LightUnit.Lux;sun.intensity=82000;sun.shadows=LightShadows.Soft;h.interactsWithSky=true;
                sun.transform.rotation=Quaternion.Euler(41,36,0);
                var vol=Child("Preview exposure");vol.layer=27;var vv=vol.AddComponent<Volume>();vv.isGlobal=true;vv.priority=250;
                profile=CreateInstance<VolumeProfile>();vv.sharedProfile=profile;
                var env=profile.Add<VisualEnvironment>();env.skyType.Override(SkySettings.GetUniqueID(typeof(PhysicallyBasedSky)));env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
                profile.Add<PhysicallyBasedSky>().type.Override(PhysicallyBasedSkyModel.EarthAdvanced);
                var exp=profile.Add<Exposure>();exp.mode.Override(ExposureMode.Fixed);exp.fixedExposure.Override(12.8f);
                profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);profile.Add<FilmGrain>().intensity.Override(0);
                rt=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                var request=new RenderPipeline.StandardRequest{destination=rt};
                if(!RenderPipeline.SupportsRenderRequest(cam,request))throw new InvalidOperationException("HDRP camera render requests unavailable.");
                RenderPipeline.SubmitRenderRequest(cam,request);
                RenderTexture.active=rt;captured=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                captured.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);captured.Apply(false,false);
                if(frame)DestroyImmediate(frame);frame=captured;captured=null;stale=false;
                status=draw.Length+" renderers, seed "+seed+", 1280 × 720, Unity HDRP camera.";
            }catch(Exception e){stale=true;status=e.Message;Debug.LogException(e);}
            finally{RenderTexture.active=previous;if(rt)RenderTexture.ReleaseTemporary(rt);if(captured)DestroyImmediate(captured);
                if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);
                if(profile){foreach(var c in profile.components)if(c)DestroyImmediate(c);DestroyImmediate(profile);}}
        }
    }
}
