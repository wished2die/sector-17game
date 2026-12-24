using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Sector17.Editor
{
    /// <summary>Imports two source-derived safe SCP visuals using the existing visual-only
    /// model pipeline. Existing Creature behavior, collision, profile keys and other bank
    /// entries remain untouched, including the specialized SCP-096.</summary>
    public static partial class SCPVisualAssetImporter049
    {
        static readonly string[] SafeNextCodes={"524","2295"};
        static readonly string[] SafeNextPrior={"173","049","106","939","049-2","682","1048","1048-A","017","280","966","529"};
        static readonly int[] SafeNextTriangles={35005,16794};
        static readonly float[] SafeNextHeights={.34f,.46f};
        static readonly int[] SafeNextMeshes={1,3};
        static readonly int[] SafeNextSlots={8,9};
        static readonly string[][] SafeNextBones={
            new[]{"Root","Hips","Spine","Chest","Neck1","Neck2","Head","Jaw","Ear_L","Ear_R","Front_Upper_L","Front_Lower_L","Front_Pastern_L","Front_Paw_L","Front_Upper_R","Front_Lower_R","Front_Pastern_R","Front_Paw_R","Tail1","Tail2","Tail3","Tail4","Tail5","Tail6","Hind_Upper_L","Hind_Lower_L","Hind_Pastern_L","Hind_Paw_L","Hind_Upper_R","Hind_Lower_R","Hind_Pastern_R","Hind_Paw_R"},
            new[]{"Root","Body","Head","Arm_L","Leg_L","Arm_R","Leg_R"}
        };
        [Serializable] sealed class SafeNextReport
        {
            public SafeNextEntry[] models;
            public int priorEntries;
            public bool pass;
        }
        [Serializable] sealed class SafeNextEntry
        {
            public string code;
            public int triangles,skinMeshes,rigBones,weightedBoneReferences,materialSlots;
            public float width,height,depth,floor;
            public string[] states;
            public bool realClips,visualOnly,nativeMaps,noncombat,rigidHeartFollowProof;
            public float rigidHeartMotionM,rigidHeartMaxDriftM;
        }

        static SCPVisualRegistry ReadSafeNextBank()
        {
            var bank=AssetDatabase.LoadAssetAtPath<SCPVisualRegistry>(BankPath);
            Require(bank&&bank.entries!=null&&SafeNextPrior.All(c=>bank.Find(c)!=null&&bank.Find(c).prefab),
                "all twelve previous verified models including 966/529 must already exist");
            Require(bank.entries.Where(e=>e!=null).GroupBy(e=>e.code).All(g=>g.Count()==1),
                "existing bank has unique code entries");
            Require(SafeNextCodes.All(c=>SCPVisualRegistry.Handles(c))&&!SCPVisualRegistry.Handles("096"),
                "safe registry dispatch enabled and specialized 096 remains independent");
            Require(SCPVisualRegistry.VisualCode("1048","ld_builder_bear_a")=="1048-A"&&
                SCPVisualRegistry.VisualCode("1048","ld_builder_bear_c")=="1048-C"&&
                SCPVisualRegistry.VisualCode("1048","ld_builder_bear")=="1048",
                "existing builder-bear variants unchanged");
            return bank;
        }

        static void ConfigureSafeNextTopology(string code)
        {
            var path=Folder(code)+FileCode(code)+".fbx";
            Require(File.Exists(path),"verified source-derived FBX "+code);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(path) as ModelImporter;
            Require(importer!=null,"real model importer "+code);
            // Preserve split material boundaries and thin weighted seam topology.
            if(importer.weldVertices){importer.weldVertices=false;importer.SaveAndReimport();}
        }

        static void AddSafeNextRabbitPoses()
        {
            const string code="524";
            string fbx=Folder(code)+FileCode(code)+".fbx";
            string path=Prefabs+FileCode(code)+".prefab";
            var clips=AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .Where(c=>!c.name.StartsWith("__preview__",StringComparison.Ordinal)).ToArray();
            var sniff=Pick(clips,"sniff");
            var sit=Pick(clips,"sit");
            var trot=Pick(clips,"trot");
            Require(sniff&&sit&&trot,"all original rabbit source poses available");
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var actor=root.GetComponent<SCPVisualActor>();
                var ctrl=actor&&actor.animator?actor.animator.runtimeAnimatorController as AnimatorController:null;
                Require(actor&&ctrl&&!actor.hasAttack,"existing visual-only, non-combat rabbit controller");
                var sm=ctrl.layers[0].stateMachine;
                // The existing safe action interface is Hug. Here it explicitly selects the
                // actual source sniff motion; no fabricated eat/attack animation is implied.
                var poses=new Dictionary<string,AnimationClip>{{"Hug",sniff},{"Sit",sit},{"Trot",trot}};
                foreach(var pose in poses)
                {
                    var existing=sm.states.FirstOrDefault(x=>x.state.name==pose.Key).state;
                    var state=existing?existing:sm.AddState(pose.Key);
                    state.motion=pose.Value;state.writeDefaultValues=true;
                }
                actor.hasHug=true;actor.hasAttack=false;
                EditorUtility.SetDirty(actor);EditorUtility.SetDirty(ctrl);EditorUtility.SetDirty(sm);
                Require(PrefabUtility.SaveAsPrefabAsset(root,path),"rabbit safe-pose prefab saved");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Sector17/SCP/Import verified 524 and 2295")]
        public static void BuildSafeRosterNext()
        {
            EnsureFolder(Prefabs);EnsureFolder(Models);EnsureFolder("Assets/Resources/Sector17");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var bank=ReadSafeNextBank();
            var previous=bank.entries.Where(e=>e!=null&&!SafeNextCodes.Contains(e.code)).ToList();
            var originals=previous.Select(e=>JsonUtility.ToJson(e)).ToArray();
            var additional=new List<SCPVisualRegistry.Entry>();
            for(int i=0;i<SafeNextCodes.Length;i++)
            {
                string code=SafeNextCodes[i];
                ConfigureSafeNextTopology(code);
                var e=Prefab(code,SafeNextHeights[i],SafeNextTriangles[i]);
                e.preserveAuthoredSize=true;additional.Add(e);
                if(code=="524")
                {
                    AddSafeNextRabbitPoses();
                    e.prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+FileCode(code)+".prefab");
                    Require(e.prefab,"saved genuine rabbit pose prefab");
                }
            }
            Require(previous.Select(e=>JsonUtility.ToJson(e)).SequenceEqual(originals),
                "all earlier registry object/audio/prefab references untouched");
            bank.entries=previous.Concat(additional).ToArray();
            EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();
            VerifySafeRosterNext();
        }

        static void VerifySafeMap(Material m,string property,int native,bool normal,bool color)
        {
            var tex=m.GetTexture(property) as Texture2D;
            Require(tex&&tex.width==native&&tex.height==native&&m.shader.name=="HDRP/Lit",
                m.name+" real native resolution "+property+" "+native);
            var imp=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter;
            Require(imp!=null&&imp.sRGBTexture==color&&imp.textureType==
                (normal?TextureImporterType.NormalMap:TextureImporterType.Default)&&!imp.isReadable,
                m.name+" correct import "+property);
        }

        static void VerifySafeNextMaterials(string code,Dictionary<string,Material> materials)
        {
            if(code=="524")
            {
                foreach(string suffix in new[]{"Fur_Ivory","Fur_Charcoal","Fur_InnerEar"})
                {
                    var m=materials["SCP524__"+suffix];
                    VerifySafeMap(m,"_BaseColorMap",512,false,true);
                    VerifySafeMap(m,"_NormalMap",512,true,false);
                }
                VerifySafeMap(materials["SCP524__Eye_Dark"],"_BaseColorMap",256,false,true);
                foreach(string suffix in new[]{"Nose_Rose","Pad_Pink"})
                {
                    var m=materials["SCP524__"+suffix];
                    VerifySafeMap(m,"_BaseColorMap",256,false,true);
                    VerifySafeMap(m,"_NormalMap",256,true,false);
                }
            }
            else
            {
                foreach(string suffix in new[]{"Cloth_Denim","Cloth_FadedGold","Cloth_FadedTeal","Cloth_Rose","Cloth_WarmBeige"})
                {
                    var m=materials["SCP2295__"+suffix];
                    VerifySafeMap(m,"_BaseColorMap",suffix=="Cloth_WarmBeige"?2048:1024,false,true);
                    VerifySafeMap(m,"_NormalMap",2048,true,false);
                    VerifySafeMap(m,"_MaskMap",2048,false,false);
                }
                foreach(string suffix in new[]{"Hand_Stitches","Seam_Dark","Heart_Pin_Edge","Heart_Enamel"})
                    Require(materials.ContainsKey("SCP2295__"+suffix),"authored real cloth/heart geometry "+suffix);
            }
        }

        // Unity may optimize BlendWeight away on the exact single-influence brooch.
        // Prove the real rigid attachment by baking the production non-readable mesh
        // through genuine imported animation samples, not by accepting an unweighted mesh.
        static void VerifyRigidHeartFollow(SCPVisualActor actor,SkinnedMeshRenderer brooch,AnimationClip[] clips,
            out float maxMotion,out float maxDrift)
        {
            var mesh=brooch.sharedMesh;
            var body=brooch.bones.SingleOrDefault(b=>b&&b.name=="Body");
            Require(body&&brooch.bones.Length==7&&mesh.bindposeCount==7&&
                mesh.vertexCount==246&&brooch.rootBone&&brooch.rootBone.name=="Root",
                "actual optimized single-influence heart rig and bindposes");
            var trs=actor.animator.GetComponentsInChildren<Transform>(true);
            var positions=trs.Select(t=>t.localPosition).ToArray();
            var rotations=trs.Select(t=>t.localRotation).ToArray();
            var scales=trs.Select(t=>t.localScale).ToArray();
            var baked=new Mesh();
            maxMotion=0;maxDrift=0;float expectedMotion=0,restoreDrift=0;
            Vector3[] neutral=null;
            try
            {
                brooch.BakeMesh(baked,true);
                neutral=baked.vertices.Select(v=>brooch.transform.TransformPoint(v)).ToArray();
                Require(neutral.Length==mesh.vertexCount,"actual brooch skin bakes all vertices");
                var reference=neutral.Select(v=>body.InverseTransformPoint(v)).ToArray();
                foreach(var clip in clips)
                {
                    Require(clip,"genuine source clip for rigid heart movement");
                    for(int f=0;f<=4;f++)
                    {
                        clip.SampleAnimation(actor.animator.gameObject,clip.length*.249f*f);
                        brooch.BakeMesh(baked,true);
                        var vs=baked.vertices;
                        Require(vs.Length==neutral.Length,"continuous attached heart mesh under source pose");
                        for(int k=0;k<vs.Length;k++)
                        {
                            var world=brooch.transform.TransformPoint(vs[k]);
                            var expected=body.TransformPoint(reference[k]);
                            maxDrift=Mathf.Max(maxDrift,Vector3.Distance(world,expected));
                            maxMotion=Mathf.Max(maxMotion,Vector3.Distance(world,neutral[k]));
                            expectedMotion=Mathf.Max(expectedMotion,Vector3.Distance(expected,neutral[k]));
                        }
                    }
                }
            }
            finally
            {
                for(int n=0;n<trs.Length;n++)
                {
                    trs[n].localPosition=positions[n];trs[n].localRotation=rotations[n];trs[n].localScale=scales[n];
                }
                try
                {
                    if(neutral!=null)
                    {
                        brooch.BakeMesh(baked,true);
                        var restored=baked.vertices;
                        Require(restored.Length==neutral.Length,"restored actual heart mesh vertex count");
                        for(int k=0;k<restored.Length;k++)restoreDrift=Mathf.Max(restoreDrift,
                            Vector3.Distance(brooch.transform.TransformPoint(restored[k]),neutral[k]));
                    }
                }
                finally{UnityEngine.Object.DestroyImmediate(baked);}
            }
            Require(expectedMotion>.001f&&maxMotion>.001f&&maxDrift<.0015f&&restoreDrift<.00075f,
                "real Body-bone driven brooch motion/restoration; expected="+expectedMotion+" motion="+maxMotion+" drift="+maxDrift+" restore="+restoreDrift);
            Debug.Log("SCP SAFE HEART RIGID BAKEMESH PASS: actual="+maxMotion+"m expected="+expectedMotion+
                "m maximum Body-relative drift="+maxDrift+"m restored="+restoreDrift+"m");
        }

        /// <summary>Validates actual neutral geometry, skinned seams, source clips and
        /// licensed material bindings. No Play Mode or scene alteration necessary.</summary>
        [MenuItem("Sector17/SCP/Verify 524 and 2295 visual bank")]
        public static void VerifySafeRosterNext()
        {
            var bank=ReadSafeNextBank();
            var report=new SafeNextReport{models=new SafeNextEntry[SafeNextCodes.Length],
                priorEntries=bank.entries.Count(e=>e!=null&&!SafeNextCodes.Contains(e.code))};
            for(int i=0;i<SafeNextCodes.Length;i++)
            {
                var code=SafeNextCodes[i];var e=bank.Find(code);
                Require(e!=null&&e.prefab&&e.animated&&e.preserveAuthoredSize&&
                    Mathf.Abs(e.modelHeight-SafeNextHeights[i])<.001f,"real authored scale bank entry "+code);
                Require(e.stepSounds.Length==0&&e.voiceSounds.Length==0&&e.attackSounds.Length==0,
                    "no invented or synthesized recordings in these visual-only additions "+code);
                GameObject instance=null;
                try
                {
                    instance=(GameObject)PrefabUtility.InstantiatePrefab(e.prefab);
                    Require(instance,"actual source-derived prefab instance "+code);
                    var actor=instance.GetComponent<SCPVisualActor>();
                    Require(actor&&actor.sourceCode==code&&actor.animator&&actor.animator.avatar&&actor.animator.avatar.isValid&&
                        !actor.animator.applyRootMotion&&actor.hasIdle&&actor.hasWalk&&actor.hasRun&&actor.hasHug&&!actor.hasAttack,
                        "original noncombat animation states "+code);
                    Require(instance.GetComponentsInChildren<Collider>(true).Length==0&&
                        instance.GetComponentsInChildren<Rigidbody>(true).Length==0,"single gameplay collision owner "+code);
                    var skins=instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    Require(skins.Length==SafeNextMeshes[i],"exact actual skinned meshes "+code+" "+skins.Length);
                    var refs=new HashSet<Transform>();var skeleton=new HashSet<string>();
                    foreach(var t in actor.animator.GetComponentsInChildren<Transform>(true))skeleton.Add(t.name);
                    Require(SafeNextBones[i].All(skeleton.Contains),"retained source bone hierarchy "+code);
                    var materials=new Dictionary<string,Material>(StringComparer.Ordinal);
                    bool gotBounds=false;Bounds bounds=default;int tris=0;
                    SkinnedMeshRenderer rigidHeart=null;
                    foreach(var skin in skins)
                    {
                        var mesh=skin.sharedMesh;
                        bool isHeart=code=="2295"&&skin.name=="SCP2295_LeftThorax_HeartBrooch";
                        Require(mesh&&mesh.vertexCount>0&&mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)&&
                            mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.BlendIndices)&&
                            (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.BlendWeight)||isHeart)&&!mesh.isReadable,
                            "real weighted non-readable UV mesh "+code+"/"+skin.name);
                        if(isHeart)
                        {
                            Require(!rigidHeart&&mesh.subMeshCount==2&&
                                Enumerable.Range(0,mesh.subMeshCount).Sum(s=>(int)(mesh.GetIndexCount(s)/3))==136&&
                                skin.sharedMaterials.Length==2&&skin.sharedMaterials.All(m=>m)&&
                                skin.sharedMaterials.Select(m=>m.name).OrderBy(n=>n,StringComparer.Ordinal).SequenceEqual(
                                    new[]{"SCP2295__Heart_Enamel","SCP2295__Heart_Pin_Edge"}),
                                "exact 136-triangle authored heart brooch, two solid materials");
                            rigidHeart=skin;
                        }
                        Require(skin.bones.Length>0&&skin.bones.All(b=>b),"skin bones retained "+skin.name);
                        foreach(var b in skin.bones)refs.Add(b);
                        for(int s=0;s<mesh.subMeshCount;s++)tris+=(int)(mesh.GetIndexCount(s)/3);
                        foreach(var m in skin.sharedMaterials)
                        {
                            Require(m&&m.shader&&m.shader.name=="HDRP/Lit"&&m.shader.isSupported,
                                "native HDRP material "+code+"/"+skin.name);
                            materials[m.name]=m;
                        }
                        var measured=ActualBounds(skin,mesh);
                        if(gotBounds)bounds.Encapsulate(measured);else{bounds=measured;gotBounds=true;}
                    }
                    Require(tris==SafeNextTriangles[i]&&materials.Count==SafeNextSlots[i],
                        "exact source-derived triangles/material slots "+code+" "+tris+"/"+materials.Count);
                    Require(refs.Count>0&&gotBounds&&Mathf.Abs(bounds.size.y-SafeNextHeights[i])<.035f&&Mathf.Abs(bounds.min.y)<.035f,
                        "rest-pose neutral floor/height "+code+" "+bounds.size+" bottom="+bounds.min.y);
                    VerifySafeNextMaterials(code,materials);
                    var ctrl=actor.animator.runtimeAnimatorController as AnimatorController;
                    Require(ctrl,"actual source pose controller "+code);
                    var states=ctrl.layers[0].stateMachine.states;
                    var names=states.Where(s=>s.state.motion is AnimationClip).Select(s=>s.state.name).ToArray();
                    var required=code=="524"?new[]{"Idle","Walk","Run","Hug","Sit","Trot"}:new[]{"Idle","Walk","Run","Hug"};
                    Require(required.All(names.Contains)&&!names.Contains("Attack"),"safe source clips present with no combat alias "+code);
                    foreach(var n in required)
                    {
                        var clip=states.First(s=>s.state.name==n).state.motion as AnimationClip;
                        var expected=code=="524"&&n=="Hug"?"sniff":n.ToLowerInvariant();
                        Require(clip&&clip.length>.15f&&AnimationUtility.GetCurveBindings(clip).Length>12&&
                            ClipTail(clip.name)==expected,"actual multi-bone original or locally authored source clip "+code+"/"+n);
                    }
                    float heartMotion=0,heartDrift=0;
                    if(code=="2295")
                    {
                        Require(rigidHeart,"exact actual weighted heart brooch present");
                        var proofClips=states.Where(s=>s.state.name=="Idle"||s.state.name=="Walk"||s.state.name=="Run"||s.state.name=="Hug")
                            .Select(s=>s.state.motion as AnimationClip).ToArray();
                        Require(proofClips.Length==4,"actual source body movement proof clips");
                        VerifyRigidHeartFollow(actor,rigidHeart,proofClips,out heartMotion,out heartDrift);
                    }
                    report.models[i]=new SafeNextEntry{code=code,triangles=tris,skinMeshes=skins.Length,
                        rigBones=SafeNextBones[i].Length,weightedBoneReferences=refs.Count,materialSlots=materials.Count,
                        width=bounds.size.x,height=bounds.size.y,depth=bounds.size.z,floor=bounds.min.y,states=names,
                        realClips=true,visualOnly=true,nativeMaps=true,noncombat=true,rigidHeartFollowProof=code=="2295",
                        rigidHeartMotionM=heartMotion,rigidHeartMaxDriftM=heartDrift};
                    Debug.Log("SCP SAFE NEXT REAL IMPORT PASS "+code+" tris="+tris+" skins="+skins.Length+" source bones="+SafeNextBones[i].Length+
                        " states="+string.Join(",",names));
                }
                finally{if(instance)UnityEngine.Object.DestroyImmediate(instance);}
            }
            report.pass=true;string dir="Logs/OvernightFinal/RosterNext2";
            Directory.CreateDirectory(dir);File.WriteAllText(dir+"/Unity-SafeRosterNext-validation.json",JsonUtility.ToJson(report,true));
        }
    }
}
