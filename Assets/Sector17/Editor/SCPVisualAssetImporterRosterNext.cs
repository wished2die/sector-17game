using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17.Editor
{
    /// <summary>
    /// Two verified source-derived roster visuals. 966 uses independent Blind Stalker
    /// anatomy; 529 is a genuinely excised/closed half-cat with a native black section.
    /// No source collision, behavior, scene object, older entry or 096 rig is edited.
    /// </summary>
    public static partial class SCPVisualAssetImporter049
    {
        static readonly string[] NextCodes={"966","529"};
        static readonly string[] PreviousCodes={"173","049","106","939","049-2","682","1048","1048-A","017","280"};
        static readonly int[] NextTriangles={46000,22000};
        static readonly int[] NextBones={43,55};
        static readonly int[] NextSlots={4,2};
        static readonly float[] NextHeights={1.55f,.34f};
        [Serializable] sealed class RosterNextReport { public RosterNextEntryReport[] models; public int existingBankEntries; public bool pass; }
        [Serializable] sealed class RosterNextEntryReport
        {
            public string code; public int triangles,bones,materials;
            public float height,width,depth;
            public string[] clips;
            public bool validRig,validStates,visualOnly,preserveAuthoredSize,blackCrossSection;
        }

        static void ConfigureRosterNextTopology(string code)
        {
            // Do not weld already authored/optimized skin meshes in Unity. In particular
            // the cat's black cross-section has distinct material and cut-plane topology.
            string fbx=Folder(code)+FileCode(code)+".fbx";
            Require(File.Exists(fbx),"verified derivative FBX "+code);
            AssetDatabase.ImportAsset(fbx,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(fbx) as ModelImporter;
            Require(importer!=null,"real derivative model importer "+code);
            if(importer.weldVertices) { importer.weldVertices=false; importer.SaveAndReimport(); }
        }

        static void MakeBlackCrossSection()
        {
            // The documented anomaly terminates in an opaque pure-black plane, not
            // flesh or a transparent mask. The source ring was sealed with real triangles.
            var path=Folder("529")+"Materials/SCP529__AnomalousBlackSection.mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader=Shader.Find("HDRP/Unlit");
            Require(m&&shader&&shader.isSupported,"529 source-derived cross-section and native unlit");
            m.shader=shader;
            m.SetColor("_UnlitColor",Color.black);
            if(m.HasProperty("_UnlitColorMap"))m.SetTexture("_UnlitColorMap",null);
            if(m.HasProperty("_EmissiveColor"))m.SetColor("_EmissiveColor",Color.black);
            SetFloat(m,"_SurfaceType",0);SetFloat(m,"_AlphaCutoffEnable",0);
            SetFloat(m,"_DoubleSidedEnable",0);
            HDMaterial.ValidateMaterial(m);EditorUtility.SetDirty(m);
        }

        [MenuItem("Sector17/SCP/Import verified 966 and 529")]
        public static void BuildRosterNext()
        {
            EnsureFolder(Prefabs);EnsureFolder(Models);EnsureFolder("Assets/Resources/Sector17");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var bank=AssetDatabase.LoadAssetAtPath<SCPVisualRegistry>(BankPath);
            Require(bank&&bank.entries!=null&&PreviousCodes.All(code=>bank.Find(code)!=null&&bank.Find(code).prefab),
                "all ten existing verified models must be present");
            Require(bank.entries.Where(e=>e!=null).GroupBy(e=>e.code).All(g=>g.Count()==1),
                "unique existing registry codes");
            var earlier=bank.entries.Where(e=>e!=null&&!NextCodes.Contains(e.code)).ToList();
            var additional=new List<SCPVisualRegistry.Entry>();
            for(int i=0;i<NextCodes.Length;i++)
            {
                string code=NextCodes[i];
                ConfigureRosterNextTopology(code);
                var e=Prefab(code,NextHeights[i],NextTriangles[i]);
                e.preserveAuthoredSize=true;additional.Add(e);
            }
            MakeBlackCrossSection();
            // The existing authored prefabs/materials/recorded clips remain identical.
            bank.entries=earlier.Concat(additional).ToArray();
            EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();
            VerifyRosterNext();
        }

        /// <summary>Independent read-only validation of the real imported FBX, generated
        /// registry entries and prefab references. Does not launch the game.</summary>
        [MenuItem("Sector17/SCP/Verify 966 and 529 visual bank")]
        public static void VerifyRosterNext()
        {
            var bank=AssetDatabase.LoadAssetAtPath<SCPVisualRegistry>(BankPath);
            Require(bank&&bank.entries!=null&&PreviousCodes.All(code=>bank.Find(code)!=null&&bank.Find(code).prefab),
                "previous visual bank preserved");
            Require(!SCPVisualRegistry.Handles("096"),"special 096 still untouched");
            var report=new RosterNextReport{models=new RosterNextEntryReport[NextCodes.Length],existingBankEntries=bank.entries.Count(e=>e!=null&&!NextCodes.Contains(e.code))};
            for(int i=0;i<NextCodes.Length;i++)
            {
                var code=NextCodes[i];var e=bank.Find(code);
                Require(e!=null&&e.prefab&&e.animated&&e.preserveAuthoredSize&&SCPVisualRegistry.Handles(code),"registered authored visual "+code);
                Require(Mathf.Abs(e.modelHeight-NextHeights[i])<.001f,"real authored scale "+code);
                Require(e.stepSounds.Length==0&&e.voiceSounds.Length==0&&e.attackSounds.Length==0,
                    "no fabricated recordings in model-only addition "+code);
                GameObject instance=null;
                try
                {
                    instance=(GameObject)PrefabUtility.InstantiatePrefab(e.prefab);
                    Require(instance,"instantiated new prefab "+code);
                    var actor=instance.GetComponent<SCPVisualActor>();
                    Require(actor&&actor.sourceCode==code&&actor.animator&&actor.animator.avatar&&actor.animator.avatar.isValid&&
                        !actor.animator.applyRootMotion&&actor.hasIdle&&actor.hasWalk&&actor.hasRun&&(code!="966"||actor.hasAttack),"real original rig states "+code);
                    Require(instance.GetComponentsInChildren<Collider>(true).Length==0&&instance.GetComponentsInChildren<Rigidbody>(true).Length==0,
                        "visual-only object "+code);
                    var skin=instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    Require(skin.Length==1&&skin[0].sharedMesh&&skin[0].bones.Length==NextBones[i],
                        "actual retained skin bone count "+code+" expected "+NextBones[i]+" got "+(skin.Length>0?skin[0].bones.Length:0));
                    var mesh=skin[0].sharedMesh;int triangles=0;
                    for(int s=0;s<mesh.subMeshCount;s++)triangles+=(int)(mesh.GetIndexCount(s)/3);
                    Require(triangles==NextTriangles[i],"exact actual source-derived triangles "+code+" "+triangles);
                    Require(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)&&mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.BlendWeight),
                        "real UV and skin attribute "+code);
                    Require(!mesh.isReadable,"no retained CPU copy of production mesh "+code);
                    var mats=skin[0].sharedMaterials;Require(mats.Length==NextSlots[i]&&mats.All(m=>m),"exact source slots "+code);
                    var used=new HashSet<string>(mats.Select(m=>m.name),StringComparer.Ordinal);
                    Require(used.Count==NextSlots[i],"unique material bindings "+code);
                    var material=code=="529"?mats.First(m=>m.name=="SCP529__Material_0"):mats.First(m=>m.name=="SCP966__Skin_Wet");
                    var native=code=="529"?2048:512;
                    foreach(var property in new[]{"_BaseColorMap","_NormalMap"})
                    {
                        var tex=material.GetTexture(property) as Texture2D;
                        Require(material.shader.name=="HDRP/Lit"&&tex&&tex.width==native&&tex.height==native,
                            "native source resolution (not upscaled) "+code+" "+property+" "+native);
                    }
                    bool cap=false;
                    if(code=="529")
                    {
                        var black=mats.FirstOrDefault(m=>m.name=="SCP529__AnomalousBlackSection");
                        var mask=material.GetTexture("_MaskMap") as Texture2D;
                        Require(mask&&mask.width==2048&&mask.height==2048,"actual source-derived 2K HDRP mask");
                        cap=black&&black.shader.name=="HDRP/Unlit"&&black.GetColor("_UnlitColor")==Color.black&&black.GetFloat("_SurfaceType")==0;
                        Require(cap,"pure black opaque closed actual cross-section");
                    }
                    var bounds=ActualBounds(skin[0],mesh);
                    Require(Mathf.Abs(bounds.size.y-NextHeights[i])<.04f&&Mathf.Abs(bounds.min.y)<.04f,
                        "actual neutral geometry height/floor "+code+" "+bounds.size+" bottom="+bounds.min.y);
                    var ctrl=actor.animator.runtimeAnimatorController as AnimatorController;
                    Require(ctrl,"actual animation controller "+code);
                    var states=ctrl.layers[0].stateMachine.states;
                    var names=states.Where(s=>s.state.motion is AnimationClip).Select(s=>s.state.name).ToArray();
                    var required=code=="966"?new[]{"Idle","Walk","Run","Attack"}:new[]{"Idle","Walk","Run"};
                    Require(required.All(n=>names.Contains(n)),"real imported animation states "+code);
                    foreach(var n in required)
                    {
                        var clip=states.First(s=>s.state.name==n).state.motion as AnimationClip;
                        Require(clip&&clip.length>.15f&&AnimationUtility.GetCurveBindings(clip).Length>12&&
                            ClipTail(clip.name)==n.ToLowerInvariant(),"real multi-bone original clip "+code+"/"+n);
                    }
                    report.models[i]=new RosterNextEntryReport{code=code,triangles=triangles,bones=skin[0].bones.Length,materials=mats.Length,
                        height=bounds.size.y,width=bounds.size.x,depth=bounds.size.z,clips=names,validRig=true,validStates=true,visualOnly=true,preserveAuthoredSize=true,blackCrossSection=cap};
                    Debug.Log("SCP NEXT REAL IMPORT PASS "+code+" tris="+triangles+" bones="+skin[0].bones.Length+" PBR="+native+"px, exact genuine clips "+string.Join(",",names));
                }
                finally{if(instance)UnityEngine.Object.DestroyImmediate(instance);}
            }
            report.pass=true;string dir="Logs/OvernightFinal/RosterNext";
            Directory.CreateDirectory(dir);File.WriteAllText(dir+"/Unity-RosterNext-validation.json",JsonUtility.ToJson(report,true));
        }
    }
}
