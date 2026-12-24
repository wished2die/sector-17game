using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Sector17.Editor
{
    public static partial class FleetReview
    {
        [MenuItem("Tools/Sector 17/Fleet/Photo proofs")]
        public static void Proofs()=>Photos("Logs/Proofs",1200,true);
        [MenuItem("Tools/Sector 17/Fleet/Vehicle portraits")]
        public static void Portraits()=>Photos("Docs/Fleet/Closeups",2880,true);

        static void Photos(string dir,int width,bool cabins)
        {
            var start=SceneManager.GetActiveScene();
            if(Application.isPlaying||SceneManager.sceneCount!=1||start.isDirty||string.IsNullOrEmpty(start.path))
                throw new InvalidOperationException("Save active scene and close additive scenes first");
            string previous=start.path;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            try
            {
                Directory.CreateDirectory(dir);
                var cam=new GameObject("Fleet camera").AddComponent<Camera>();
                cam.nearClipPlane=.035f;cam.farClipPlane=180;
                var hd=cam.GetComponent<HDAdditionalCameraData>()??cam.gameObject.AddComponent<HDAdditionalCameraData>();
                hd.customRenderingSettings=true;hd.clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
                hd.antialiasing=HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing;
                foreach(var key in new[]{FrameSettingsField.ShadowMaps,FrameSettingsField.RayTracing,FrameSettingsField.SSR,FrameSettingsField.TransparentSSR,FrameSettingsField.TransparentPrepass,FrameSettingsField.SSAO,FrameSettingsField.ContactShadows})
                {
                    hd.renderingPathCustomFrameSettings.SetEnabled(key,true);
                    hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)key]=true;
                }
                var volume=new GameObject("Ambient").AddComponent<Volume>();volume.isGlobal=true;volume.priority=800;
                volume.sharedProfile=AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Materials/Vehicles/Daylight.asset");
                var profile=volume.profile;
                profile.TryGet<Exposure>(out var exposure);exposure.fixedExposure.Override(10.82f);
                profile.TryGet<GradientSky>(out var sky);sky.exposure.Override(9.9f);
                sky.middle.Override(new Color(.315f,.412f,.542f));
                sky.top.Override(new Color(.091f,.135f,.207f));
                profile.TryGet<Fog>(out var fog);fog.meanFreePath.Override(136);
                var contact=profile.Add<ContactShadows>();contact.enable.Override(true);
                profile.TryGet<ScreenSpaceAmbientOcclusion>(out var occlusion);
                occlusion.intensity.Override(2f);occlusion.directLightingStrength.Override(.63f);
                occlusion.rayTracing.Override(true);occlusion.radius.Override(1.34f);
                var shadows=profile.Add<HDShadowSettings>();shadows.maxShadowDistance.Override(32);
                var focus=profile.Add<DepthOfField>();focus.focusMode.Override(DepthOfFieldMode.Manual);
                focus.nearFocusStart.Override(.01f);focus.nearFocusEnd.Override(.02f);
                var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.transform.localScale=Vector3.one*12;
                floor.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Vehicles/Apron.mat");
                var asphalt=new Material(floor.GetComponent<Renderer>().sharedMaterial);
                asphalt.SetFloat("_SmoothnessRemapMax",.39f);
                asphalt.SetColor("_BaseColor",new Color(.289f,.29f,.31f));
                floor.GetComponent<Renderer>().sharedMaterial=asphalt;
                Sun("Sun",new Vector3(36,117,0),new Color(1,.907f,.78f),33800,true);
                Sun("Cloud",new Vector3(44,231,0),new Color(.78f,.87f,1),3800,false);
                Sun("Rim",new Vector3(19,-41,0),new Color(.85f,.91f,1),6300,false);
                for(int j=-1;j<3;j++)
                {
                    var shed=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Buildings_Rust/rt_warehouse_tower.prefab"));
                    shed.transform.position=new Vector3(5+17*j,0,-23);
                    shed.transform.rotation=Quaternion.Euler(0,5,0);
                    var other=Object.Instantiate(shed);
                    other.transform.position=new Vector3(30,0,9+17*j);
                    other.transform.rotation=Quaternion.Euler(0,-95,0);
                }
                foreach(int i in Enumerable.Range(0,7))
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(FolderPath(i));
                    var obj=Object.Instantiate(prefab);
                    var motor=obj.GetComponent<RustVehiclePhysics>();
                    float dist=new[]{7.25f,9.3f,8.35f,9.58f,13.55f,11.18f,8.87f}[i];
                    float angle=new[]{47,49,53,43,49,51,48}[i]*Mathf.Deg2Rad;
                    float h=new[]{.89f,1.01f,.76f,.99f,1.56f,1.58f,.737f}[i];
                    cam.transform.position=new Vector3(-dist*Mathf.Sin(angle),h+dist*.145f,dist*Mathf.Cos(angle));
                    cam.transform.LookAt(new Vector3(0,h,.28f));
                    cam.fieldOfView=24;
                    focus.farFocusStart.Override(dist+4.9f);
                    focus.farFocusEnd.Override(dist+22);
                    string path=dir+"/"+prefab.name;
                    Snapshot(cam,path+".png",width,width*5/8);
                    if(cabins)
                    {
                        var eye=motor.driverEye;
                        cam.transform.position=eye+new Vector3(.221f,-.012f,-.048f);
                        cam.transform.LookAt(eye+new Vector3(.113f,-.316f,.45f));cam.fieldOfView=74;
                        exposure.fixedExposure.Override(i==0?9.8f:8.86f);
                        var fill=new GameObject("Cabin bounce").AddComponent<Light>();
                        fill.type=LightType.Point;fill.lightUnit=LightUnit.Lumen;fill.range=2.2f;
                        fill.intensity=1120;fill.color=new Color(.91f,.946f,1);
                        fill.transform.position=eye+new Vector3(.302f,.137f,-.146f);
                        Snapshot(cam,path+"_Cockpit.png",Math.Min(width,1920),Math.Min(width,1920)*5/8);
                        Object.DestroyImmediate(fill.gameObject);
                        exposure.fixedExposure.Override(10.82f);
                    }
                    Object.DestroyImmediate(obj);
                }
                Object.DestroyImmediate(asphalt);
                Debug.Log("FLEET_PHOTOS "+dir);
            }
            finally
            {
                EditorSceneManager.OpenScene(previous,OpenSceneMode.Single);
            }
        }
        static string FolderPath(int i)=>FleetBuilder.Folder+"Rust_"+FleetBuilder.Names[i]+".prefab";
        static void Snapshot(Camera cam,string path,int w,int h)
        {
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var active=RenderTexture.active;var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
            try
            {
                cam.targetTexture=rt;cam.aspect=(float)w/h;
                for(int k=0;k<4;k++)cam.Render();
                RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();
                File.WriteAllBytes(path,tex.EncodeToPNG());
                if(w==2880)
                {
                    Directory.CreateDirectory("Docs/Fleet/Discord");
                    File.WriteAllBytes("Docs/Fleet/Discord/"+Path.GetFileNameWithoutExtension(path)+".jpg",tex.EncodeToJPG(94));
                }
            }
            finally{RenderTexture.active=active;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);}
        }
    }
}
