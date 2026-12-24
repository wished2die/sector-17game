#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Sector17
{
    /// <summary>Separate actual skinned MIT Rocketbox helper; no source-model facsimile or generated primitives.</summary>
    public static partial class SCPPropAssetSetup
    {
        const string HelperRoot=ModelRoot+"662_helper/";
        const string HelperFile=HelperRoot+"662_helper.fbx";
        const string HelperManifest=HelperRoot+"HelperManifest.json";
        const string HelperLicense=HelperRoot+"MICROSOFT_ROCKETBOX_LICENSE.md";
        const string HelperGeometryPath=HelperRoot+"HelperGeometry.json";
        const string HelperController=HelperRoot+"SCP662Helper.controller";
        const string HelperPrefab=PrefabRoot+"662Helper.prefab";
        const string HelperResource=ResourcesRoot+"662Helper.prefab";
        static readonly string[] HelperMotions={"Idle","Walk","Greet"};

#pragma warning disable 0649
        [Serializable] sealed class HelperMaterial{public string slot,albedo,normal,specular;public float smoothness;public bool alphaCutout;}
        [Serializable] sealed class HelperMap{public string path;public int width,height;}
        [Serializable] sealed class HelperMotion{public string name;public int frames,commonBones,fps;}
        [Serializable] sealed class HelperGeo
        {public string path,sha256;public int triangles,bones,vertices;public float height;public HelperMotion[] motions;public string[] materialSlots;}
        [Serializable] sealed class HelperSource{public string license,licensePage,sourcePage,copyright;}
        [Serializable] sealed class HelperDoc
        {public string id,resource;public HelperGeo model;public HelperSource source;public HelperMap[] files;public HelperMaterial[] materials;}
#pragma warning restore 0649
        [Serializable] sealed class HelperResult
        {public string source,license,resource;public int triangles,bones,native2kMaps,clips;public float height;public bool validRig,validAnimation,exactMaterials,visualOnly;}

        static HelperDoc CheckHelperInputs(Data data)
        {
            data.Verify(HelperManifest);data.Verify(HelperFile);data.Verify(HelperLicense);data.Verify(HelperGeometryPath);
            var d=JsonUtility.FromJson<HelperDoc>(File.ReadAllText(HelperManifest));
            if(d==null||d.id!="662_helper"||d.resource!=ResourceKey+"662Helper"||d.source==null
                ||d.source.license!="MIT"||!d.source.copyright.Contains("Microsoft")||d.model==null
                ||d.model.path!=HelperFile||d.model.bones!=80||d.model.triangles!=7810||Mathf.Abs(d.model.height-1.65f)>.001f
                ||d.files==null||d.files.Length!=7||d.materials==null||d.materials.Length!=3
                ||d.model.motions==null||d.model.motions.Length!=3)
                throw new InvalidDataException("Incomplete real Rocketbox helper or source license");
            foreach(var r in d.files){data.Verify(r.path);if(r.width!=2048||r.height!=2048)throw new InvalidDataException("Helper source is not native 2K");}
            foreach(var m in d.materials){data.Verify(m.albedo);data.Verify(m.normal);data.Verify(m.specular);}
            if(!d.model.motions.Select(x=>x.name).ToHashSet().SetEquals(HelperMotions.Select(x=>"SCP662_"+x))
                ||d.model.motions.Any(x=>x.commonBones!=80||x.frames<30||x.fps!=30))
                throw new InvalidDataException("Actual original helper motion list is incomplete.");
            var lic=File.ReadAllText(HelperLicense);
            if(!lic.Contains("MIT License")||!lic.Contains("Copyright (c) 2020 Microsoft"))
                throw new InvalidDataException("Original redistributed MIT grant missing.");
            return d;
        }

        static Texture2D ImportHelperMap(string p,bool normal)
        {
            if(string.IsNullOrEmpty(p))return null;
            var ti=AssetImporter.GetAtPath(p) as TextureImporter;
            if(!ti)throw new InvalidDataException("Invalid real source helper PBR map "+p);
            ti.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            ti.sRGBTexture=!normal;ti.flipGreenChannel=false;ti.alphaSource=TextureImporterAlphaSource.FromInput;
            ti.mipmapEnabled=true;ti.maxTextureSize=2048;ti.npotScale=TextureImporterNPOTScale.None;
            ti.anisoLevel=8;ti.textureCompression=TextureImporterCompression.CompressedHQ;ti.SaveAndReimport();
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if(!t||t.width!=2048||t.height!=2048)throw new InvalidDataException("Original helper texture size mismatch "+p);
            return t;
        }

        static Dictionary<string,Material> CreateHelperMaterials(HelperDoc d)
        {
            var shader=Shader.Find("HDRP/Lit");if(!shader)throw new InvalidOperationException("HDRP/Lit required.");
            EnsureFolder(HelperRoot+"Materials");
            var mats=new Dictionary<string,Material>(StringComparer.Ordinal);
            foreach(var m in d.materials)
            {
                var dest=HelperRoot+"Materials/"+m.slot+".mat";
                var mat=Existing<Material>(dest);
                if(!mat){mat=new Material(shader){name=m.slot};AssetDatabase.CreateAsset(mat,dest);Own(mat);}
                mat.shader=shader;mat.SetColor("_BaseColor",Color.white);
                mat.SetTexture("_BaseColorMap",ImportHelperMap(m.albedo,false));
                mat.SetTexture("_NormalMap",ImportHelperMap(m.normal,true));
                mat.SetTexture("_SpecularColorMap",ImportHelperMap(m.specular,false));
                mat.SetColor("_SpecularColor",Color.white);
                mat.SetFloat("_MaterialID",string.IsNullOrEmpty(m.specular)?1:4);
                mat.SetFloat("_NormalScale",1);mat.SetFloat("_Metallic",0);
                mat.SetFloat("_Smoothness",m.alphaCutout?0:m.smoothness);
                mat.SetFloat("_SurfaceType",0);mat.SetFloat("_AlphaCutoffEnable",m.alphaCutout?1:0);
                mat.SetFloat("_AlphaCutoff",.42f);mat.SetFloat("_DoubleSidedEnable",m.alphaCutout?1:0);
                HDMaterial.ValidateMaterial(mat);EditorUtility.SetDirty(mat);mats.Add(m.slot,mat);
            }
            return mats;
        }

        static Dictionary<string,AnimationClip> ImportHelperRig(Dictionary<string,Material> mats)
        {
            var mi=AssetImporter.GetAtPath(HelperFile) as ModelImporter;
            if(!mi)throw new InvalidDataException("Actual 662-helper FBX importer missing.");
            mi.animationType=ModelImporterAnimationType.Generic;mi.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            mi.preserveHierarchy=true;mi.optimizeGameObjects=false;mi.importAnimation=true;
            mi.importCameras=false;mi.importLights=false;mi.addCollider=false;mi.globalScale=1;mi.useFileScale=true;
            mi.importNormals=ModelImporterNormals.Import;mi.importTangents=ModelImporterTangents.Import;
            mi.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;mi.SaveAndReimport();
            mi=(ModelImporter)AssetImporter.GetAtPath(HelperFile);
            foreach(var kv in mats)mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),kv.Key),kv.Value);
            var clips=mi.defaultClipAnimations;
            if(clips==null||clips.Length!=3)throw new InvalidDataException("Expected 3 exact source helper motion takes.");
            foreach(var clip in clips)
            {
                var id=HelperMotions.SingleOrDefault(x=>clip.takeName.EndsWith("SCP662_"+x,StringComparison.Ordinal));
                if(id==null)throw new InvalidDataException("Unexpected source motion "+clip.takeName);
                clip.name=id;clip.loopTime=id!="Greet";clip.loopPose=id!="Greet";
                clip.lockRootRotation=true;clip.lockRootPositionXZ=true;clip.lockRootHeightY=true;
                clip.keepOriginalOrientation=true;clip.keepOriginalPositionXZ=true;clip.keepOriginalPositionY=true;
            }
            mi.clipAnimations=clips;mi.SaveAndReimport();
            var bank=AssetDatabase.LoadAllAssetsAtPath(HelperFile).OfType<AnimationClip>()
                .Where(x=>HelperMotions.Contains(x.name)).ToDictionary(x=>x.name,StringComparer.Ordinal);
            if(bank.Count!=3||bank.Values.Any(x=>x.legacy||x.length<=.2f))
                throw new InvalidDataException("Real helper source animation clip import failed.");
            return bank;
        }

        static AnimatorController HelperAnimator(Dictionary<string,AnimationClip> c)
        {
            var ctrl=Existing<AnimatorController>(HelperController);
            if(ctrl)
            {
                var sm=ctrl.layers[0].stateMachine;
                if(sm.states.Select(s=>s.state.name).ToHashSet().SetEquals(new[]{"Greet","Idle","Walk"})
                    &&sm.states.All(s=>s.state.motion==c[s.state.name])&&ctrl.parameters.Any(p=>p.name=="Speed"))
                    return ctrl;
                throw new InvalidDataException("Owned helper controller differs from verified generated schema; do not silently overwrite.");
            }
            ctrl=AnimatorController.CreateAnimatorControllerAtPath(HelperController);Own(ctrl);
            ctrl.AddParameter("Speed",AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Greet",AnimatorControllerParameterType.Trigger);
            var state=ctrl.layers[0].stateMachine;
            var greeting=state.AddState("Greet");greeting.motion=c["Greet"];
            var idle=state.AddState("Idle");idle.motion=c["Idle"];
            var walk=state.AddState("Walk");walk.motion=c["Walk"];walk.speed=1.6f;
            state.defaultState=greeting;
            var t=greeting.AddTransition(idle);t.hasExitTime=true;t.exitTime=.98f;t.duration=.12f;
            t=greeting.AddTransition(walk);t.hasExitTime=false;t.duration=.15f;t.AddCondition(AnimatorConditionMode.Greater,.2f,"Speed");
            t=idle.AddTransition(walk);t.hasExitTime=false;t.duration=.15f;t.AddCondition(AnimatorConditionMode.Greater,.2f,"Speed");
            t=walk.AddTransition(idle);t.hasExitTime=false;t.duration=.15f;t.AddCondition(AnimatorConditionMode.Less,.15f,"Speed");
            t=idle.AddTransition(greeting);t.hasExitTime=false;t.duration=.10f;t.AddCondition(AnimatorConditionMode.If,0,"Greet");
            EditorUtility.SetDirty(ctrl);return ctrl;
        }

        static Bounds HelperBounds(SkinnedMeshRenderer r,Transform root)
        {
            var v=r.sharedMesh.vertices;if(v.Length==0)throw new InvalidDataException("Missing original helper mesh.");
            Bounds b=new Bounds(root.InverseTransformPoint(r.transform.TransformPoint(v[0])),Vector3.zero);
            for(int i=1;i<v.Length;i++)b.Encapsulate(root.InverseTransformPoint(r.transform.TransformPoint(v[i])));
            return b;
        }

        static void BuildHelperPrefab(HelperDoc d,Dictionary<string,Material> mats,AnimatorController controller)
        {
            Existing<GameObject>(HelperPrefab);Existing<GameObject>(HelperResource);
            var preview=EditorSceneManager.NewPreviewScene();GameObject root=null,variant=null;
            try
            {
                root=EditorUtility.CreateGameObjectWithHideFlags("SCP_662Helper",HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(root,preview);root.hideFlags=HideFlags.None;
                var src=AssetDatabase.LoadAssetAtPath<GameObject>(HelperFile);
                var art=(GameObject)PrefabUtility.InstantiatePrefab(src,preview);
                art.transform.SetParent(root.transform,false);art.name=VisualChild;
                var renderer=art.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {if(!slots[i]||!mats.TryGetValue(slots[i].name,out var m))throw new InvalidDataException("Wrong original helper slot");slots[i]=m;}
                renderer.sharedMaterials=slots;renderer.updateWhenOffscreen=true;
                var anim=art.GetComponentInChildren<Animator>(true);if(!anim)throw new InvalidDataException("Original helper Generic Animator missing.");
                anim.runtimeAnimatorController=controller;anim.applyRootMotion=false;anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                var nodes=art.GetComponentsInChildren<Transform>(true);
                var head=nodes.Single(x=>x.name=="Bip01 Head");var nose=nodes.Single(x=>x.name=="Bip01 MNose");
                var fwd=Vector3.ProjectOnPlane(nose.position-head.position,Vector3.up);
                if(fwd.sqrMagnitude<.00001f)throw new InvalidDataException("Cannot verify actual helper front orientation.");
                art.transform.Rotate(Vector3.up,Vector3.SignedAngle(fwd,Vector3.forward,Vector3.up),Space.World);
                var b=HelperBounds(renderer,root.transform);if(b.size.y<1.6f||b.size.y>1.7f)throw new InvalidDataException("Wrong helper model height.");
                art.transform.localScale*=1.65f/b.size.y;
                b=HelperBounds(renderer,root.transform);art.transform.position-=new Vector3(b.center.x,b.min.y,b.center.z);
                // No CharacterController, duplicate collider, physics, or gameplay on spawned visual prefab.
                if(root.GetComponentsInChildren<Collider>(true).Length!=0||root.GetComponentsInChildren<Rigidbody>(true).Length!=0)
                    throw new InvalidDataException("Helper visual must not add gameplay physics.");
                var saved=PrefabUtility.SaveAsPrefabAsset(root,HelperPrefab);Own(saved);
                var existing=AssetDatabase.LoadAssetAtPath<GameObject>(HelperResource);
                if(!existing)
                {variant=(GameObject)PrefabUtility.InstantiatePrefab(saved,preview);Own(PrefabUtility.SaveAsPrefabAsset(variant,HelperResource));}
                else VerifyVariant(existing,saved,HelperResource);
            }
            finally
            {if(variant)Object.DestroyImmediate(variant);if(root)Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(preview);}
        }

        const string BellWave=ResourcesRoot+"662Bell.wav";
        const string BellProvenance=ModelRoot+"handbell/662BellSource.json";
        const string BellWaveSha="548c45c325fa7e2652bed49695b219cf4c6e253c8973baf932b480d092249ae6";
        const string BellProvenanceSha="716d1c2f0b27195f419962f4f789eef889037c2c4f56fa7f5bc72049798d1e68";
        const int BellFrames=179487, BellFrequency=44100;

        static void VerifyBellFile(string path,long bytes,string sha)
        {
            if(!File.Exists(path)||new FileInfo(path).Length!=bytes)
                throw new FileNotFoundException("Missing SHA-locked source recording/provenance: "+path);
            using(var fs=File.OpenRead(path))
            using(var h=System.Security.Cryptography.SHA256.Create())
            {
                var actual=BitConverter.ToString(h.ComputeHash(fs)).Replace("-","").ToLowerInvariant();
                if(actual!=sha)throw new InvalidDataException("SCP-662 recording/provenance differs from approved source: "+path);
            }
        }

        static void CheckBellAudioInputs()
        {
            // Separate Additional-only audio lock; never touch music or synthesize missing material.
            VerifyBellFile(BellWave,359018,BellWaveSha);VerifyBellFile(BellProvenance,2085,BellProvenanceSha);
            var p=File.ReadAllText(BellProvenance);
            if(!p.Contains("WebbFilmsUK")||!p.Contains("https://freesound.org/people/WebbFilmsUK/sounds/200318/")
                ||!p.Contains("CC0-1.0")||!p.Contains(BellWaveSha)||!p.Contains("Existing decoded audio only"))
                throw new InvalidDataException("SCP-662 original source/CC0 notice is missing.");
            using(var r=new BinaryReader(File.OpenRead(BellWave)))
            {
                string Four()=>System.Text.Encoding.ASCII.GetString(r.ReadBytes(4));
                // This SHA-locked, source-only edit is exactly RIFF WAVE fmt PCM mono, 44.1k/16bit, data.
                if(Four()!="RIFF"||r.ReadUInt32()!=359010||Four()!="WAVE"||Four()!="fmt "||r.ReadUInt32()!=16
                    ||r.ReadUInt16()!=1||r.ReadUInt16()!=1||r.ReadUInt32()!=BellFrequency||r.ReadUInt32()!=BellFrequency*2
                    ||r.ReadUInt16()!=2||r.ReadUInt16()!=16||Four()!="data"||r.ReadUInt32()!=BellFrames*2)
                    throw new InvalidDataException("SCP-662 source is not exact 44.1kHz signed PCM16 mono WAV.");
            }
        }

        static void ConfigureBellAudio()
        {
            CheckBellAudioInputs();
            AssetDatabase.ImportAsset(BellWave,ImportAssetOptions.ForceSynchronousImport);
            var ai=AssetImporter.GetAtPath(BellWave) as AudioImporter;
            if(!ai)throw new InvalidDataException("Not a valid imported SCP-662 source recording.");
            ai.forceToMono=true;ai.loadInBackground=false;
            var a=ai.defaultSampleSettings;a.loadType=AudioClipLoadType.DecompressOnLoad;
            a.compressionFormat=AudioCompressionFormat.PCM;a.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            ai.defaultSampleSettings=a;ai.SaveAndReimport();ValidateBellAudio();
        }

        [Serializable] sealed class BellAudioCheck
        {public string resource,license,creator,source,sha256;public int channels,frequency,frames;public float seconds;public bool pcmPreserved,realSource;}

        static void ValidateBellAudio()
        {
            CheckBellAudioInputs();
            var ai=AssetImporter.GetAtPath(BellWave) as AudioImporter;
            var clip=Resources.Load<AudioClip>(ResourceKey+"662Bell");
            if(!ai||!clip||clip!=AssetDatabase.LoadAssetAtPath<AudioClip>(BellWave)
                ||clip.channels!=1||clip.frequency!=BellFrequency||clip.samples!=BellFrames
                ||Mathf.Abs(clip.length-4.07f)>.005f||!ai.forceToMono)
                throw new InvalidDataException("SCP-662 source AudioClip is missing or not exact mono 44100Hz/4.07s recording.");
            var a=ai.defaultSampleSettings;
            if(a.loadType!=AudioClipLoadType.DecompressOnLoad||a.compressionFormat!=AudioCompressionFormat.PCM
                ||a.sampleRateSetting!=AudioSampleRateSetting.PreserveSampleRate)
                throw new InvalidDataException("SCP-662 PCM import configuration did not preserve source samples.");
            Directory.CreateDirectory("Logs/SCP049/InteractiveStage/PropsImporter");
            File.WriteAllText("Logs/SCP049/InteractiveStage/PropsImporter/Unity-662Bell-validation.json",
                JsonUtility.ToJson(new BellAudioCheck{resource=ResourceKey+"662Bell",license="CC0-1.0",creator="WebbFilmsUK",
                    source="https://freesound.org/people/WebbFilmsUK/sounds/200318/",sha256=BellWaveSha,
                    channels=clip.channels,frequency=clip.frequency,frames=clip.samples,seconds=clip.length,
                    pcmPreserved=true,realSource=true},true));
            Debug.Log("[SCPPropAssetSetup] verified actual 662Bell CC0 recorded PCM AudioClip, mono 44100 Hz, 4.07 sec.");
        }


        static void ConfigureHelper(Data data)
        {
            var d=CheckHelperInputs(data);
            Existing<GameObject>(HelperPrefab);Existing<GameObject>(HelperResource);Existing<AnimatorController>(HelperController);
            EnsureFolder(PrefabRoot);EnsureFolder(ResourcesRoot);
            var m=CreateHelperMaterials(d);var clips=ImportHelperRig(m);
            BuildHelperPrefab(d,m,HelperAnimator(clips));AssetDatabase.SaveAssets();ValidateHelper(data);
        }

        static void ValidateHelper(Data data)
        {
            var d=CheckHelperInputs(data);var canonical=AssetDatabase.LoadAssetAtPath<GameObject>(HelperPrefab);
            var variant=Resources.Load<GameObject>(ResourceKey+"662Helper");VerifyVariant(variant,canonical,HelperResource);
            var sm=variant.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            var mesh=sm.sharedMesh;var n=Enumerable.Range(0,mesh.subMeshCount).Sum(i=>(int)mesh.GetIndexCount(i)/3);
            var a=variant.GetComponentInChildren<Animator>(true);var control=a.runtimeAnimatorController;
            if(!mesh||!a||!a.avatar||!a.avatar.isValid||a.avatar.isHuman||n!=7810||sm.bones.Length!=80
                ||!control||a.applyRootMotion||control.animationClips.Select(x=>x.name).ToHashSet().SetEquals(HelperMotions)==false)
                throw new InvalidDataException("Helper source rig, motions or topology mismatch.");
            foreach(var m in d.materials)
            {
                var mat=sm.sharedMaterials.Single(x=>x.name==m.slot);
                if(mat.shader.name!="HDRP/Lit"||AssetDatabase.GetAssetPath(mat.GetTexture("_BaseColorMap"))!=m.albedo
                    ||(!string.IsNullOrEmpty(m.normal)&&AssetDatabase.GetAssetPath(mat.GetTexture("_NormalMap"))!=m.normal)
                    ||(!string.IsNullOrEmpty(m.specular)&&AssetDatabase.GetAssetPath(mat.GetTexture("_SpecularColorMap"))!=m.specular))
                    throw new InvalidDataException("Helper source PBR assignment mismatch "+m.slot);
            }
            if(variant.GetComponentsInChildren<Collider>(true).Length!=0||variant.GetComponentsInChildren<Camera>(true).Length!=0)
                throw new InvalidDataException("Helper visual contains gameplay components.");
            var b=HelperBounds(sm,variant.transform);
            if(Mathf.Abs(b.size.y-1.65f)>.02f||Mathf.Abs(b.min.y)>.02f)throw new InvalidDataException("Helper fit to scene floor failed.");
            Directory.CreateDirectory("Logs/SCP049/InteractiveStage/PropsImporter");
            File.WriteAllText("Logs/SCP049/InteractiveStage/PropsImporter/Unity-662Helper-validation.json",
                JsonUtility.ToJson(new HelperResult{source=d.source.sourcePage,license="MIT",resource=ResourceKey+"662Helper",
                    triangles=n,bones=sm.bones.Length,native2kMaps=7,clips=3,height=b.size.y,validRig=true,validAnimation=true,
                    exactMaterials=true,visualOnly=true},true));
            Debug.Log("[SCPPropAssetSetup] verified 662Helper: actual MIT rig, 3 recorded source motions, 7 native 2K maps.");
        }
    }
}
#endif