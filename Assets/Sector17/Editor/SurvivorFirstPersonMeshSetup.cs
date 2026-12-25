#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Sector17
{
    /// <summary>
    /// Generates local-only low-body and forearm render meshes from the released HandSeal FBX.
    /// No vertices, bone indices/weights, UVs, tangents, materials or bind poses are rewritten.
    /// Only complete source triangles are selected. External avatars and the source meshes stay unchanged.
    /// </summary>
    public static class SurvivorFirstPersonMeshSetup
    {
        const string ModelPath="Assets/Models/Player/RustSurvivor.fbx";
        const string Folder="Assets/Resources/Sector17/Player";
        public const string LegsPath=Folder+"/RustSurvivorFPLegs.asset";
        public const string ArmsPath=Folder+"/RustSurvivorFPArms.asset";
        const float LegTop=.92f;
        const float LegGearTop=.72f;
        const float ArmTop=1.13f;
        const float ArmWeightMin=.60f;

        [Serializable] sealed class Evidence
        {
            public string source,sourceSha256,legsPath,armsPath;
            public float groundY,sourceHeight,legsMaxBindY,armsMaxBindY;
            public int legsTriangles,armsTriangles,sourceBodyTriangles,sourceArmTriangles;
            public int legsVertices,armsVertices,sourceBones,armSubmeshes,legSubmeshes;
            public bool importerReadabilityRestored;
        }

        [MenuItem("Sector 17/Rust Range/Build local-only survivor subsets")]
        public static void Configure()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the first-person mesh extractor outside Play Mode.");
            var importer=AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if(!importer)throw new FileNotFoundException("Missing released survivor model",ModelPath);
            bool originalReadable=importer.isReadable;
            string sourceSha;
            using(var sha=System.Security.Cryptography.SHA256.Create())
            using(var stream=File.OpenRead(ModelPath))
                sourceSha=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
            Mesh legs=null,arms=null;
            Evidence qa=new Evidence {
                source=ModelPath,sourceSha256=sourceSha,legsPath=LegsPath,armsPath=ArmsPath
            };
            var preview=EditorSceneManager.NewPreviewScene();
            GameObject model=null;
            try
            {
                if(!originalReadable)
                {
                    importer.isReadable=true;
                    importer.SaveAndReimport();
                }
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                if(!asset)throw new InvalidDataException("Released survivor FBX is not imported.");
                model=(GameObject)PrefabUtility.InstantiatePrefab(asset,preview);
                model.transform.position=Vector3.zero;
                model.transform.rotation=Quaternion.identity;
                var all=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                SkinnedMeshRenderer body=null,upper=null,head=null;
                float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
                foreach(var sm in all)
                {
                    if(!sm.sharedMesh || !sm.sharedMesh.isReadable)
                        throw new InvalidDataException("Source geometry must be readable during this Editor operation.");
                    if(sm.name=="Body_Mesh")body=sm;
                    else if(sm.name=="Arms_Mesh")upper=sm;
                    else if(sm.name=="Head_Mesh")head=sm;
                    foreach(var vertex in sm.sharedMesh.vertices)
                    {
                        float y=sm.transform.TransformPoint(vertex).y;
                        lo=Mathf.Min(lo,y);
                        hi=Mathf.Max(hi,y);
                    }
                }
                if(!body || !upper || !head || !(hi-lo>1.70f && hi-lo<1.90f))
                    throw new InvalidDataException($"Source metre-space bounds invalid: {lo:F4}..{hi:F4}.");
                qa.groundY=lo;qa.sourceHeight=hi-lo;
                qa.sourceBones=model.GetComponentsInChildren<Transform>(true).Length;
                float metreScale=1.8f/(hi-lo);
                float bodyMax,armMax;
                int legCount,armCount;
                legs=Select(body,lo,metreScale,LegTop,"RustSurvivorFPLegs",out bodyMax,out legCount);
                arms=Select(upper,lo,metreScale,ArmTop,"RustSurvivorFPArms",out armMax,out armCount);
                qa.sourceBodyTriangles=TriangleCount(body.sharedMesh);qa.sourceArmTriangles=TriangleCount(upper.sharedMesh);
                qa.legsTriangles=legCount;qa.armsTriangles=armCount;
                qa.legsVertices=legs.vertexCount;qa.armsVertices=arms.vertexCount;
                qa.legSubmeshes=legs.subMeshCount;qa.armSubmeshes=arms.subMeshCount;
                qa.legsMaxBindY=bodyMax;qa.armsMaxBindY=armMax;
                if(legCount<3000 || armCount<6000 ||
                    legCount>=qa.sourceBodyTriangles || armCount>=qa.sourceArmTriangles ||
                    bodyMax>LegTop+.0001f || armMax>ArmTop+.0001f)
                    throw new InvalidDataException($"Unexpected local-only selection legs {legCount}/{qa.sourceBodyTriangles}; arms {armCount}/{qa.sourceArmTriangles}.");
                // Both candidates validated before writing either one. Existing asset GUIDs are retained.
                EnsureFolder(Folder);
                SaveMesh(legs,LegsPath);legs=null;
                SaveMesh(arms,ArmsPath);arms=null;
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if(model)Object.DestroyImmediate(model);
                EditorSceneManager.ClosePreviewScene(preview);
                if(legs)Object.DestroyImmediate(legs);
                if(arms)Object.DestroyImmediate(arms);
                var current=AssetImporter.GetAtPath(ModelPath) as ModelImporter;
                if(current && current.isReadable!=originalReadable)
                {
                    current.isReadable=originalReadable;
                    current.SaveAndReimport();
                }
            }
            qa.importerReadabilityRestored=((ModelImporter)AssetImporter.GetAtPath(ModelPath)).isReadable==originalReadable;
            if(!qa.importerReadabilityRestored)throw new InvalidDataException("Released FBX import readability was not restored.");
            Directory.CreateDirectory("Logs/SurvivorFirstPersonSubset");
            File.WriteAllText("Logs/SurvivorFirstPersonSubset/UnityMeshEvidence.json",JsonUtility.ToJson(qa,true));
            Debug.Log($"[SurvivorFirstPersonMeshSetup] {qa.legsTriangles}/{qa.sourceBodyTriangles} source legs triangles, {qa.armsTriangles}/{qa.sourceArmTriangles} source forearm triangles; no source vertices or skin streams rewritten.");
        }

        static Mesh Select(SkinnedMeshRenderer renderer,float ground,float scale,float maxY,string name,out float keptMax,out int triangleCount)
        {
            var source=renderer.sharedMesh;
            var vs=source.vertices;
            var result=Object.Instantiate(source);
            result.name=name;
            float[] heights=new float[vs.Length];
            for(int i=0;i<vs.Length;i++)
                heights[i]=(renderer.transform.TransformPoint(vs[i]).y-ground)*scale;
            float[] leftWeights=null,rightWeights=null;
            bool selectArms=renderer.name=="Arms_Mesh";
            if(selectArms)BuildForearmWeights(renderer,out leftWeights,out rightWeights);
            keptMax=float.NegativeInfinity;
            triangleCount=0;
            bool any=false;
            Bounds localBounds=default;
            for(int slot=0;slot<source.subMeshCount;slot++)
            {
                if(source.GetTopology(slot)!=MeshTopology.Triangles)
                    throw new InvalidDataException("Nontriangle source submesh in "+renderer.name);
                int[] ix=source.GetIndices(slot,true);
                // Remove only the high hip equipment trims: retain real kneeguards and boot laces.
                // Source geometry audit: below .92m the original clothing forms one connected pants/boots component.
                bool legGear=renderer.name=="Body_Mesh" && IsTacticalGear(renderer.sharedMaterials[slot]);
                var selected=new List<int>(ix.Length);
                for(int t=0;t<ix.Length;t+=3)
                {
                    int a=ix[t],b=ix[t+1],c=ix[t+2];
                    if(heights[a]>maxY || heights[b]>maxY || heights[c]>maxY)continue;
                    if(legGear && (heights[a]>LegGearTop || heights[b]>LegGearTop || heights[c]>LegGearTop))continue;
                    if(selectArms && !(
                        (leftWeights[a]>=ArmWeightMin && leftWeights[b]>=ArmWeightMin && leftWeights[c]>=ArmWeightMin) ||
                        (rightWeights[a]>=ArmWeightMin && rightWeights[b]>=ArmWeightMin && rightWeights[c]>=ArmWeightMin)))continue;
                    selected.Add(a);selected.Add(b);selected.Add(c);
                    keptMax=Mathf.Max(keptMax,Mathf.Max(heights[a],Mathf.Max(heights[b],heights[c])));
                    if(!any){localBounds=new Bounds(vs[a],Vector3.zero);any=true;}
                    localBounds.Encapsulate(vs[a]);localBounds.Encapsulate(vs[b]);localBounds.Encapsulate(vs[c]);
                }
                triangleCount+=selected.Count/3;
                // Absolute indices, same original material slot count even if a slot becomes empty.
                result.SetIndices(selected.ToArray(),MeshTopology.Triangles,slot,false,0);
            }
            if(!any || result.vertexCount!=source.vertexCount || result.subMeshCount!=source.subMeshCount ||
                result.bindposes.Length!=source.bindposes.Length ||
                result.GetVertexAttributes().Length!=source.GetVertexAttributes().Length)
            {
                Object.DestroyImmediate(result);
                throw new InvalidDataException("Unexpected source stream loss in "+renderer.name);
            }
            // Renderer localBounds keeps the original animation envelope; the extracted mesh bounds are exact.
            result.bounds=localBounds;
            return result;
        }

        // Source FBX uses four-bone skinning. Include all 15 real finger joints per side;
        // reject any triangle with a vertex dominated by shoulder, upper arm or torso.
        static void BuildForearmWeights(SkinnedMeshRenderer renderer, out float[] left, out float[] right)
        {
            var bones=renderer.bones;
            var weights=renderer.sharedMesh.boneWeights;
            if(weights.Length!=renderer.sharedMesh.vertexCount)
                throw new InvalidDataException("Released survivor has no complete bone weight stream.");
            var sides=new int[bones.Length];
            int nl=0,nr=0;
            for(int i=0;i<bones.Length;i++)
            {
                if(!bones[i])throw new InvalidDataException("Missing source arm bone.");
                string n=bones[i].name;
                if(IsForearmBone(n,"Left")){sides[i]=1;nl++;}
                else if(IsForearmBone(n,"Right")){sides[i]=2;nr++;}
            }
            if(nl!=17 || nr!=17)
                throw new InvalidDataException($"Source forearm/hand/finger mapping changed: {nl}/{nr}.");
            left=new float[weights.Length];right=new float[weights.Length];
            for(int i=0;i<weights.Length;i++)
            {
                BoneWeight w=weights[i];
                AddArmWeight(sides,w.boneIndex0,w.weight0,ref left[i],ref right[i]);
                AddArmWeight(sides,w.boneIndex1,w.weight1,ref left[i],ref right[i]);
                AddArmWeight(sides,w.boneIndex2,w.weight2,ref left[i],ref right[i]);
                AddArmWeight(sides,w.boneIndex3,w.weight3,ref left[i],ref right[i]);
            }
        }

        static void AddArmWeight(int[] sides,int index,float weight,ref float left,ref float right)
        {
            if(weight<=0f)return;
            if(index<0 || index>=sides.Length)throw new InvalidDataException("Invalid source arm skin index.");
            if(sides[index]==1)left+=weight;
            else if(sides[index]==2)right+=weight;
        }

        static bool IsForearmBone(string n,string s)
        {
            return n==s+"ForeArm" || n==s+"Hand" ||
                n.StartsWith(s+"Thumb",StringComparison.Ordinal) ||
                n.StartsWith(s+"Index",StringComparison.Ordinal) ||
                n.StartsWith(s+"Middle",StringComparison.Ordinal) ||
                n.StartsWith(s+"Ring",StringComparison.Ordinal) ||
                n.StartsWith(s+"Little",StringComparison.Ordinal);
        }
        static bool IsTacticalGear(Material m)
        {
            if(!m)throw new InvalidDataException("Missing survivor material slot during local subset extraction.");
            return m.name.StartsWith("Canvas077",StringComparison.Ordinal) || m.name.StartsWith("Leather077",StringComparison.Ordinal) || m.name.StartsWith("Hardware077",StringComparison.Ordinal);
        }

        static int TriangleCount(Mesh m)
        {
            int n=0;
            for(int i=0;i<m.subMeshCount;i++)n+=checked((int)m.GetIndexCount(i))/3;
            return n;
        }

        static void SaveMesh(Mesh mesh,string path)
        {
            var current=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(current)
            {
                EditorUtility.CopySerialized(mesh,current);
                EditorUtility.SetDirty(current);
                Object.DestroyImmediate(mesh);
            }
            else AssetDatabase.CreateAsset(mesh,path);
        }

        static void EnsureFolder(string folder)
        {
            var parts=folder.Split('/');
            string prefix=parts[0];
            for(int i=1;i<parts.Length;i++)
            {
                var next=prefix+"/"+parts[i];
                if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(prefix,parts[i]);
                prefix=next;
            }
        }
    }
}
#endif
