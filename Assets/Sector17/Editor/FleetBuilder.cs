using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace Sector17.Editor
{
    public static class FleetBuilder
    {
        public const string Folder="Assets/Prefabs/Vehicles/";
        const string Mats="Assets/Materials/Vehicles/", Maps="Assets/Textures/Vehicles/";
        public static readonly string[] Names="Buggy_2Mod Pickup_3Mod Sedan_Scrap Armored_RaidCar HeavyTruck_6x6 Camper_Van Muscle_Interceptor".Split(' ');
        static readonly string[] Titles={"Разведчик","Пикап","Седан","Броневик","Цистерна 6×6","Кемпер","Перехватчик"};
        static readonly string[] Paints="Mustard Verdigris Cobalt Gunmetal Olive Ivory OxBlood".Split(' ');
        static readonly Dictionary<string,Material> palette=new();
        static Texture2D Texture(string file,bool normal=false,bool linear=false)
        {
            string path=Maps+file;
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            var kind=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            if(imp.textureType!=kind || imp.sRGBTexture==linear || imp.maxTextureSize!=2048)
            {
                imp.textureType=kind;imp.sRGBTexture=!linear;imp.maxTextureSize=2048;imp.anisoLevel=6;imp.SaveAndReimport();
            }
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!tex||tex.width!=2048||tex.height!=2048)throw new InvalidDataException(path);
            return tex;
        }
        static void Lit(string name,string albedo,string normal,string mask,Color tint,float depth=1)
        {
            var path=Mats+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("HDRP/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",tint);
            mat.SetTexture("_BaseColorMap",Texture(albedo));
            mat.SetTexture("_NormalMap",Texture(normal,true,true));
            mat.SetTexture("_MaskMap",Texture(mask+"_Mask.png",false,true));
            mat.SetFloat("_NormalScale",depth);mat.SetFloat("_ReceivesSSR",1);
            if(name=="Glass")
            {
                mat.SetFloat("_SurfaceType",1);mat.SetFloat("_BlendMode",0);mat.SetFloat("_DoubleSidedEnable",1);
                mat.SetFloat("_TransparentZWrite",0);mat.SetFloat("_ReceivesSSRTransparent",1);
                mat.SetFloat("_TransparentDepthPrepassEnable",1);mat.SetFloat("_Ior",1.51f);mat.renderQueue=3000;
            }
            if(!HDMaterial.ValidateMaterial(mat))throw new InvalidDataException(name);
            EditorUtility.SetDirty(mat);palette[name]=mat;
        }
        static void Materials()
        {
            foreach(var name in Paints)Lit(name,name+".png","Paint_Normal.png","Paint",Color.white,.68f);
            const string rough="rusty_metal_04_nor_gl.jpg";
            Lit("Steel","Steel.png",rough,"Steel",Color.white,.42f);
            Lit("Frame","Steel.png",rough,"Steel",new Color(.22f,.24f,.235f),.65f);
            Lit("Rust","rusty_metal_04_Diffuse.jpg",rough,"Rust",Color.white,.87f);
            Lit("Canvas","denim_fabric_Diffuse.jpg","denim_fabric_nor_gl.jpg","Canvas",new Color(.62f,.44f,.31f));
            Lit("Rubber","Tire.png","rubber_tiles_nor_gl.jpg","Tire",Color.white,.19f);
            Lit("Instrument","Instrument.png","Glass_Normal.png","Glass",Color.white,.13f);
            Lit("Glass","Glass.png","Glass_Normal.png","Glass",Color.white);
            Lit("Solar","Cobalt.png","Glass_Normal.png","Glass",new Color(.12f,.18f,.36f));
            Lit("Signal","Mustard.png","Paint_Normal.png","Paint",new Color(1,.68f,.27f));
            foreach(var pair in new[]{("Stop","Brake"),("Lamp","LensOff"),("On","Lens"),("LitStop","BrakeOn"),("Reflector","Reflector")})
                palette[pair.Item1]=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RustCar/"+pair.Item2+".mat");
        }
        static Transform Child(Transform parent,string name,Vector3 position=default)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=position;return t;
        }
        static Light Beam(Transform root,string name,Vector3 position,bool stop=false)
        {
            var t=Child(root,name,position);t.localRotation=Quaternion.Euler(stop?0:6,stop?180:0,0);
            var light=t.gameObject.AddComponent<Light>();light.type=LightType.Spot;
            var hd=t.GetComponent<HDAdditionalLightData>()??t.gameObject.AddComponent<HDAdditionalLightData>();
            light.range=stop?4:57;light.spotAngle=stop?91:48;light.innerSpotAngle=stop?52:24;
            light.color=stop?new Color(1,.029f,.009f):new Color(1,.807f,.56f);
            light.lightUnit=LightUnit.Lumen;light.intensity=stop?82:2300;
            hd.volumetricDimmer=.4f;hd.includeForRayTracing=true;
            if(!stop){light.shadows=LightShadows.Soft;hd.useScreenSpaceShadows=true;hd.useRayTracedShadows=true;hd.filterTracedShadow=true;}
            light.enabled=false;return light;
        }
        static RustVehiclePhysics Make(int i)
        {
            string name="Rust_"+Names[i];
            var src=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Vehicles/"+name+".fbx");
            var obj=Object.Instantiate(src);obj.name=name;var t=obj.transform;
            try
            {
                float half=new[]{1.91f,2.59f,2.325f,2.51f,3.92f,2.86f,2.48f}[i];
                float w=new[]{.86f,1,.91f,1.13f,1.21f,1.02f,.98f}[i];
                float belt=new[]{1.09f,1.32f,1.02f,1.42f,1.84f,1.37f,1.035f}[i];
                float roof=new[]{1.81f,2.13f,1.53f,2.13f,3.04f,2.56f,1.425f}[i];
                float nose=new[]{.58f,.97f,1.04f,1,3.73f,2.21f,.82f}[i];
                float tail=new[]{-.87f,-.78f,-1.43f,-1.79f,1.29f,-2.78f,-1.44f}[i];
                float lampY=new[]{.832f,.922f,.688f,.924f,1.281f,.824f,.721f}[i];
                var rb=obj.AddComponent<Rigidbody>();rb.isKinematic=true;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                var car=obj.AddComponent<RustVehiclePhysics>();
                car.vehicleName=Titles[i];car.mass=new[]{1100,1960,1460,3640,4200,2690,1690}[i];
                car.maxMotorTorque=new[]{315,435,241,465,735,394,629}[i];
                car.maxSpeedKmh=new[]{156,116,128,78,87,102,148}[i];
                car.suspensionDistance=new[]{.32f,.29f,.19f,.28f,.34f,.26f,.16f}[i];
                car.springForce=new[]{28800,46500,42500,84300,72300,62600,57300}[i];
                car.damperForce=new[]{3500,5300,4370,8760,8150,6520,5580}[i];
                car.rollStiffness=new[]{7300,12400,9900,20500,21800,16700,13900}[i];
                car.frontGrip=new[]{1.53f,1.42f,1.29f,1.62f,1.42f,1.32f,1.37f}[i];
                car.rearGrip=new[]{1.36f,1.45f,1.33f,1.67f,1.58f,1.44f,.91f}[i];
                car.launchAcceleration=new[]{8.6f,5.75f,4.27f,2.4f,3.18f,4.23f,6.45f}[i];
                car.lockAngle=new[]{42,34,32,28,30,31,33}[i];car.reinforcedRam=i==3;
                car.pitchScale=new[]{1.24f,.96f,1.09f,.76f,.67f,.89f,1.16f}[i];
                car.drivetrain=i==2?RustVehiclePhysics.DriveLayout.Front:i==6?RustVehiclePhysics.DriveLayout.Rear:RustVehiclePhysics.DriveLayout.All;
                car.driverEye=new Vector3(-.4f,Mathf.Min(belt+.332f,roof-.155f),new[]{-.15f,.06f,.04f,.01f,2.6f,1.11f,-.13f}[i]);
                car.bodySize=new Vector3(2*w+.28f,roof+(i==4||i==5?.41f:.1f),2*half+(i==3?1.4f:.65f));
                car.centreOfMass=new Vector3(0,belt*.506f,i==4?.37f:.08f);
                var mesh=t.GetComponentsInChildren<MeshRenderer>();
                palette["Paint"]=palette[Paints[i]];
                foreach(var renderer in mesh)
                {
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>palette[m.name.Replace("Fleet_","")]).ToArray();
                    renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.DynamicTransform;
                }
                var wheelNames=(i==4?"FL FR ML MR RL RR":"FL FR RL RR").Split(' ');
                var wheels=wheelNames.Select(n=>t.Find("Wheel_"+n)).ToArray();
                var colliders=Child(t,"Colliders");
                float r=wheels[0].localPosition.y;
                float highGear=5700f*2*Mathf.PI*r*.06f/car.maxSpeedKmh;
                car.gearRatios=(i==0||i==4||i==6?new[]{4.5f,3.2f,2.35f,1.72f,1.31f,1}:new[]{4.1f,2.78f,1.98f,1.39f,1}).Select(v=>v*highGear).ToArray();
                var contacts=wheels.Select(wheel=>{
                    float loaded=car.suspensionDistance*.5f;
                    var wc=Child(t,"Contact_"+wheel.name,wheel.localPosition+Vector3.up*loaded).gameObject.AddComponent<WheelCollider>();
                    wc.mass=car.mass/(wheels.Length*12);wc.radius=r;wc.wheelDampingRate=.45f;wc.enabled=false;
                    return wc;
                }).ToArray();
                car.Tune(rb,contacts);
                void Hull(string key,Vector3 pos,Vector3 size)
                {
                    var child=Child(colliders,key,pos);child.gameObject.layer=8;
                    child.gameObject.AddComponent<BoxCollider>().size=size;
                }
                Hull("Cab",new Vector3(0,(roof+r)/2,(nose+tail)/2),new Vector3(w*1.83f,roof-r,nose-tail));
                Hull("Rails",new Vector3(0,r+.119f,0),new Vector3(w*1.61f,.41f,half*2));
                Hull("Bumper",new Vector3(0,r+.163f,half+.071f),new Vector3(2*w,.37f,i==3?1.08f:.33f));
                Hull("Engine",new Vector3(0,(r+belt)/2,(half+nose)/2),new Vector3(1.75f*w,belt-r,half-nose));
                if(i!=5)Hull("Rear",new Vector3(0,(r+(i==4?2.67f:belt))/2,(tail-half)/2),new Vector3(w*1.87f,(i==4?2.67f:belt)-r,tail+half));
                var fronts=new List<Light>();var stops=new List<Light>();
                foreach(int s in new[]{-1,1})
                {
                    fronts.Add(Beam(t,"Driving "+s,new Vector3(s*w*.731f,lampY,half+.306f)));
                    stops.Add(Beam(t,"Brake "+s,new Vector3(s*w*.762f,i==2||i==6?.756f:r+.308f,-half-.18f),true));
                }
                car.auxiliary=i==5?new[]{Beam(t,"Roof L",new Vector3(-.43f,roof+.13f,1.72f)),Beam(t,"Roof R",new Vector3(.43f,roof+.13f,1.72f))}:Array.Empty<Light>();
                var so=new SerializedObject(car);
                void Assign(string key,Object value)=>so.FindProperty(key).objectReferenceValue=value;
                void Many(string key,Object[] values)
                {
                    var p=so.FindProperty(key);p.arraySize=values.Length;
                    for(int j=0;j<values.Length;j++)p.GetArrayElementAtIndex(j).objectReferenceValue=values[j];
                }
                Many("wheels",contacts);Many("wheelMeshes",wheels);Assign("steeringWheel",t.Find("Steering_Wheel"));
                Many("headlights",fronts.ToArray());Many("brakeLights",stops.ToArray());
                Many("lenses",mesh.Where(m=>m.sharedMaterials.Contains(palette["Lamp"])).ToArray());
                Assign("chassis",t.Find("SM_Lighting").GetComponent<Renderer>());
                Assign("lensOn",palette["On"]);Assign("lensOff",palette["Lamp"]);Assign("stopOn",palette["LitStop"]);Assign("stopOff",palette["Stop"]);
                so.ApplyModifiedPropertiesWithoutUndo();
                obj.AddComponent<RustCarAudio>();
                var interact=obj.AddComponent<RustRangeInteractable>();interact.Car=car;interact.Title=car.vehicleName;
                var bank=RustVfxBank.Current;var effects=Child(t,"Effects");
                var dust=contacts.Select((wc,j)=>RustVfxParticles.Create(effects,"Dust "+j,j%2==0?bank.dust:bank.dustVariant,
                    wc.transform.localPosition,96,1.7f,.45f,.73f,Color.white,0)).ToArray();
                Vector3 outlet=i==6?new Vector3(1.03f,.42f,-.94f):new Vector3(.59f,r-.04f,-half-.19f);
                var smoke=RustVfxParticles.Create(effects,"Exhaust",bank.exhaust,outlet,80,1.3f,.23f,.65f,Color.white,0);
                var sparks=RustVfxParticles.Create(effects,"Impact",bank.impact,Vector3.zero,80,.36f,.09f,4f,Color.white,0,true);
                var rig=obj.AddComponent<RustCarVFX>();rig.Configure(contacts,dust,smoke,sparks,bank.tread);
                var fx=new SerializedObject(rig);fx.FindProperty("exhaustOutlet").vector3Value=outlet;fx.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(obj,Folder+name+".prefab").GetComponent<RustVehiclePhysics>();
            }
            finally{Object.DestroyImmediate(obj);}
        }
        [MenuItem("Tools/Sector 17/Fleet/Rebuild prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(Mats);AssetDatabase.Refresh();
            Materials();
            var obj=new GameObject("VehicleSpawnerManager");
            try
            {
                var manager=obj.AddComponent<VehicleSpawnerManager>();
                manager.vehicles=Enumerable.Range(0,7).Select(Make).ToArray();
                PrefabUtility.SaveAsPrefabAsset(obj,"Assets/Resources/Sector17/VehicleSpawnerManager.prefab");
                AssetDatabase.SaveAssets();Debug.Log("FLEET_READY");
            }
            finally{Object.DestroyImmediate(obj);}
        }
    }
}
