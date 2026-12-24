using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace Sector17.Editor
{
    public static partial class FleetReview
    {
        const string QA="Assets/Scenes/FleetQA.unity";
        static Material Ground()
        {
            string path="Assets/Materials/Vehicles/Apron.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){
                mat=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/ArchitectureRust/MAT_AR57_CrackedConcrete.mat"));
                AssetDatabase.CreateAsset(mat,path);
            }
            mat.SetTextureScale("_BaseColorMap",Vector2.one*22);
            mat.SetColor("_BaseColor",new Color(.44f,.42f,.39f));
            mat.SetFloat("_SmoothnessRemapMin",.26f);mat.SetFloat("_SmoothnessRemapMax",.75f);
            HDMaterial.ValidateMaterial(mat);EditorUtility.SetDirty(mat);return mat;
        }
        static void Sun(string name,Vector3 direction,Color color,float intensity,bool shadows)
        {
            var obj=new GameObject(name);obj.transform.rotation=Quaternion.Euler(direction);
            var light=obj.AddComponent<Light>();light.type=LightType.Directional;
            var data=obj.GetComponent<HDAdditionalLightData>()??obj.AddComponent<HDAdditionalLightData>();
            light.lightUnit=LightUnit.Lux;light.intensity=intensity;light.color=color;
            light.shadows=shadows?LightShadows.Soft:LightShadows.None;data.angularDiameter=2;
        }
        static T Add<T>(VolumeProfile p) where T:VolumeComponent
        {
            if(!p.TryGet<T>(out var v)){v=p.Add<T>();AssetDatabase.AddObjectToAsset(v,p);}
            EditorUtility.SetDirty(v);return v;
        }
        static VolumeProfile Lighting(bool dark)
        {
            string path="Assets/Materials/Vehicles/"+(dark?"Floodlight":"Daylight")+".asset";
            var p=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if(!p){p=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(p,path);}
            var env=Add<VisualEnvironment>(p);env.skyType.Override(SkySettings.GetUniqueID(typeof(GradientSky)));
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var sky=Add<GradientSky>(p);sky.top.Override(new Color(.075f,.164f,.309f));sky.middle.Override(new Color(.61f,.65f,.7f));
            sky.bottom.Override(new Color(.145f,.12f,.098f));sky.skyIntensityMode.Override(SkyIntensityMode.Exposure);sky.exposure.Override(dark?-3:9);
            var fog=Add<Fog>(p);fog.enabled.Override(true);fog.enableVolumetricFog.Override(true);
            fog.meanFreePath.Override(dark?96:220);fog.baseHeight.Override(-2);fog.maximumHeight.Override(55);fog.depthExtent.Override(90);
            var exposure=Add<Exposure>(p);exposure.mode.Override(ExposureMode.Fixed);exposure.fixedExposure.Override(dark?2.95f:10.46f);
            Add<Tonemapping>(p).mode.Override(TonemappingMode.ACES);
            var bloom=Add<Bloom>(p);bloom.intensity.Override(dark?.21f:.06f);bloom.threshold.Override(1.14f);
            var refl=Add<ScreenSpaceReflection>(p);refl.enabled.Override(true);refl.enabledTransparent.Override(true);
            refl.tracing.Override(dark?RayCastingMode.RayTracing:RayCastingMode.RayMarching);
            refl.mode.Override(RayTracingMode.Quality);refl.quality.Override(ScalableSettingLevelParameter.LevelCount);
            refl.minSmoothness=.18f;refl.smoothnessFadeStart=.24f;refl.rayLength=70;
            refl.sampleCount.Override(2);refl.bounceCount.Override(1);refl.denoise=true;
            var ao=Add<ScreenSpaceAmbientOcclusion>(p);ao.intensity.Override(1.2f);ao.rayTracing.Override(dark);
            EditorUtility.SetDirty(p);return p;
        }
        [MenuItem("Tools/Sector 17/Fleet/Lineup")]
        public static void Day()=>Show(false);
        [MenuItem("Tools/Sector 17/Fleet/Night")]
        public static void Night()=>Show(true);
        static void Show(bool dark)
        {
            var current=SceneManager.GetActiveScene();
            if(Application.isPlaying||current.isDirty)throw new InvalidOperationException("Save active scene first");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var surface=GameObject.CreatePrimitive(PrimitiveType.Plane);surface.name="Concrete apron";
            surface.transform.localScale=Vector3.one*12;surface.GetComponent<Renderer>().sharedMaterial=Ground();
            var volume=new GameObject("Atmosphere").AddComponent<Volume>();volume.isGlobal=true;volume.priority=150;
            volume.sharedProfile=Lighting(dark);
            Sun("Key",new Vector3(45,133,0),dark?new Color(.45f,.68f,1):new Color(1,.875f,.731f),dark?48:19400,true);
            Sun("Fill",new Vector3(36,278,0),dark?new Color(.39f,.64f,1):new Color(.66f,.78f,1),dark?27:7500,false);
            var manager=Resources.Load<VehicleSpawnerManager>("Sector17/VehicleSpawnerManager");
            var ids=dark?new[]{3,4}:new[]{0,6,2,1,3,5,4};
            foreach(var k in Enumerable.Range(0,ids.Length))
            {
                var car=(GameObject)PrefabUtility.InstantiatePrefab(manager.vehicles[ids[k]].gameObject);
                car.transform.position=dark?new Vector3(k==0?2.52f:-2.73f,0,k==0?.93f:0):new Vector3((3-k)*3.76f,0,0);
                car.transform.rotation=Quaternion.Euler(0,dark?(k==0?19:-31):29,0);
                if(dark)
                {
                    foreach(var l in car.GetComponentsInChildren<Light>())if(l.name.StartsWith("Driving"))l.enabled=true;
                    var m=car.transform.Find("SM_Lighting").GetComponent<Renderer>();
                    m.sharedMaterials=m.sharedMaterials.Select(a=>a.name=="LensOff"?AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RustCar/Lens.mat"):a).ToArray();
                }
            }
            for(int j=0;j<3;j++)
            {
                string key=new[]{"rt_warehouse_tower","rt_roadside_checkpoint","rt_raidbase_2floor"}[j];
                var building=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Buildings_Rust/"+key+".prefab"));
                building.transform.position=new Vector3((j-1)*21,0,-23-j*4);
            }
            if(dark)Sun("Warm edge",new Vector3(31,226,0),new Color(1,.57f,.24f),28,false);
            var cam=new GameObject("Main Camera").AddComponent<Camera>();cam.tag="MainCamera";cam.gameObject.AddComponent<AudioListener>();
            cam.transform.position=dark?new Vector3(.1f,2.3f,14.2f):new Vector3(-4.2f,10.2f,28.5f);
            Vector3 target=dark?new Vector3(-.6f,1.38f,.86f):new Vector3(0,1,0);
            cam.transform.LookAt(target);cam.fieldOfView=dark?31:28;cam.nearClipPlane=.1f;
            var hd=cam.GetComponent<HDAdditionalCameraData>()??cam.gameObject.AddComponent<HDAdditionalCameraData>();
            hd.customRenderingSettings=true;hd.clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
            foreach(var key in new[]{FrameSettingsField.RayTracing,FrameSettingsField.SSR,FrameSettingsField.TransparentSSR,FrameSettingsField.TransparentPrepass,FrameSettingsField.SSAO})
            {
                hd.renderingPathCustomFrameSettings.SetEnabled(key,key!=FrameSettingsField.RayTracing||dark);
                hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)key]=true;
            }
            var view=SceneView.lastActiveSceneView;
            if(view){view.sceneLighting=true;view.drawGizmos=false;view.orthographic=false;view.LookAtDirect(target,cam.transform.rotation,dark?4.8f:7.85f);view.Repaint();}
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,dark?"Assets/Scenes/FleetNightQA.unity":QA);
            Selection.activeObject=null;
        }
        [MenuItem("Tools/Sector 17/Fleet/Capture")]
        public static void Capture()
        {
            var cam=Camera.main;bool dark=cam.GetComponent<HDAdditionalCameraData>().renderingPathCustomFrameSettings.IsEnabled(FrameSettingsField.RayTracing);
            var prev=RenderTexture.active;var old=cam.targetTexture;
            var rt=RenderTexture.GetTemporary(2560,dark?1440:1230,24,RenderTextureFormat.ARGB32);
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try
            {
                cam.targetTexture=rt;
                for(int i=0;i<6;i++)cam.Render();
                RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
                Directory.CreateDirectory("Docs/Fleet");
                File.WriteAllBytes("Docs/Fleet/"+(dark?"Night":"Lineup")+".png",tex.EncodeToPNG());
                var hdCamera=HDCamera.GetOrCreate(cam);
                var stack=hdCamera.volumeStack.GetComponent<ScreenSpaceReflection>();
                Debug.Log($"FLEET_CAPTURE {dark} hardware={SystemInfo.supportsRayTracingShaders} frame={hdCamera.frameSettings.IsEnabled(FrameSettingsField.RayTracing)} {stack.tracing.value} {stack.enabled.value} transparent={stack.enabledTransparent.value}");
            }
            finally{RenderTexture.active=prev;cam.targetTexture=old;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);}
        }
    }
}
