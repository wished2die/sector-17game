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
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Sector17
{
    /// <summary>
    /// Imports the licensed authored survivor and humanoid motions and builds the isolated Rust test-range player prefab.
    /// No primitive visual substitutes, runtime synthesis, scene replacement or player gameplay logic.
    /// </summary>
    public static class RustPlayerAssetSetup
    {
        const string Models = "Assets/Models/Player";
        const string ManifestPath = Models + "/SurvivorManifest.json";
        const string ControllerPath = Models + "/RustPlayer.controller";
        const string PrefabPath = "Assets/Prefabs/Player/RustPlayer.prefab";
        const string ResourcePrefab = "Assets/Resources/Sector17/RustPlayer.prefab";
        const string AudioBankPath = "Assets/Resources/Sector17/RustPlayerAudioBank.asset";
        const string PlayerSounds = "Assets/Audio/Player/";
        const string StepSounds = "Assets/Audio/Footsteps/";
        const string Ownership = "Sector17RustPlayerGeneratedV1";
        const string HeadLayer = "PlayerHead";

        [Serializable] sealed class Record
        {
            public string id, path, slot, albedo, normal, mask, name, material;
            public bool normalDX;
            public int triangles;
        }

        [Serializable] sealed class SurvivorManifest
        {
            public string modelPath, source, sourceLicense, license, clipSource, clipLicense;
            public string animationsAvatarPath, bodyRenderer, headRenderer, hdrpMask, albedo, normal;
            public int modelBones, sourceTriangles, triangles;
            public float modelHeight;
            public Record[] clips, renderers, materialSlots;
        }

        [Serializable] sealed class Result
        {
            public string prefab = PrefabPath;
            public string resourcesPrefab = ResourcePrefab;
            public string controller = ControllerPath;
            public string audioBank = AudioBankPath;
            public string model, avatar, animationAvatar;
            public int humanoidClips, sourceTriangles, importedTriangles, audioClips, headLayer;
            public float modelHeight;
            public bool validAvatar, separateHead, sourceWalkRun, noActivePrefabCamera, allRealArt;
            public string[] importedClips;
        }

        [MenuItem("Sector 17/Rust Range/Build Player Assets")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before regenerating the Rust player assets.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (File.Exists(RustSurvivor077Setup.ModelPath)) { RustSurvivor077Setup.Configure(); return; }
            var manifest = LoadManifest();
            EnsureFolder("Assets/Prefabs/Player");
            EnsureFolder("Assets/Resources/Sector17");
            EnsureFolder(Models + "/Materials");

            // Check every source first. A missing recording or malformed model fails loudly instead of silently substituting.
            CheckSourceFiles(manifest);
            var headLayer = GetHeadLayer(true);
            var mats = ImportMaterials(manifest);
            var playerAvatar = ConfigureAvatar(manifest.modelPath, PlayerBones(), mats);
            var animAvatar = ConfigureAvatar(manifest.animationsAvatarPath, AnimationBones(), null);
            var clips = ImportRetargetClips(manifest, animAvatar);
            var controller = CreateController(clips);
            var sounds = CreateAudioBank();
            var height = CreatePrefab(manifest, playerAvatar, controller, mats, headLayer);
            AssetDatabase.SaveAssets();

            var result = ValidateAssets(manifest, playerAvatar, animAvatar, clips);
            result.modelHeight = height;
            result.audioClips = CountAudio(sounds);
            Directory.CreateDirectory("Logs/RustPlayer");
            File.WriteAllText("Logs/RustPlayer/UnityAssetValidation.json", JsonUtility.ToJson(result, true));
            Debug.Log("[RustPlayerAssetSetup] verified actual FBX avatar, head/body, "
                      + result.humanoidClips + " humanoid clips, " + result.audioClips
                      + " recordings, HDRP materials, model height " + result.modelHeight.ToString("F3")
                      + "m; " + ResourcePrefab);
        }

        static SurvivorManifest LoadManifest()
        {
            var a = AssetDatabase.LoadAssetAtPath<TextAsset>(ManifestPath);
            if (!a) throw new FileNotFoundException("Copy the verified player staging Assets before Configure.", ManifestPath);
            var m = JsonUtility.FromJson<SurvivorManifest>(a.text);
            if (m == null || m.clips == null || m.materialSlots == null || m.materialSlots.Length != 2
                || m.renderers == null || m.renderers.Length != 2 || m.modelBones != 24 || m.triangles < 40000
                || Mathf.Abs(m.modelHeight - 1.8f) > .005f)
                throw new InvalidDataException("Player source manifest is missing known rig/material data: " + ManifestPath);
            return m;
        }

        internal static void EnsureFolder(string p)
        {
            if (AssetDatabase.IsValidFolder(p)) return;
            var parent = p.Substring(0, p.LastIndexOf('/'));
            EnsureFolder(parent);
            var name = p.Substring(p.LastIndexOf('/') + 1);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, name)) && !AssetDatabase.IsValidFolder(p))
                throw new IOException("Unable to create " + p);
        }

        static void RequireFile(string p)
        {
            if (string.IsNullOrEmpty(p) || !p.StartsWith("Assets/", StringComparison.Ordinal)

                || p.Contains("..") || !File.Exists(p) || new FileInfo(p).Length == 0)
                throw new FileNotFoundException("Missing licensed Rust player asset", p);
        }

        static void CheckSourceFiles(SurvivorManifest m)
        {
            RequireFile(m.modelPath);
            RequireFile(m.animationsAvatarPath);
            RequireFile(Models + "/MODEL_LICENSE.txt");
            RequireFile(Models + "/Animations/SOURCE_LICENSE.txt");
            foreach (var record in m.clips) RequireFile(record.path);
            foreach (var slot in m.materialSlots)
            {
                RequireFile(slot.albedo); RequireFile(slot.normal); RequireFile(slot.mask);
            }
            foreach (var n in new[]{"breathing", "breathing_heavy", "jump_grunt", "jump_land_dirt",
                "jump_land_grass", "sit_seat", "stand_seat", "scanner", "heal"})
                RequireFile(PlayerSounds + n + ".wav");
            foreach (var surface in new[]{"dirt","grass","concrete","wood","metal","water"})
                for (int i = 1; i <= 3; i++)
                    RequireFile(StepSounds + "footstep_" + surface + "_" + i.ToString("D2") + ".wav");
        }

        static void MarkOwned(Object a)
        {
            var labels = AssetDatabase.GetLabels(a);
            if (!labels.Contains(Ownership))
                AssetDatabase.SetLabels(a, labels.Concat(new[] { Ownership }).ToArray());
        }

        static T ExistingOwned<T>(string p) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(p);
            if (a && !AssetDatabase.GetLabels(a).Contains(Ownership))
                throw new InvalidOperationException("Refusing to overwrite an unrelated project asset: " + p);
            return a;
        }

        internal static int GetHeadLayer(bool create)
        {
            // The main Sector17 world reserves numeric layer 8 even before it has a label.
            // Layer 26 was audited against existing runtime layer constants, scenes and prefabs.
            const int reservedHeadLayer = 26;
            const int legacyGeneratedLayer = 8;
            var tags = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tags.Length == 0) throw new InvalidOperationException("Cannot inspect TagManager");
            var tagManager = new SerializedObject(tags[0]);
            var layers = tagManager.FindProperty("layers");
            if (layers == null || !layers.isArray || layers.arraySize <= reservedHeadLayer)
                throw new InvalidOperationException("Missing TagManager layer slots");
            var target = layers.GetArrayElementAtIndex(reservedHeadLayer);
            var legacy = layers.GetArrayElementAtIndex(legacyGeneratedLayer);
            for (int i = 0; i < layers.arraySize; i++)
            {
                if (i == reservedHeadLayer || i == legacyGeneratedLayer) continue;
                if (layers.GetArrayElementAtIndex(i).stringValue == HeadLayer)
                    throw new InvalidOperationException("Unexpected existing " + HeadLayer + " at layer " + i);
            }
            if (!string.IsNullOrEmpty(target.stringValue) && target.stringValue != HeadLayer)
                throw new InvalidOperationException("Reserved player-head layer 26 is occupied by " + target.stringValue);
            if (target.stringValue == HeadLayer && legacy.stringValue != HeadLayer)
                return reservedHeadLayer;
            if (!create) throw new InvalidOperationException("PlayerHead must be uniquely reserved at layer 26; rerun Configure");
            // Migrate only the PlayerHead label generated by the previous version; no other layer changes.
            if (legacy.stringValue == HeadLayer) legacy.stringValue = string.Empty;
            target.stringValue = HeadLayer;
            tagManager.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            return reservedHeadLayer;
        }

        static Texture2D ImportTexture(string path, bool normal, bool linear, bool flip)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) throw new InvalidDataException("Not a Unity texture: " + path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal && !linear;
            ti.flipGreenChannel = normal && flip;
            ti.mipmapEnabled = true; ti.maxTextureSize = 2048;
            ti.anisoLevel = 8;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            if (linear && !normal) ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex || tex.width != 2048 || tex.height != 2048)
                throw new InvalidDataException("Expected 2048x2048 real PBR map: " + path);
            return tex;
        }

        static Dictionary<string, Material> ImportMaterials(SurvivorManifest m)
        {
            var shader = Shader.Find("HDRP/Lit");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("HDRP/Lit shader is not available");
            var mats = new Dictionary<string, Material>(StringComparer.Ordinal);
            var maps = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            Texture2D Map(string p, bool n, bool linear, bool flip = false)
            {
                if (!maps.TryGetValue(p, out var t)) maps[p] = t = ImportTexture(p, n, linear, flip);
                return t;
            }
            foreach (var slot in m.materialSlots)
            {
                var p = Models + "/Materials/" + slot.slot + ".mat";
                var mat = ExistingOwned<Material>(p);
                if (!mat)
                {
                    mat = new Material(shader) {name = slot.slot};
                    AssetDatabase.CreateAsset(mat, p); MarkOwned(mat);
                }
                else mat.shader = shader;
                mat.SetTexture("_BaseColorMap", Map(slot.albedo, false, false));
                mat.SetTexture("_NormalMap", Map(slot.normal, true, true, slot.normalDX));
                mat.SetTexture("_MaskMap", Map(slot.mask, false, true));
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_NormalScale", 1f);
                mat.SetFloat("_Metallic", 1f);
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_MetallicRemapMin", 0f);
                mat.SetFloat("_MetallicRemapMax", 1f);
                mat.SetFloat("_SmoothnessRemapMin", 0f);
                mat.SetFloat("_SmoothnessRemapMax", 1f);
                mat.SetFloat("_AORemapMin", 0f);
                mat.SetFloat("_AORemapMax", 1f);
                HDMaterial.ValidateMaterial(mat);
                EditorUtility.SetDirty(mat);
                mats.Add(slot.slot, mat);
            }
            return mats;
        }


        internal static Dictionary<string,string> PlayerBones()
        {
            return new Dictionary<string,string>(StringComparer.Ordinal)
            {
                {"Hips","Hips"}, {"Spine","Spine02"}, {"Chest","Spine01"}, {"UpperChest","Spine"},
                {"Neck","neck"}, {"Head","Head"},
                {"LeftUpperLeg","LeftUpLeg"}, {"LeftLowerLeg","LeftLeg"}, {"LeftFoot","LeftFoot"}, {"LeftToes","LeftToeBase"},
                {"RightUpperLeg","RightUpLeg"}, {"RightLowerLeg","RightLeg"}, {"RightFoot","RightFoot"}, {"RightToes","RightToeBase"},
                {"LeftShoulder","LeftShoulder"}, {"LeftUpperArm","LeftArm"}, {"LeftLowerArm","LeftForeArm"}, {"LeftHand","LeftHand"},
                {"RightShoulder","RightShoulder"}, {"RightUpperArm","RightArm"}, {"RightLowerArm","RightForeArm"}, {"RightHand","RightHand"}
            };
        }

        static Dictionary<string,string> AnimationBones()
        {
            var d = new Dictionary<string,string>(StringComparer.Ordinal)
            {
                {"Hips","pelvis"}, {"Spine","spine_01"}, {"Chest","spine_02"}, {"UpperChest","spine_03"},
                {"Neck","neck_01"}, {"Head","Head"}
            };
            var roles = new[]{"UpperLeg","LowerLeg","Foot","Toes","Shoulder","UpperArm","LowerArm","Hand"};
            var names = new[]{"thigh","calf","foot","ball","clavicle","upperarm","lowerarm","hand"};
            var fingers = new[]{"Thumb","Index","Middle","Ring","Little"};
            var sourceFingers = new[]{"thumb","index","middle","ring","pinky"};
            var phalanges = new[]{"Proximal","Intermediate","Distal"};
            foreach (var side in new[]{"Left","Right"})
            {
                var suffix = side=="Left" ? "l" : "r";
                for (int i=0; i<roles.Length; i++) d.Add(side+roles[i], names[i]+"_"+suffix);
                for (int i=0; i<fingers.Length; i++)
                    for (int j=0; j<phalanges.Length; j++)
                        d.Add(side+fingers[i]+phalanges[j], sourceFingers[i]+"_"+(j+1).ToString("D2")+"_"+suffix);
            }
            return d;
        }

        static string Canonical(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        static HumanBone[] HumanMap(Dictionary<string,string> mapping, HashSet<string> transforms)
        {
            var humans = new List<HumanBone>();
            for (int i=0; i<HumanTrait.BoneCount; i++)
            {
                var name = HumanTrait.BoneName[i];
                var match = mapping.FirstOrDefault(x => Canonical(x.Key)==Canonical(name));
                if (string.IsNullOrEmpty(match.Key))
                {
                    if (HumanTrait.RequiredBone(i)) throw new InvalidDataException("Required humanoid bone not mapped: " + name);
                    continue;
                }
                if (!transforms.Contains(match.Value))
                    throw new InvalidDataException("Humanoid source transform not found: " + match.Value);
                var h = new HumanBone{humanName = name, boneName = match.Value};
                h.limit.useDefaultValues = true;
                humans.Add(h);
            }
            return humans.ToArray();
        }

        static void BasicModel(ModelImporter im)
        {
            im.animationType=ModelImporterAnimationType.Human;
            im.importAnimation=true;
            im.optimizeGameObjects=false; // body/head renderers and mapped transforms remain accessible
            im.preserveHierarchy=true;
            im.globalScale=1f;
            im.importCameras=false; im.importLights=false;
            im.importNormals=ModelImporterNormals.Import;
            im.importTangents=ModelImporterTangents.Import;
            im.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
        }

        static Avatar LoadedAvatar(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault(a=>a.isHuman && a.isValid);
        }

        internal static Avatar ConfigureAvatar(string path, Dictionary<string,string> mapping, Dictionary<string,Material> mats)
        {
            var im = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!im) throw new InvalidDataException("FBX ModelImporter not found: " + path);
            // Inspect the currently imported hierarchy before asking Unity to build a mapped avatar.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!model) throw new InvalidDataException("No imported model root: " + path);
            var transforms = model.GetComponentsInChildren<Transform>(true);
            var names = new HashSet<string>(transforms.Select(t=>t.name), StringComparer.Ordinal);
            var desc=im.humanDescription;
            desc.human = HumanMap(mapping, names);
            if (desc.skeleton == null || desc.skeleton.Length == 0)
                desc.skeleton=SkeletonOf(transforms);
            desc.upperArmTwist=.5f;desc.lowerArmTwist=.5f;desc.upperLegTwist=.5f;desc.lowerLegTwist=.5f;
            desc.armStretch=.05f;desc.legStretch=.05f;desc.feetSpacing=0;desc.hasTranslationDoF=false;
            BasicModel(im);
            im.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            im.humanDescription=desc;
            if (mats != null)
                foreach (var pair in mats)
                    im.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),pair.Key),pair.Value);
            im.SaveAndReimport();
            var avatar=LoadedAvatar(path);
            if (!avatar)
            {
                // A-pose sources may need calibrated humanoid skeleton rotations. Only the Avatar's pose is touched.
                var calibrated = CalibratedTPose(path,mapping);
                im=(ModelImporter)AssetImporter.GetAtPath(path);
                desc=im.humanDescription;desc.human=HumanMap(mapping,names);desc.skeleton=calibrated;

                im.humanDescription=desc; im.SaveAndReimport();
                avatar=LoadedAvatar(path);
            }
            if (!avatar || !avatar.isHuman || !avatar.isValid)
                throw new InvalidOperationException("Unity rejected the mapped Humanoid Avatar for " + path + ". Do not publish a surrogate rig.");
            return avatar;
        }

        static SkeletonBone[] SkeletonOf(Transform[] transforms)
        {
            return transforms.Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray();
        }

        static SkeletonBone[] CalibratedTPose(string path, Dictionary<string,string> mapping)
        {
            var preview=EditorSceneManager.NewPreviewScene();
            GameObject go=null;
            try
            {
                go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),preview);
                var tr=go.GetComponentsInChildren<Transform>(true);
                Transform M(string role)=>tr.First(t=>t.name==mapping[role]);
                var shoulderAxis=(M("RightUpperArm").position-M("LeftUpperArm").position).normalized;
                foreach(var side in new[]{"Left","Right"})
                {
                    var upper=M(side+"UpperArm");var elbow=M(side+"LowerArm");var hand=M(side+"Hand");
                    var desired=side=="Right"?shoulderAxis:-shoulderAxis;
                    desired=Vector3.ProjectOnPlane(desired,go.transform.up).normalized;
                    if (desired.sqrMagnitude < .5f) throw new InvalidDataException("Invalid T-pose shoulder alignment in " + path);
                    upper.rotation=Quaternion.FromToRotation((elbow.position-upper.position).normalized,desired)*upper.rotation;
                    elbow.rotation=Quaternion.FromToRotation((hand.position-elbow.position).normalized,desired)*elbow.rotation;
                }
                return SkeletonOf(tr);
            }
            finally
            {
                if (go) Object.DestroyImmediate(go);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        static bool Loop(string name)=>name.StartsWith("Idle_",StringComparison.Ordinal)
            || name.StartsWith("Walk_",StringComparison.Ordinal) || name.StartsWith("Run_",StringComparison.Ordinal)
            || name=="Jump_in_the_air";

        static Dictionary<string,AnimationClip> ImportRetargetClips(SurvivorManifest m, Avatar animAvatar)
        {
            var all = new Dictionary<string,AnimationClip>(StringComparer.Ordinal);
            foreach(var r in m.clips)
            {
                var im=AssetImporter.GetAtPath(r.path) as ModelImporter;
                if (!im) throw new InvalidDataException("Missing FBX clip importer " + r.path);
                BasicModel(im);
                im.avatarSetup=ModelImporterAvatarSetup.CopyFromOther;
                im.sourceAvatar=animAvatar; // exclusively the same 66-bone rig, never the character's different bind pose
                im.SaveAndReimport();
                im=(ModelImporter)AssetImporter.GetAtPath(r.path);
                var takes=im.defaultClipAnimations;
                if (takes==null || takes.Length!=1)
                    throw new InvalidDataException("Unexpected source animation take count for " + r.path);
                var take=takes[0];take.name=r.id;
                take.loopTime=Loop(r.id);take.loopPose=Loop(r.id);
                take.lockRootRotation=true;take.lockRootPositionXZ=true;take.lockRootHeightY=true;
                take.keepOriginalOrientation=true;take.keepOriginalPositionXZ=true;take.keepOriginalPositionY=true;
                take.heightFromFeet=false;
                im.clipAnimations=new[]{take}; im.SaveAndReimport();
                var clip=AssetDatabase.LoadAllAssetsAtPath(r.path).OfType<AnimationClip>()
                    .FirstOrDefault(a=>!a.name.StartsWith("__preview__",StringComparison.Ordinal));
                if (!clip||!clip.humanMotion||clip.legacy||clip.length<=0)
                    throw new InvalidOperationException("Clip is not a valid retargetable humanoid motion: " + r.id);
                all.Add(r.id,clip);
            }
            return all;
        }

        static AnimatorController CreateController(Dictionary<string,AnimationClip> c)
        {
            var existing=ExistingOwned<AnimatorController>(ControllerPath);
            if(existing)
            {
                EnableIdleFootIK(existing);
                ValidateController(existing,c);
                return existing;
            }
            var control=AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            if(!control)throw new IOException("Animator controller not created: "+ControllerPath);
            MarkOwned(control);
            control.AddParameter("Speed",AnimatorControllerParameterType.Float);
            foreach(var name in new[]{"Grounded","Crouched","Driving"})
                control.AddParameter(new AnimatorControllerParameter {name=name,type=AnimatorControllerParameterType.Bool, defaultBool=name=="Grounded"});
            foreach(var name in new[]{"Jump","Dash","Interact"})
                control.AddParameter(name,AnimatorControllerParameterType.Trigger);
            var sm=control.layers[0].stateMachine;
            AnimatorState Blend(string label, Vector3 at, string[] ids, float[] thresholds)
            {
                var tree=new BlendTree{name=label+" Blend",blendType=BlendTreeType.Simple1D,blendParameter="Speed",useAutomaticThresholds=false};
                AssetDatabase.AddObjectToAsset(tree,control);
                for(int i=0;i<ids.Length;i++)tree.AddChild(c[ids[i]],thresholds[i]);
                EditorUtility.SetDirty(tree);
                var s=sm.AddState(label,at);s.motion=tree;s.writeDefaultValues=false;return s;
            }
            AnimatorState State(string label,string id,int x,int y)
            {

                var s=sm.AddState(label,new Vector3(x,y,0));s.motion=c[id];s.writeDefaultValues=false;return s;
            }
            var ground=Blend("Locomotion",new Vector3(250,20,0),
                new[]{"Idle_relaxed","Walk_forwards","Run_jog_forwards","Run_sprint"},new[]{0f,4.2f,5.2f,6.8f});
            var crouch=Blend("Crouch",new Vector3(250,160,0),
                new[]{"Idle_crouching","Walk_crouched_forwards"},new[]{0f,2.1f});
            var jump=State("JumpTakeOff","Jump_take_off",490,20);
            var air=State("Airborne","Jump_in_the_air",710,20);
            var landing=State("Landing","Jump_landing",930,20);
            var dash=State("Dash","Dodge_roll",490,160);
            var interact=State("Interact","Action_interact",710,160);
            var sit=State("SitDown","Action_sit_down",490,310);
            var seat=State("Driving","Idle_sitting",710,310);
            var stand=State("StandUp","Action_stand_up_from_sitting",930,310);
            sm.defaultState=ground;
            // A true Driving condition gets priority at any point in another state, without repeatedly resetting seat animations.
            foreach (var s in new[]{ground,crouch,jump,air,landing,dash,interact,stand})
                When(s,sit,.10f,null,("Driving",true));
            AtEnd(sit,seat,.12f,.88f,("Driving",true));When(sit,stand,.12f,null,("Driving",false));
            When(seat,stand,.13f,null,("Driving",false));
            AtEnd(stand,ground,.13f,.90f,("Driving",false));
            foreach(var s in new[]{ground,crouch})
            {
                When(s,jump,.07f,"Jump",("Driving",false));
                When(s,dash,.08f,"Dash",("Driving",false));
                When(s,interact,.10f,"Interact",("Driving",false));
                When(s,air,.08f,null,("Grounded",false),("Driving",false));
            }
            When(ground,crouch,.13f,null,("Grounded",true),("Crouched",true));
            When(crouch,ground,.13f,null,("Grounded",true),("Crouched",false));
            AtEnd(jump,landing,.07f,.35f,("Grounded",true));
            AtEnd(jump,air,.07f,.78f,("Grounded",false));
            When(air,landing,.08f,null,("Grounded",true));
            When(landing,air,.07f,null,("Grounded",false));
            foreach(var s in new[]{landing,dash,interact})
            {
                AtEnd(s,crouch,.12f,.86f,("Grounded",true),("Crouched",true));
                AtEnd(s,ground,.12f,.86f,("Grounded",true),("Crouched",false));
                AtEnd(s,air,.07f,.86f,("Grounded",false));
            }
            EnableIdleFootIK(control);
            EditorUtility.SetDirty(control);AssetDatabase.SaveAssets();ValidateController(control,c);
            return control;
        }

        static void EnableIdleFootIK(AnimatorController controller)
        {
            var layers=controller.layers;
            if(layers.Length!=1)throw new InvalidDataException("Expected exactly one Rust player controller layer");
            if(layers[0].iKPass)return;
            layers[0].iKPass=true;controller.layers=layers;
            EditorUtility.SetDirty(controller);AssetDatabase.SaveAssets();
        }
        static AnimatorStateTransition Transition(AnimatorState from,AnimatorState to,float fade, float exit=-1)
        {
            var t=from.AddTransition(to);t.hasExitTime=exit>=0;t.exitTime=Mathf.Max(0,exit);
            t.hasFixedDuration=true;t.duration=fade;t.offset=0;t.canTransitionToSelf=false;
            t.interruptionSource=TransitionInterruptionSource.SourceThenDestination;t.orderedInterruption=true;
            return t;
        }

        static void When(AnimatorState from,AnimatorState to,float fade,string trigger,params (string name,bool value)[] conditions)
        {
            var t=Transition(from,to,fade);
            if(trigger!=null)t.AddCondition(AnimatorConditionMode.If,0,trigger);
            foreach(var p in conditions)t.AddCondition(p.value?AnimatorConditionMode.If:AnimatorConditionMode.IfNot,0,p.name);
        }

        static void AtEnd(AnimatorState from,AnimatorState to,float fade,float exit,params (string name,bool value)[] conditions)
        {
            var t=Transition(from,to,fade,exit);
            foreach(var p in conditions)t.AddCondition(p.value?AnimatorConditionMode.If:AnimatorConditionMode.IfNot,0,p.name);
        }

        static void ValidateController(AnimatorController c,Dictionary<string,AnimationClip> clips)
        {
            var wanted=new[]{"Speed","Grounded","Crouched","Driving","Jump","Dash","Interact"};
            if (!wanted.All(x=>c.parameters.Any(p=>p.name==x)))throw new InvalidOperationException("Missing runtime Animator parameters");
            if(c.layers==null||c.layers.Length!=1||!c.layers[0].iKPass)throw new InvalidDataException("Rust player controller must have one IK-enabled base layer");
            var states=c.layers[0].stateMachine.states;
            foreach(var state in new[]{"Locomotion","Crouch","JumpTakeOff","Airborne","Landing","Dash","Interact","SitDown","Driving","StandUp"})
                if(!states.Any(x=>x.state.name==state&&x.state.motion))throw new InvalidDataException("Missing loaded animator state "+state);
            var bank=new HashSet<AnimationClip>(clips.Values);
            if(c.animationClips.Length<13||c.animationClips.Any(x=>!x||!x.humanMotion||!bank.Contains(x)))
                throw new InvalidOperationException("Controller references a missing or unverified animation.");
        }

        static AudioClip Audio(string p,bool loop=false)
        {
            RequireFile(p);var ai=AssetImporter.GetAtPath(p) as AudioImporter;
            if(!ai)throw new InvalidDataException("Invalid AudioImporter "+p);
            ai.forceToMono=true;
            var a=ai.defaultSampleSettings;
            a.loadType=loop?AudioClipLoadType.CompressedInMemory:AudioClipLoadType.DecompressOnLoad;
            a.compressionFormat=loop?AudioCompressionFormat.Vorbis:AudioCompressionFormat.PCM;
            a.quality=.90f;
            a.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            ai.defaultSampleSettings=a;ai.SaveAndReimport();
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            if(!clip||clip.samples<1||clip.channels!=1||clip.frequency<22050||clip.length<=0)
                throw new InvalidDataException("Invalid source recording: "+p);
            return clip;
        }


        static AudioClip[] Footsteps(string kind)=>Enumerable.Range(1,3)
            .Select(i=>Audio(StepSounds+"footstep_"+kind+"_"+i.ToString("D2")+".wav")).ToArray();

        static RustPlayerAudioBank CreateAudioBank()
        {
            var bank=ExistingOwned<RustPlayerAudioBank>(AudioBankPath);
            if(!bank){bank=ScriptableObject.CreateInstance<RustPlayerAudioBank>();AssetDatabase.CreateAsset(bank,AudioBankPath);MarkOwned(bank);}
            bank.dirt=Footsteps("dirt");bank.grass=Footsteps("grass");bank.stone=Footsteps("concrete");
            bank.wood=Footsteps("wood");bank.metal=Footsteps("metal");bank.water=Footsteps("water");
            bank.breathing=Audio(PlayerSounds+"breathing.wav",true);bank.breathingHeavy=Audio(PlayerSounds+"breathing_heavy.wav",true);
            bank.jump=Audio(PlayerSounds+"jump_grunt.wav");bank.landDirt=Audio(PlayerSounds+"jump_land_dirt.wav");
            bank.landGrass=Audio(PlayerSounds+"jump_land_grass.wav");bank.sit=Audio(PlayerSounds+"sit_seat.wav");
            bank.stand=Audio(PlayerSounds+"stand_seat.wav");bank.scanner=Audio(PlayerSounds+"scanner.wav");
            bank.heal=Audio(PlayerSounds+"heal.wav");EditorUtility.SetDirty(bank);
            return bank;
        }

        static int CountAudio(RustPlayerAudioBank b)
        {
            if(!b)throw new InvalidDataException("No Rust audio bank");
            var all=new[]{b.dirt,b.grass,b.stone,b.wood,b.metal,b.water}.SelectMany(x=>x??Array.Empty<AudioClip>())
                .Concat(new[]{b.breathing,b.breathingHeavy,b.jump,b.landDirt,b.landGrass,b.sit,b.stand,b.scanner,b.heal}).ToArray();
            if(all.Length!=27||all.Any(x=>!x||x.length<=0))throw new InvalidDataException("Incomplete real Rust player recordings");
            return all.Length;
        }

        static float CreatePrefab(SurvivorManifest m, Avatar avatar,AnimatorController controller,Dictionary<string,Material> materials,int headLayer)
        {
            ExistingOwned<GameObject>(PrefabPath);
            ExistingOwned<GameObject>(ResourcePrefab);
            var preview=EditorSceneManager.NewPreviewScene();
            GameObject root=null,variant=null;
            try
            {
                root=EditorUtility.CreateGameObjectWithHideFlags("RustPlayer",HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(root,preview);root.hideFlags=HideFlags.None;
                root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var cc=root.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.35f;cc.center=Vector3.up*.90f;
                cc.stepOffset=.35f;cc.slopeLimit=45f;cc.skinWidth=.035f;cc.minMoveDistance=0;
                root.AddComponent<RustFootsteps>();
                var player=root.AddComponent<RustPlayerController>(); // RequireComponent owns Skills and VehicleEnterExit
                var art=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(m.modelPath),preview);
                art.transform.SetParent(root.transform,false);art.name="Survivor_Visual";
                // Measure downloaded geometry; no hidden cube/primitive placeholders.
                var renderers=art.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if(renderers.Length!=2)throw new InvalidDataException("Expected the two separated original skinned surfaces");
                var body=renderers.Single(r=>r.name==m.bodyRenderer);var head=renderers.Single(r=>r.name==m.headRenderer);
                foreach(var r in renderers)
                {
                    var slot=m.renderers.Single(x=>x.name==r.name).material;
                    r.sharedMaterials=new[]{materials[slot]};r.enabled=true;r.forceRenderingOff=false;
                    r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;r.updateWhenOffscreen=true;
                }
                head.gameObject.layer=headLayer; // only the local view camera excludes this bit; other cameras retain head and shadows.
                var animator=art.GetComponentInChildren<Animator>(true);
                if(!animator)throw new InvalidDataException("Humanoid model has no bound Animator");
                animator.avatar=avatar;animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                if(!animator.GetComponent<RustPlayerFootIK>())animator.gameObject.AddComponent<RustPlayerFootIK>();
                var nodes=art.GetComponentsInChildren<Transform>(true);
                var front=nodes.Single(t=>t.name=="headfront");
                var skull=nodes.Single(t=>t.name=="Head");
                var dir=Vector3.ProjectOnPlane(front.position-skull.position,Vector3.up);
                if(dir.sqrMagnitude<.001f)throw new InvalidDataException("Rig front orientation not measurable");
                art.transform.Rotate(Vector3.up,Vector3.SignedAngle(dir,root.transform.forward,Vector3.up),Space.World);
                var bounds=ModelBounds(renderers);
                var height=bounds.size.y;
                if(height<1.70f||height>1.90f)
                    throw new InvalidDataException("Unexpected unit conversion; original source is 1.8m, got "+height);
                var scale=1.8f/height;art.transform.localScale*=scale;
                bounds=ModelBounds(renderers);art.transform.position-=Vector3.up*bounds.min.y;
                if(Mathf.Abs(ModelBounds(renderers).size.y-1.8f)>.01f)
                    throw new InvalidOperationException("Character unit normalization failed");
                player.ConfigurePrefab(art,animator,head);
                // The runtime range uses the pre-existing scene HDRP camera. This disabled camera template stores the local
                // eye/flashlight setup without creating an additional active camera or listener when the prefab is spawned.
                var eye=new GameObject("PlayerCamera");eye.transform.SetParent(root.transform,false);

                eye.transform.localPosition=new Vector3(0,1.65f,.32f);
                var cam=eye.AddComponent<Camera>();cam.enabled=false;cam.nearClipPlane=.03f;cam.farClipPlane=500f;
                cam.fieldOfView=75f;cam.cullingMask &= ~(1<<headLayer);
                if(!eye.GetComponent<HDAdditionalCameraData>())eye.AddComponent<HDAdditionalCameraData>();
                var lamp=new GameObject("FlashlightTemplate");lamp.transform.SetParent(eye.transform,false);
                lamp.transform.localPosition=new Vector3(.10f,-.08f,.1f);
                var light=lamp.AddComponent<Light>();light.enabled=false;light.type=LightType.Spot;
                light.color=new Color(.91f,.95f,1f);light.intensity=1100f;light.range=22f;light.spotAngle=53;
                light.shadows=LightShadows.Soft;var hd=lamp.AddComponent<HDAdditionalLightData>();hd.volumetricDimmer=.75f;
                hd.includeForRayTracing=true;eye.SetActive(false);
                var saved=PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
                if(!saved)throw new IOException("Failed to build RustPlayer prefab");
                MarkOwned(saved);
                if(!AssetDatabase.LoadAssetAtPath<GameObject>(ResourcePrefab))
                {
                    variant=(GameObject)PrefabUtility.InstantiatePrefab(saved,preview);
                    var resource=PrefabUtility.SaveAsPrefabAsset(variant,ResourcePrefab);
                    if(!resource)throw new IOException("Failed to build Resources variant");
                    MarkOwned(resource);
                }
                return ModelBounds(renderers).size.y;
            }
            finally
            {
                if(variant)Object.DestroyImmediate(variant);
                if(root)Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        static Bounds ModelBounds(SkinnedMeshRenderer[] renderers)
        {
            var b=new Bounds();bool initial=true;
            foreach(var r in renderers)
            {
                var mesh=r.sharedMesh;if(!mesh)throw new InvalidDataException("Missing original skinned geometry "+r.name);
                var min=mesh.bounds.min;var max=mesh.bounds.max;
                for(int k=0;k<8;k++)
                {
                    var p=r.transform.TransformPoint(new Vector3((k&1)==0?min.x:max.x,(k&2)==0?min.y:max.y,(k&4)==0?min.z:max.z));
                    if(initial){b=new Bounds(p,Vector3.zero);initial=false;}else b.Encapsulate(p);
                }
            }
            return b;
        }

        static Result ValidateAssets(SurvivorManifest m, Avatar avatar, Avatar animationAvatar,Dictionary<string,AnimationClip> clips)
        {
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(ResourcePrefab);
            if(!p||PrefabUtility.GetCorrespondingObjectFromSource(p)!=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath))
                throw new InvalidDataException("Runtime resource is not a variant of the generated prefab");
            var player=p.GetComponent<RustPlayerController>();var cc=p.GetComponent<CharacterController>();
            if(!player||!p.GetComponent<PlayerSkillsSystem>()||!p.GetComponent<VehicleEnterExit>()||!cc
                ||Mathf.Abs(cc.height-1.8f)>.001f||cc.radius<=0)
                throw new InvalidDataException("Required range-local player components missing");
            var anim=p.GetComponentInChildren<Animator>(true);var headLayer=GetHeadLayer(false);
            if(!anim||anim.avatar!=avatar||!avatar.isValid||!avatar.isHuman||anim.applyRootMotion)
                throw new InvalidDataException("Prefab is not bound to the valid survivor Humanoid Avatar");
            var sh=p.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(sh.Length!=2||sh.Single(x=>x.name==m.headRenderer).gameObject.layer!=headLayer
                ||sh.Single(x=>x.name==m.bodyRenderer).gameObject.layer==headLayer)
                throw new InvalidDataException("Separate head/body rendering contract failed");
            foreach(var r in sh)
                if(!r.sharedMesh||r.bones.Length==0||r.sharedMaterial.shader.name!="HDRP/Lit"
                    ||!r.sharedMaterial.GetTexture("_BaseColorMap")||!r.sharedMaterial.GetTexture("_NormalMap")
                    ||!r.sharedMaterial.GetTexture("_MaskMap"))throw new InvalidDataException("Unmapped skin PBR asset "+r.name);
            var cam=p.GetComponentInChildren<Camera>(true);
            if(!cam||cam.enabled||cam.gameObject.activeSelf||p.GetComponentInChildren<AudioListener>(true))
                throw new InvalidOperationException("Player prefab must not create another live scene camera/listener");
            ValidateController((AnimatorController)anim.runtimeAnimatorController,clips);
            var takes=AssetDatabase.LoadAllAssetsAtPath(m.modelPath).OfType<AnimationClip>().ToArray();
            var sourceWalkRun=new[]{"walk","run"}.All(n=>takes.Any(x=>x.name.ToLowerInvariant().Contains(n)&&x.length>0&&x.humanMotion));
            if(!sourceWalkRun)throw new InvalidOperationException("Original model locomotion animations not preserved");
            return new Result{model=m.modelPath,avatar=avatar.name,animationAvatar=animationAvatar.name,
                humanoidClips=clips.Count,sourceTriangles=m.sourceTriangles,importedTriangles=sh.Sum(r=>(int)r.sharedMesh.GetIndexCount(0)/3),
                validAvatar=true,separateHead=true,headLayer=headLayer,sourceWalkRun=true,noActivePrefabCamera=true,
                allRealArt=true,importedClips=clips.Keys.OrderBy(x=>x).ToArray()};
        }
    }
}
#endif
