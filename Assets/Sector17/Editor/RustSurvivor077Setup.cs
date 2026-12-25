#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace Sector17
{
    /// <summary>Imports the tactical FBX and replaces only the serialised visual on the playable character.
    /// The gameplay root, audio, eye, controller, clip GUIDs and Resources variant remain untouched.</summary>
    public static class RustSurvivor077Setup
    {
        public const string ModelPath = "Assets/Models/Player/RustSurvivor.fbx";
        public const string VisualPath = "Assets/Resources/Sector17/Player/RustSurvivorVisual.prefab";
        const string BasePrefab = "Assets/Prefabs/Player/RustPlayer.prefab";
        const string PlayableResource = "Assets/Resources/Sector17/RustPlayer.prefab";
        const string ControllerPath = "Assets/Models/Player/RustPlayer.controller";
        const string MaterialFolder = "Assets/Models/Player/Materials/Tactical077";
        const string Maps = "Assets/Textures/Player/Raw/Tactical077/";
        static readonly string[] TacticalSlots = { "Canvas077","Leather077","Hardware077" };
        static readonly string[] Skins = { "Head_Mesh","Body_Mesh","Arms_Mesh" };
        static readonly string[] Hands = { "Left","Right" };
        static readonly string[] Fingers = { "Thumb","Index","Middle","Ring","Little" };
        static readonly string[] Joints = { "Proximal","Intermediate","Distal" };

        [Serializable] sealed class QA
        {
            public string source, standalone, resource, sharedVisual, controller;
            public string[] meshes, materials, clips, fingerBones;
            public int triangles, boundBoneTransforms, headLayer;
            public bool human, firstPersonHeadOnly, cameraAndGameplayPresent;
            public float restHeight, groundY;
        }
        [MenuItem("Sector 17/Rust Range/Import tactical survivor 077")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before importing the survivor.");
            if (!File.Exists(ModelPath)) throw new FileNotFoundException("No authored survivor FBX.",ModelPath);
            // Rebuild the Humanoid skeleton positions from the actual current FBX. An authored mesh
            // revision may move a phalanx while keeping its name, so reusing the old serialized
            // skeleton causes the native Avatar Rig Configuration length mismatch.
            var rawImporter = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if(!rawImporter)
            {
                AssetDatabase.ImportAsset(ModelPath,ImportAssetOptions.ForceSynchronousImport);
                rawImporter=AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            }
            if(!rawImporter) throw new InvalidDataException("No FBX importer for "+ModelPath);
            var fresh=rawImporter.humanDescription;
            fresh.skeleton=Array.Empty<SkeletonBone>();
            rawImporter.humanDescription=fresh;
            rawImporter.SaveAndReimport();
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller || controller.animationClips.Length < 13 || controller.animationClips.Any(c=>!c || !c.humanMotion))
                throw new InvalidDataException("The released humanoid motion controller is unavailable.");
            int headLayer = RustPlayerAssetSetup.GetHeadLayer(false);
            RustPlayerAssetSetup.EnsureFolder(MaterialFolder);
            RustPlayerAssetSetup.EnsureFolder(Path.GetDirectoryName(VisualPath).Replace('\\','/'));
            var mats = Materials();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var names = new HashSet<string>(model.GetComponentsInChildren<Transform>(true).Select(t=>t.name));
            var map = RustPlayerAssetSetup.PlayerBones();
            foreach(var side in Hands) foreach(var finger in Fingers) foreach(var joint in Joints)
            {
                string key=side+finger+joint;
                if(!names.Contains(key))throw new InvalidDataException("Missing authored finger joint "+key+"; existing playable prefab retained.");
                map.Add(key,key);
            }
            var avatar = RustPlayerAssetSetup.ConfigureAvatar(ModelPath,map,mats);
            model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject root=null;
            try
            {
                root=EditorUtility.CreateGameObjectWithHideFlags("RustSurvivorVisual",HideFlags.None);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,preview);
                var art=(GameObject)PrefabUtility.InstantiatePrefab(model,preview);
                art.transform.SetParent(root.transform,false);
                var animator=art.GetComponentInChildren<Animator>(true);
                if(!animator) throw new InvalidDataException("FBX does not carry its humanoid Animator.");
                animator.avatar=avatar; animator.applyRootMotion=false; animator.runtimeAnimatorController=controller;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                var renderers = CheckSurfaces(art, mats);
                foreach(var r in renderers)
                {
                    r.gameObject.layer = r.name=="Head_Mesh" ? headLayer : 0;
                    r.shadowCastingMode=ShadowCastingMode.On; r.receiveShadows=true; r.enabled=true;
                    r.forceRenderingOff=false; r.updateWhenOffscreen=true;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r.gameObject);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                var head=animator.GetBoneTransform(HumanBodyBones.Head);
                var front=art.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="headfront");
                var fwd=Vector3.ProjectOnPlane(front.position-head.position,Vector3.up);
                if(fwd.sqrMagnitude<.00001f) throw new InvalidDataException("Cannot measure authored forward axis.");
                art.transform.Rotate(Vector3.up,Vector3.SignedAngle(fwd,Vector3.forward,Vector3.up),Space.World);
                var bounds=RestBounds(renderers);
                Debug.Log($"[RustSurvivor077] imported rest bounds: {bounds}; renderer scale {renderers[0].transform.lossyScale}; avatar humanScale {animator.humanScale:F4}");
                if(bounds.size.y<1.70f || bounds.size.y>1.90f)
                    throw new InvalidDataException("Unexpected FBX metre scale: "+bounds.size.y);
                art.transform.localScale*=1.8f/bounds.size.y;
                art.transform.localPosition-=Vector3.up*RestBounds(renderers).min.y;
                PrefabUtility.RecordPrefabInstancePropertyModifications(art.transform);
                if (!PrefabUtility.SaveAsPrefabAsset(root,VisualPath)) throw new IOException("Cannot save "+VisualPath);
            }
            finally
            {
                if(root) Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
            ReplacePlayableVisual(headLayer);
            AssetDatabase.SaveAssets();
            Validate();
        }

        static Material NewMaterial(string slot)
        {
            string path=MaterialFolder+"/"+slot+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader=Shader.Find("HDRP/Lit");
            if(!shader) throw new InvalidDataException("HDRP/Lit missing.");
            if(m) {m.shader=shader; return m;}
            m=new Material(shader){name=slot}; AssetDatabase.CreateAsset(m,path);
            return m;
        }

        static Texture2D ImportMap(string file, bool normal, bool linear)
        {
            if(!File.Exists(file)) throw new FileNotFoundException("Missing authored 2K map.",file);
            AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
            var ti=AssetImporter.GetAtPath(file) as TextureImporter;
            if(!ti) throw new InvalidDataException("Not a texture: "+file);
            var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            if(ti.textureType!=type || ti.sRGBTexture==linear || ti.flipGreenChannel || !ti.mipmapEnabled
                || ti.maxTextureSize!=2048 || ti.anisoLevel!=8 || ti.textureCompression!=TextureImporterCompression.CompressedHQ
                || (linear&&!normal&&ti.alphaSource!=TextureImporterAlphaSource.FromInput))
            {
                ti.textureType=type;ti.sRGBTexture=!linear;ti.flipGreenChannel=false;ti.mipmapEnabled=true;
                ti.maxTextureSize=2048;ti.anisoLevel=8;ti.textureCompression=TextureImporterCompression.CompressedHQ;
                if(linear&&!normal)ti.alphaSource=TextureImporterAlphaSource.FromInput;
                ti.SaveAndReimport();
            }
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            if(!t||t.width!=2048||t.height!=2048)throw new InvalidDataException("Expected 2048x2048: "+file);
            return t;
        }

        static Dictionary<string,Material> Materials()
        {
            var result=new Dictionary<string,Material>(StringComparer.Ordinal);
            foreach(string slot in new[]{"Survivor_PBR","Survivor_Head_PBR"}.Concat(TacticalSlots))
            {
                var m=NewMaterial(slot);
                if(!TacticalSlots.Contains(slot))
                {
                    var src=AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Player/Materials/"+slot+".mat");
                    if(!src)throw new InvalidDataException("Missing source skin material "+slot);
                    m.CopyPropertiesFromMaterial(src);
                    if(slot=="Survivor_PBR")m.SetTexture("_BaseColorMap", ImportMap("Assets/Textures/Player/RustSurvivor_DyedAlbedo.png",false,false));
                }
                else
                {
                    string p=Maps+slot;
                    m.SetTexture("_BaseColorMap", ImportMap(p+"_BaseColor.jpg",false,false));
                    m.SetTexture("_NormalMap", ImportMap(p+"_NormalGL.jpg",true,true));
                    m.SetTexture("_MaskMap", ImportMap(p+"_MaskMap.png",false,true));
                    m.SetColor("_BaseColor",Color.white);m.SetFloat("_Metallic",1f);m.SetFloat("_Smoothness",1f);
                    foreach(var channel in new[]{"Metallic","Smoothness","AO"})
                    {m.SetFloat("_"+channel+"RemapMin",0f);m.SetFloat("_"+channel+"RemapMax",1f);}
                }
                m.SetFloat("_NormalScale",1.2f); HDMaterial.ValidateMaterial(m);
                EditorUtility.SetDirty(m);
                result.Add(slot,m);
            }
            return result;
        }

        static SkinnedMeshRenderer[] CheckSurfaces(GameObject art,Dictionary<string,Material> mats)
        {
            var list=art.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(list.Length!=Skins.Length || Skins.Any(n=>list.Count(r=>r.name==n)!=1))
                throw new InvalidDataException("Expected three actual skinned meshes: "+string.Join(", ",Skins)+", found "+string.Join(", ",list.Select(r=>r.name)));
            foreach(var r in list)
            {
                var slots=r.sharedMaterials;
                if(!r.sharedMesh || r.bones.Length==0 || slots.Length!=r.sharedMesh.subMeshCount || slots.Any(m=>!m || !mats.Values.Contains(m)))
                    throw new InvalidDataException("Skinned surface has unresolved material or skin bindings: "+r.name);
            }
            return list;
        }

        // The released source and new FBX both have a 0.01 renderer transform with centimetre-local vertices.
        // On this imported skinned hierarchy Unity BakeMesh(false) already scales the vertices to metres;
        // BakeMesh(true) yields the correct local-space data (see SCPVisualAssetImporter049).
        static Bounds RestBounds(SkinnedMeshRenderer[] renderers)
        {
            bool first=true;var b=new Bounds();var scratch=new Mesh();
            var vertices=new List<Vector3>(64000);
            try
            {
                foreach(var r in renderers)
                {
                    scratch.Clear();r.BakeMesh(scratch,true);scratch.GetVertices(vertices);
                    foreach(var v in vertices)
                    {
                        var world=r.transform.TransformPoint(v);
                        if(first){b=new Bounds(world,Vector3.zero);first=false;}else b.Encapsulate(world);
                    }
                }
            }
            finally {Object.DestroyImmediate(scratch);}
            if(first)throw new InvalidDataException("No mesh vertices in FBX.");
            return b;
        }

        static void ReplacePlayableVisual(int layer)
        {
            var p=PrefabUtility.LoadPrefabContents(BasePrefab);
            try
            {
                var player=p.GetComponent<RustPlayerController>();var cc=p.GetComponent<CharacterController>();
                var eye=p.GetComponentInChildren<Camera>(true);
                if(!player || !cc || !eye || !p.GetComponent<PlayerSkillsSystem>() || !p.GetComponent<VehicleEnterExit>() || !p.GetComponent<RustFootsteps>())
                    throw new InvalidDataException("Missing original controls/skills/car/audio/eye; refusing to replace the gameplay root.");
                var visual=player.Visual;
                if(!visual || visual.transform.parent!=p.transform)throw new InvalidOperationException("Unexpected player visual ownership.");
                var source=PrefabUtility.GetCorrespondingObjectFromSource(visual);
                if(!source || AssetDatabase.GetAssetPath(source)!=VisualPath)
                {
                    Object.DestroyImmediate(visual);
                    visual=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VisualPath),p.scene);
                    visual.transform.SetParent(p.transform,false); visual.name="Survivor_Visual";
                    PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
                }
                var a=visual.GetComponentInChildren<Animator>(true);
                var h=visual.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r=>r.name=="Head_Mesh");
                if(!a.GetComponent<RustPlayerFootIK>())a.gameObject.AddComponent<RustPlayerFootIK>();
                if(!a.GetComponent<RustFirstPersonHandPose>())a.gameObject.AddComponent<RustFirstPersonHandPose>();
                player.ConfigurePrefab(visual,a,h);
                eye.cullingMask &= ~(1<<layer);
                EditorUtility.SetDirty(player);EditorUtility.SetDirty(eye);
                if(!PrefabUtility.SaveAsPrefabAsset(p,BasePrefab))throw new IOException("Could not save gameplay prefab.");
            }
            finally {PrefabUtility.UnloadPrefabContents(p);}
        }

        [MenuItem("Sector 17/Rust Range/Validate tactical survivor 077")]
        public static void Validate()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PlayableResource);
            if(!prefab || PrefabUtility.GetCorrespondingObjectFromSource(prefab)!=AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefab))
                throw new InvalidDataException("Playable Resources variant no longer inherits its source.");
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(VisualPath);
            if(!model || model.GetComponentsInChildren<MonoBehaviour>(true).Length!=0 || model.GetComponentsInChildren<Collider>(true).Length!=0)
                throw new InvalidDataException("Shared survivor is not a visual-only prefab.");
            var preview=EditorSceneManager.NewPreviewScene();
            GameObject temp=null;
            try
            {
                temp=(GameObject)PrefabUtility.InstantiatePrefab(prefab,preview);
                var p=temp.GetComponent<RustPlayerController>();
                var a=p.Animator;var sh=p.Visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var eye=temp.GetComponentsInChildren<Camera>(true).Single();
                int layer=RustPlayerAssetSetup.GetHeadLayer(false);
                var info=new QA{source=ModelPath,standalone=BasePrefab,resource=PlayableResource,sharedVisual=VisualPath,controller=ControllerPath,
                    meshes=sh.Select(r=>r.name).ToArray(), headLayer=layer,
                    triangles=sh.Sum(r=>Enumerable.Range(0,r.sharedMesh.subMeshCount).Sum(i=>checked((int)r.sharedMesh.GetIndexCount(i))/3)),
                    boundBoneTransforms=sh.SelectMany(r=>r.bones).Where(b=>b).Distinct().Count(),
                    human=a && a.avatar && a.avatar.isHuman && a.avatar.isValid,
                    cameraAndGameplayPresent=eye && !eye.enabled && !eye.gameObject.activeSelf && temp.GetComponent<CharacterController>()
                        && temp.GetComponent<PlayerSkillsSystem>() && temp.GetComponent<VehicleEnterExit>() && temp.GetComponent<RustFootsteps>()
                        && a.GetComponent<RustPlayerFootIK>() && a.GetComponent<RustFirstPersonHandPose>(),
                    materials=sh.SelectMany(r=>r.sharedMaterials).Select(m=>m?m.name:"<missing>").Distinct().ToArray(),
                    clips=a.runtimeAnimatorController.animationClips.Select(c=>c.name).Distinct().OrderBy(n=>n).ToArray(),
                    firstPersonHeadOnly=p.Head && p.Head.name=="Head_Mesh" && p.Head.gameObject.layer==layer && (eye.cullingMask&(1<<layer))==0
                        && sh.All(r=>(r==p.Head || (eye.cullingMask&(1<<r.gameObject.layer))!=0) && r.shadowCastingMode==ShadowCastingMode.On && !r.forceRenderingOff)};
                var b=RestBounds(sh);info.restHeight=b.size.y;info.groundY=b.min.y;
                var fingers=new List<string>();
                foreach(string side in Hands)foreach(string finger in Fingers)foreach(string joint in Joints)
                {
                    var id=(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+finger+joint);
                    if(a.GetBoneTransform(id))fingers.Add(id.ToString());
                }
                info.fingerBones=fingers.ToArray();
                var dir="Logs/Survivor077";Directory.CreateDirectory(dir);
                File.WriteAllText(dir+"/UnityStandaloneImport.json",JsonUtility.ToJson(info,true));
                if(!info.human || !info.firstPersonHeadOnly || !info.cameraAndGameplayPresent || info.meshes.Length!=3
                    || Skins.Any(n=>!info.meshes.Contains(n)) || info.clips.Length<13 || info.triangles<30000 || info.triangles>60000
                    || Mathf.Abs(info.restHeight-1.80f)>.003f || Mathf.Abs(info.groundY)>.003f
                    || TacticalSlots.Any(slot=>!info.materials.Contains(slot))
                    || info.fingerBones.Length!=30
                    || sh.SelectMany(r=>r.sharedMaterials).Any(m=>!m || m.shader.name!="HDRP/Lit" ||
                        !m.GetTexture("_NormalMap") || !m.GetTexture("_MaskMap") || !m.GetTexture("_BaseColorMap") || Mathf.Abs(m.GetFloat("_NormalScale")-1.2f)>.001f))
                    throw new InvalidDataException("Survivor QA failed: see "+dir+"/UnityStandaloneImport.json");
                Debug.Log($"[RustSurvivor077] verified {info.triangles} triangles; {info.fingerBones.Length}/30 finger bones; {info.restHeight:F3}m; {info.clips.Length} authored clips.");
            }
            finally{if(temp)Object.DestroyImmediate(temp);EditorSceneManager.ClosePreviewScene(preview);}
        }
    }
}
#endif
