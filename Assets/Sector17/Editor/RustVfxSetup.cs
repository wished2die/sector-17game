using System;
using System.Collections.Generic;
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
    /// <summary>Repeatable import, shared materials, one master pickup and one scanned campfire prefab.</summary>
    public static class RustVfxSetup
    {
        const string Textures="Assets/Textures/Environment/VFX/";
        const string Generated="Assets/Sector17/RustVFX/Materials/";
        const string Scanned="Assets/Sector17/RustEnvironment048/Generated/Prefabs/";
        const string BankPath="Assets/Resources/Sector17/RustVfxBank.asset";
        const string CampPath="Assets/Resources/Sector17/RustCampfire.prefab";
        const string Pickup="Assets/Prefabs/RustCar.prefab";
        const string PickupChild="RustCar VFX | authored particle rig";

        static Texture2D TextureAt(string path)
        {
            if(!File.Exists(path))throw new FileNotFoundException("Verified VFX texture missing",path);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(!importer)throw new InvalidDataException(path);
            bool dirty=importer.textureType!=TextureImporterType.Default||!importer.sRGBTexture||!importer.mipmapEnabled||
                !importer.alphaIsTransparency||importer.alphaSource!=TextureImporterAlphaSource.FromInput||importer.wrapMode!=TextureWrapMode.Clamp||
                importer.filterMode!=FilterMode.Trilinear;
            if(dirty)
            {
                importer.textureType=TextureImporterType.Default;importer.sRGBTexture=true;importer.mipmapEnabled=true;
                importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=true;
                importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Trilinear;importer.textureCompression=TextureImporterCompression.CompressedHQ;
                importer.maxTextureSize=2048;importer.SaveAndReimport();
            }
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!texture||texture.width<32||texture.height<32)throw new InvalidDataException("Invalid real transparent texture "+path);
            return texture;
        }

        static Material Particle(string name,Texture2D texture,float softness,float emissive,float night,float alpha)
        {
            var shader=Shader.Find("Sector17/HDRP/SoftRecordedParticles");
            if(!shader||!shader.isSupported)throw new InvalidDataException("Native HDRP particle shader missing/unsupported.");
            string path=Generated+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(shader){name=name};AssetDatabase.CreateAsset(mat,path);}else mat.shader=shader;
            mat.SetTexture("_MainTex",texture);
            mat.SetColor("_Tint",Color.white);mat.SetFloat("_SoftDistance",softness);mat.SetFloat("_Emissive",emissive);
            mat.SetFloat("_AmbientTint",night);mat.SetFloat("_Opacity",alpha);mat.renderQueue=name=="TireTread"?2996:3000;
            EditorUtility.SetDirty(mat);return mat;
        }

        static Material Charred(string name,string sourcePath,Color tint)
        {
            var source=AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if(!source||!source.GetTexture("_BaseColorMap"))throw new InvalidDataException("Real PBR source for "+name+" missing.");
            string path=Generated+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(source){name=name};AssetDatabase.CreateAsset(mat,path);}
            else{mat.shader=source.shader;mat.CopyPropertiesFromMaterial(source);}
            mat.SetColor("_BaseColor",tint);mat.SetFloat("_Metallic",0);mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",0);
            mat.SetFloat("_Smoothness",.27f);mat.SetFloat("_SmoothnessRemapMin",.07f);mat.SetFloat("_SmoothnessRemapMax",.33f);
            mat.SetTexture("_EmissiveColorMap",source.GetTexture("_BaseColorMap"));
            HDMaterial.SetEmissiveColor(mat,new Color(.006f,.002f,.0003f));HDMaterial.ValidateMaterial(mat);
            EditorUtility.SetDirty(mat);return mat;
        }

        static GameObject Spawn(string path,Scene scene,Transform parent,Vector3 position,Quaternion rotation,float scale)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!prefab)throw new FileNotFoundException("Scanned prop prefab missing.",path);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localRotation=rotation;go.transform.localScale=Vector3.one*scale;
            foreach(var collider in go.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            return go;
        }

        static void SetRealMaterial(GameObject go,Material material,List<Renderer> output)
        {
            foreach(var renderer in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)slots[i]=material;
                renderer.sharedMaterials=slots;output.Add(renderer);
            }
        }

        static GameObject MakeCampfire(RustVfxBank bank)
        {
            var scene=EditorSceneManager.NewPreviewScene();
            GameObject root=null;
            try
            {
                root=new GameObject("RustCampfire");SceneManager.MoveGameObjectToScene(root,scene);
                var firePit=Spawn(Scanned+"stone_fire_pit.prefab",scene,root.transform,Vector3.zero,Quaternion.identity,1f);
                firePit.name="Scanned stone ring and fuel bed";
                var coll=root.AddComponent<BoxCollider>();coll.center=Vector3.up*.14f;coll.size=new Vector3(.87f,.30f,.87f);root.layer=8;
                var chars=Charred("CharredScannedWood","Assets/Sector17/RustEnvironment048/Generated/Materials/dead_tree_trunk_dead_tree_trunk.mat",new Color(.14f,.105f,.078f));
                var coalMat=Charred("ScannedCoal","Assets/Sector17/RustEnvironment048/Generated/Materials/rock_moss_set_01_rock_moss_set_01.mat",new Color(.075f,.061f,.05f));
                var coals=new List<Renderer>(10);
                // Reuse actual natural log meshes and rock variants, not generated cubes or noise textures.
                for(int i=0;i<3;i++)
                {
                    var q=Quaternion.Euler(0,22+i*61,0);
                    var log=Spawn(Scanned+"dead_tree_trunk.prefab",scene,root.transform,new Vector3(0,.15f+i*.057f,0),q,.28f);
                    log.name="Scanned charred crossed log "+i;SetRealMaterial(log,chars,coals);
                }
                for(int i=0;i<7;i++)
                {
                    var p=Quaternion.Euler(0,51.42f*i,0)*Vector3.forward*(i%2==0?.22f:.15f);
                    var coal=Spawn(Scanned+"rock_moss_set_01_"+(i%6).ToString("00")+".prefab",scene,root.transform,
                        p+Vector3.up*.11f,Quaternion.Euler(0,i*38f,0),.055f+.009f*(i%3));
                    coal.name="Scanned charcoal chunk "+i;SetRealMaterial(coal,coalMat,coals);
                }
                var hot=new GameObject("Lit state | flames, embers, smoke, one physical light and crackle");
                SceneManager.MoveGameObjectToScene(hot,scene);hot.transform.SetParent(root.transform,false);hot.SetActive(false);
                var primary=RustVfxParticles.Create(hot.transform,"Photographed central flames",bank.flame,new Vector3(0,.28f,0),32,.66f,.86f,.66f,
                    new Color(1,.93f,.77f,.88f),9);
                var secondary=RustVfxParticles.Create(hot.transform,"Photographed secondary flame sheets",bank.flame,new Vector3(.04f,.42f,.035f),24,.49f,.65f,.91f,
                    new Color(1,.68f,.36f,.51f),5.5f);
                var embers=RustVfxParticles.Create(hot.transform,"Photo embers",bank.ember,new Vector3(0,.45f,0),54,1.66f,.073f,1.1f,
                    new Color(1,.68f,.26f,.96f),14,true);
                var smoke=RustVfxParticles.Create(hot.transform,"Rising soft smoke",bank.smoke,new Vector3(.05f,.64f,0),72,3.8f,.78f,.69f,
                    new Color(.30f,.30f,.33f,.33f),8);
                var pMain=primary.main;pMain.startSize3D=true;pMain.startSizeX=new ParticleSystem.MinMaxCurve(.42f,.63f);pMain.startSizeY=new ParticleSystem.MinMaxCurve(.68f,.96f);pMain.startSizeZ=.6f;
                var sMain=secondary.main;sMain.startSize3D=true;sMain.startSizeX=new ParticleSystem.MinMaxCurve(.27f,.43f);sMain.startSizeY=new ParticleSystem.MinMaxCurve(.43f,.75f);sMain.startSizeZ=.35f;
                var drift=smoke.velocityOverLifetime;drift.enabled=true;drift.space=ParticleSystemSimulationSpace.World;drift.x=.16f;drift.z=.09f;
                var lightObj=new GameObject("Physical 930 lumen shielded campfire");SceneManager.MoveGameObjectToScene(lightObj,scene);
                lightObj.transform.SetParent(hot.transform,false);lightObj.transform.localPosition=Vector3.up*.78f;
                var glow=lightObj.AddComponent<Light>();glow.type=LightType.Point;glow.lightUnit=LightUnit.Lumen;
                glow.useColorTemperature=false;glow.color=new Color32(255,120,36,255);glow.intensity=930f;glow.range=12;glow.shadows=LightShadows.Soft;
                var hd=glow.GetComponent<HDAdditionalLightData>();if(!hd)hd=glow.gameObject.AddComponent<HDAdditionalLightData>();
                hd.shapeRadius=.23f;hd.lightDimmer=.28f;hd.volumetricDimmer=.32f;hd.includeForRayTracing=true;hd.useScreenSpaceShadows=true;hd.useRayTracedShadows=true;hd.filterTracedShadow=true;hd.numRayTracingSamples=4;
                var audio=RealEnvironmentAudio.AttachFire(hot.transform);
                if(!audio||!audio.clip)throw new InvalidDataException("Existing recorded campfire audio unavailable; no duplicate or synthesized clip allowed.");
                var rig=root.AddComponent<RustCampfire>();rig.Configure(hot,glow,primary,secondary,embers,smoke,coals.ToArray());
                RustCampfireRefinement.Refine(root);
                var prefab=PrefabUtility.SaveAsPrefabAsset(root,CampPath);
                if(!prefab)throw new IOException("Unable to save real campfire prefab.");
                return prefab;
            }
            finally{if(root)Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);}
        }

        static void MakePickup(RustVfxBank bank)
        {
            var root=PrefabUtility.LoadPrefabContents(Pickup);
            try
            {
                if(!root.GetComponent<RustCarController>())throw new InvalidDataException("Actual physical pickup controller missing.");
                var old=root.transform.Find(PickupChild);if(old)Object.DestroyImmediate(old.gameObject);
                var group=new GameObject(PickupChild);SceneManager.MoveGameObjectToScene(group,root.scene);group.transform.SetParent(root.transform,false);
                var all=root.GetComponentsInChildren<WheelCollider>(true);string[] ids={"WC_FL","WC_FR","WC_RL","WC_RR"};
                var contacts=new WheelCollider[4];var dust=new ParticleSystem[4];
                for(int i=0;i<ids.Length;i++)
                {
                    contacts[i]=Array.Find(all,w=>w&&w.name==ids[i]);
                    if(!contacts[i])throw new InvalidDataException("Missing physical wheel "+ids[i]);
                    dust[i]=RustVfxParticles.Create(group.transform,ids[i]+" real contact dust",i%2==0?bank.dust:bank.dustVariant,
                        root.transform.InverseTransformPoint(contacts[i].transform.position),128,1.7f,.45f,.73f,Color.white,0);
                }
                var exhaust=RustVfxParticles.Create(group.transform,"Actual throttle tailpipe smoke",bank.exhaust,new Vector3(.82f,-.46f,-2.62f),80,1.3f,.23f,.65f,Color.white,0);
                var sparks=RustVfxParticles.Create(group.transform,"Actual collision spark burst",bank.impact,Vector3.zero,80,.36f,.09f,4f,Color.white,0,true);
                var spMain=sparks.main;spMain.gravityModifier=.6f;
                var rig=root.GetComponent<RustCarVFX>();if(!rig)rig=root.AddComponent<RustCarVFX>();
                rig.Configure(contacts,dust,exhaust,sparks,bank.tread);
                if(root.GetComponentsInChildren<RustCarVFX>(true).Length!=1)throw new InvalidDataException("Pickup must own exactly one VFX rig.");
                if(!PrefabUtility.SaveAsPrefabAsset(root,Pickup))throw new IOException("Unable to save pickup effects.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            // Main Expedition is a prefab variant, not a second hand-authored effect stack.
            var adventure=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Sector17/RustCar.prefab");
            if(!adventure||adventure.GetComponentsInChildren<RustCarVFX>(true).Length!=1)throw new InvalidDataException("Expedition pickup variant must inherit one VFX rig.");
        }

        [MenuItem("Tools/Sector 17/Rust VFX/Configure recorded particles and campfire")]
        public static void Configure()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
            Directory.CreateDirectory(Generated);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            // Validate every real texture before modifying the existing master asset.
            Texture2D dust=TextureAt(Textures+"dust.png"),dust2=TextureAt(Textures+"dust_variant.png"),smoke=TextureAt(Textures+"smoke.png"),
                exhaust=TextureAt(Textures+"exhaust.png"),ember=TextureAt(Textures+"ember.png"),spark=TextureAt(Textures+"impact_spark.png"),
                flame=TextureAt("Assets/Textures/Environment/campfire_flame/campfire_flame_rgba.png");
            var bank=AssetDatabase.LoadAssetAtPath<RustVfxBank>(BankPath);
            if(!bank){bank=ScriptableObject.CreateInstance<RustVfxBank>();AssetDatabase.CreateAsset(bank,BankPath);}
            bank.dust=Particle("WheelDust",dust,.70f,0,.24f,.72f);bank.dustVariant=Particle("WheelDustVariant",dust2,.65f,0,.24f,.67f);
            bank.exhaust=Particle("TailpipeExhaust",exhaust,.48f,0,.30f,.68f);bank.impact=Particle("PhotographicImpactSparks",spark,.14f,3.3f,.8f,1f);
            bank.smoke=Particle("CampfireSmoke",smoke,.8f,0,.31f,.67f);bank.ember=Particle("PhotographicEmbers",ember,.2f,2.1f,.8f,.94f);
            bank.flame=Particle("PhotographicFlameSheets",flame,.19f,1.12f,.9f,.84f);
            bank.tread=Particle("TireTread",null,0,0,.28f,.8f);EditorUtility.SetDirty(bank);
            bank.campfire=MakeCampfire(bank);MakePickup(bank);EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("RUST_VFX_SETUP_OK actual textures=7, wheel emitters=4, bounded tread=384, exhaust=1, impact=1, scanned campfire light=1/audio=1 and 4 particle layers.");
        }
    }
}
