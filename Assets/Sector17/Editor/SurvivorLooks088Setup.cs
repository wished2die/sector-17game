#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace Sector17.Editor
{
    /// <summary>
    /// Imports authored facial deltas into a clone of the released head, never replaces
    /// the live rig or original FBX/prefabs. Source mesh matching is position+UV in
    /// physical bind space, not assumption of equal Unity importer vertex order.
    /// </summary>
    internal static class SurvivorLooks088Setup
    {
        const string BaseModel="Assets/Models/Player/RustSurvivor.fbx";
        const string Candidate="Assets/Models/Player/LooksNext/RustSurvivor_Looks.fbx";
        const string ExistingVisual="Assets/Resources/Sector17/Player/RustSurvivorVisual.prefab";
        const string Generated="Assets/Models/Player/LooksNext/Generated";
        const string BankPath="Assets/Resources/Sector17/Player/SurvivorLooks088.asset";
        const string Maps="Assets/Textures/Player/LooksNext/";
        const string BaseSha="42bff2ecb014fc050c679062bf6c098d3cc08496b0dcc6f5fdb0db1fe0d9b3fb";
        const string CandidateSha="90e6083307963be6faf96f40345729e63521a15aeca27fc06863bae6c3993cd3";
        const float PositionTolerance=.00055f, UVTolerance=.002f, Grid=.0006f;
        static readonly string[] FaceKeys=SurvivorLooks088.FaceKeys;

        static void Require(bool ok,string detail){if(!ok)throw new InvalidDataException("Looks088: "+detail);}
        static string Hash(string path)
        {
            Require(File.Exists(path),"missing "+path);
            using(var h=SHA256.Create())using(var file=File.OpenRead(path))
                return BitConverter.ToString(h.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        }
        static SkinnedMeshRenderer Part(GameObject root,string key)
        {
            Require(root,"missing model/prefab for "+key);
            var same=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.name==key).ToArray();
            Require(same.Length==1&&same[0].sharedMesh,"exactly one "+key);
            return same[0];
        }
        static Material Slot(SkinnedMeshRenderer r,string name)
        {
            var match=r.sharedMaterials.Where(m=>m&&m.name==name).Distinct().ToArray();
            Require(match.Length==1,"missing/ambiguous released slot "+r.name+"/"+name);
            return match[0];
        }
        static bool GoodMap(Material m,string property)
        {
            var t=m.HasProperty(property)?m.GetTexture(property):null;return t&&t.width==2048&&t.height==2048;
        }
        static void GoodBase(Material m)
        {
            Require(m&&m.shader&&m.shader.name=="HDRP/Lit"&&GoodMap(m,"_BaseColorMap")&&
                GoodMap(m,"_NormalMap")&&GoodMap(m,"_MaskMap"),"base PBR maps "+(m?m.name:"null"));
        }
        static void ImportCandidate()
        {
            AssetDatabase.ImportAsset(Candidate,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(Candidate) as ModelImporter;
            Require(importer,"candidate importer missing");
            // This model is an authoring source only, not a second humanoid runtime prefab.
            importer.isReadable=true;importer.importBlendShapes=true;importer.importAnimation=false;
            importer.importCameras=false;importer.importLights=false;importer.preserveHierarchy=true;
            importer.optimizeGameObjects=false;importer.globalScale=1;
            importer.meshCompression=ModelImporterMeshCompression.Off;
            importer.materialImportMode=ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
        }
        static Vector3Int Cell(Vector3 p)=>new Vector3Int(Mathf.FloorToInt(p.x/Grid),Mathf.FloorToInt(p.y/Grid),Mathf.FloorToInt(p.z/Grid));
        static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsNaN(v.y)&&!float.IsNaN(v.z)&&
            !float.IsInfinity(v.x)&&!float.IsInfinity(v.y)&&!float.IsInfinity(v.z);
        static int Shape(Mesh m,string key)
        {
            int id=-1;
            for(int i=0;i<m.blendShapeCount;i++){
                string name=m.GetBlendShapeName(i);
                if(name==key||name.EndsWith("."+key,StringComparison.Ordinal)||name.EndsWith(":"+key,StringComparison.Ordinal)){
                    Require(id<0,"duplicate authored blend shape "+key);id=i;
                }
            }
            Require(id>=0&&m.GetBlendShapeFrameCount(id)==1,"one authored shape frame "+key);
            Require(Mathf.Abs(m.GetBlendShapeFrameWeight(id,0)-100)<.01f,"authored 100% key "+key);
            return id;
        }

        static Mesh MapOriginalHead(SkinnedMeshRenderer original,SkinnedMeshRenderer candidate)
        {
            var source=original.sharedMesh;var authored=candidate.sharedMesh;
            Require(source.isReadable&&authored.isReadable,"head CPU data (original already enabled by 0.086)");
            var src=source.vertices;var dst=authored.vertices;var uv=source.uv;var duv=authored.uv;
            var sn=source.normals;var cn=authored.normals;
            Require(src.Length>1200&&dst.Length>1200&&uv.Length==src.Length&&duv.Length==dst.Length&&
                sn.Length==src.Length&&cn.Length==dst.Length,"real original/candidate head vertices, UV, normals");
            var s2w=original.transform.localToWorldMatrix;var d2w=candidate.transform.localToWorldMatrix;
            var deltaToOriginal=original.transform.worldToLocalMatrix*d2w;
            var directionToOriginal=deltaToOriginal.rotation;
            var prepared=new Vector3[dst.Length];var buckets=new Dictionary<Vector3Int,List<int>>(dst.Length);
            for(int i=0;i<dst.Length;i++){
                var p=d2w.MultiplyPoint3x4(dst[i]);Require(Finite(p),"nonfinite authored vertex");
                prepared[i]=p;var key=Cell(p);
                if(!buckets.TryGetValue(key,out var list)){list=new List<int>();buckets.Add(key,list);}list.Add(i);
            }
            var mapped=new int[src.Length];
            // Retain every compatible seam candidate for position-delta agreement checks.
            var twins=new List<int>[src.Length];
            float maxPosition=0,maxUV=0;int normalMatches=0;
            for(int i=0;i<src.Length;i++){
                var p=s2w.MultiplyPoint3x4(src[i]);Require(Finite(p),"nonfinite released vertex");
                var k=Cell(p);int best=-1;float score=float.PositiveInfinity;var matches=new List<int>();
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++){
                    if(!buckets.TryGetValue(k+new Vector3Int(x,y,z),out var list))continue;
                    foreach(int j in list){
                        float dp=(p-prepared[j]).sqrMagnitude,dt=(uv[i]-duv[j]).sqrMagnitude;
                        if(dp>PositionTolerance*PositionTolerance||dt>UVTolerance*UVTolerance)continue;
                        // Closest physical/UV match first; break coincident seam ties by base normal.
                        float dot=Vector3.Dot(sn[i].normalized,(directionToOriginal*cn[j]).normalized);
                        float rank=dp/(PositionTolerance*PositionTolerance)+dt/(UVTolerance*UVTolerance)+(1-dot)*.01f;
                        if(rank<score){best=j;score=rank;}
                    }
                }
                Require(best>=0,"cannot safely map neutral original head vertex "+i+" at "+p+" uv="+uv[i]+
                    "; the released model will remain intact");
                mapped[i]=best;
                maxPosition=Mathf.Max(maxPosition,(p-prepared[best]).magnitude);
                maxUV=Mathf.Max(maxUV,(uv[i]-duv[best]).magnitude);
                if(Vector3.Dot(sn[i].normalized,(directionToOriginal*cn[best]).normalized)>.94f)normalMatches++;
                // Only exact coincident source model corners may differ by importer seam splitting.
                // All of their shape position deltas must agree before one is assigned.
                var duplicateKey=Cell(prepared[best]);
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++){
                    if(!buckets.TryGetValue(duplicateKey+new Vector3Int(x,y,z),out var list))continue;
                    foreach(int j in list){
                        if(j==best)continue;
                        float coincidence=(prepared[j]-prepared[best]).sqrMagnitude;
                        if(coincidence<.0000000004f){matches.Add(j);continue;}
                        float dp=(p-prepared[j]).sqrMagnitude,dt=(uv[i]-duv[j]).sqrMagnitude;
                        if(dp>PositionTolerance*PositionTolerance||dt>UVTolerance*UVTolerance)continue;
                        float dot=Vector3.Dot(sn[i].normalized,(directionToOriginal*cn[j]).normalized);
                        float rank=dp/(PositionTolerance*PositionTolerance)+dt/(UVTolerance*UVTolerance)+(1-dot)*.01f;
                        Require(rank>score+.0002f,"ambiguous distinct neutral surface vertex "+i+"; no appearance asset built");
                    }
                }
                twins[i]=matches;
            }
            Debug.Log($"Looks088 neutral geometry: released={src.Length} authored={dst.Length} mapped={mapped.Length} maxPosition={maxPosition:F7}m maxUV={maxUV:F7} normalMatched={normalMatches}");
            var result=Object.Instantiate(source);result.name="Head_Mesh";
            try{
                for(int k=1;k<FaceKeys.Length;k++){
                    string key=FaceKeys[k];
                    Require(source.GetBlendShapeIndex(key)<0,"released head already has shape "+key);
                    int id=Shape(authored,key);
                    var d=new Vector3[dst.Length];var n=new Vector3[dst.Length];var t=new Vector3[dst.Length];
                    authored.GetBlendShapeFrameVertices(id,0,d,n,t);
                    var delta=new Vector3[src.Length];var normal=new Vector3[src.Length];var tangent=new Vector3[src.Length];
                    int moved=0;float max=0;
                    for(int i=0;i<src.Length;i++){
                        int j=mapped[i];
                        Require(Finite(d[j])&&Finite(n[j])&&Finite(t[j]),"nonfinite blend delta "+key);
                        var worldDelta=d2w.MultiplyVector(d[j]);
                        foreach(int twin in twins[i])
                            Require((worldDelta-d2w.MultiplyVector(d[twin])).magnitude<.00015f,
                                "coincident shape delta disagreement "+key+" original vertex "+i);
                        delta[i]=deltaToOriginal.MultiplyVector(d[j]);
                        // Retain base custom normals at importer seams that are not comparable.
                        if(Vector3.Dot(sn[i].normalized,(directionToOriginal*cn[j]).normalized)>.94f){
                            normal[i]=directionToOriginal*n[j];tangent[i]=directionToOriginal*t[j];
                        }
                        float metres=worldDelta.magnitude;
                        if(metres>.00001f)moved++;
                        max=Mathf.Max(max,metres);
                    }
                    Require(moved>500&&max>.005f&&max<.025f,"authored physical face deformation "+key+" vertices="+moved+" max="+max);
                    result.AddBlendShapeFrame(key,100,delta,normal,tangent);
                    Debug.Log($"Looks088 {key}: original mapped moved={moved} max={max:F6}m; no base geometry/rig change");
                }
                // Validate copied base geometry and every original skin binding exactly.
                Require(result.vertices.SequenceEqual(source.vertices)&&result.uv.SequenceEqual(source.uv)&&
                    result.normals.SequenceEqual(source.normals)&&result.tangents.SequenceEqual(source.tangents)&&
                    result.bindposes.SequenceEqual(source.bindposes)&&result.subMeshCount==source.subMeshCount,
                    "cloned head base vertex/UV/normal/tangent/bind data changed");
                var oldWeights=source.boneWeights;var newWeights=result.boneWeights;
                Require(oldWeights.Length==newWeights.Length&&oldWeights.Length==src.Length,"skin weight count changed");
                for(int i=0;i<oldWeights.Length;i++){
                    var a=oldWeights[i];var b=newWeights[i];
                    Require(a.boneIndex0==b.boneIndex0&&a.boneIndex1==b.boneIndex1&&a.boneIndex2==b.boneIndex2&&a.boneIndex3==b.boneIndex3&&
                        a.weight0==b.weight0&&a.weight1==b.weight1&&a.weight2==b.weight2&&a.weight3==b.weight3,
                        "original head bone weight changed at "+i);
                }
                for(int i=0;i<source.subMeshCount;i++)
                    Require(source.GetTopology(i)==result.GetTopology(i)&&source.GetIndices(i).SequenceEqual(result.GetIndices(i)),
                        "original head topology changed at slot "+i);
                return result;
            }catch{Object.DestroyImmediate(result);throw;}
        }

        static void Folder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            int slash=path.LastIndexOf('/');Require(slash>0,"invalid generated folder "+path);
            string parent=path.Substring(0,slash);Folder(parent);
            Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,path.Substring(slash+1))),"cannot create "+path);
        }
        static Texture2D ImportAtlas(string file)
        {
            string path=Maps+file;Require(File.Exists(path),"missing 2K atlas "+path);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var im=AssetImporter.GetAtPath(path) as TextureImporter;
            Require(im,"atlas importer "+path);
            im.textureType=TextureImporterType.Default;im.sRGBTexture=true;im.alphaSource=TextureImporterAlphaSource.None;
            im.maxTextureSize=2048;im.mipmapEnabled=true;im.filterMode=FilterMode.Trilinear;
            im.textureCompression=TextureImporterCompression.CompressedHQ;
            im.isReadable=false;im.SaveAndReimport();
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Require(tex&&tex.width==2048&&tex.height==2048,"actual imported atlas dimensions "+path);
            return tex;
        }
        static T Store<T>(T transient,string path) where T:Object
        {
            var previous=AssetDatabase.LoadAssetAtPath<T>(path);
            if(previous){
                EditorUtility.CopySerialized(transient,previous);
                EditorUtility.SetDirty(previous);Object.DestroyImmediate(transient);return previous;
            }
            Require(!File.Exists(path),"unexpected generated path type: "+path);
            AssetDatabase.CreateAsset(transient,path);return transient;
        }
        static Material Tone(Material source,Texture2D atlas,string name)
        {
            var material=new Material(source){name=name};
            material.SetTexture("_BaseColorMap",atlas);
            Require(HDMaterial.ValidateMaterial(material),"HDRP validates "+name);
            Require(material.GetTexture("_NormalMap")==source.GetTexture("_NormalMap")&&
                material.GetTexture("_MaskMap")==source.GetTexture("_MaskMap")&&
                Mathf.Approximately(material.GetFloat("_NormalScale"),source.GetFloat("_NormalScale")),
                "original PBR settings preserved "+name);
            return Store(material,Generated+"/"+name+".mat");
        }

        [MenuItem("Sector 17/Assets/Import verified survivor looks 088")]
        public static void Build()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode,"import outside Play Mode");
            Require(Hash(BaseModel)==BaseSha,"released 077 FBX hash changed; revalidate donor");
            Require(Hash(Candidate)==CandidateSha,"candidate FBX hash changed");
            var baseModel=AssetDatabase.LoadAssetAtPath<GameObject>(BaseModel);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(ExistingVisual);
            var releasedHead=Part(baseModel,SurvivorLooks088.HeadName);
            var oldHead=Part(prefab,SurvivorLooks088.HeadName);
            var oldBody=Part(prefab,SurvivorLooks088.BodyName);var oldArms=Part(prefab,SurvivorLooks088.ArmsName);
            Require(oldHead.sharedMesh==releasedHead.sharedMesh,"live visual uses exact released FBX head");
            var rig=prefab.GetComponentInChildren<Animator>(true);
            Require(rig&&rig.avatar&&rig.avatar.isValid&&rig.avatar.isHuman&&rig.runtimeAnimatorController,
                "released visual humanoid/animation controller exists");
            var headMaterial=Slot(oldHead,"Survivor_Head_PBR");var bodyMaterial=Slot(oldBody,"Survivor_PBR");
            Require(Slot(oldArms,"Survivor_PBR")==bodyMaterial,"shared exposed-hand/body skin material");
            GoodBase(headMaterial);GoodBase(bodyMaterial);
            ImportCandidate();
            var candidate=AssetDatabase.LoadAssetAtPath<GameObject>(Candidate);
            var candidateHead=Part(candidate,SurvivorLooks088.HeadName);
            var mapped=MapOriginalHead(releasedHead,candidateHead);
            var headMaps=new Texture2D[5];var bodyMaps=new Texture2D[5];
            try{
                for(int i=0;i<5;i++){
                    headMaps[i]=ImportAtlas($"Head_S{i}_Neutral.jpg");bodyMaps[i]=ImportAtlas($"Body_S{i}.jpg");
                }
                Require(headMaps.Distinct().Count()==5&&bodyMaps.Distinct().Count()==5,"five distinct atlas pairs");
                Folder(Generated);
                var mesh=Store(mapped,Generated+"/OriginalHead_ThreeMorphs.asset");mapped=null;
                var heads=new Material[5];var bodies=new Material[5];
                // Authored S0 has a unit color ratio but was JPEG re-encoded. Keep the
                // original material/atlas references for index zero, exactly as released.
                heads[0]=headMaterial;bodies[0]=bodyMaterial;
                for(int i=1;i<5;i++){
                    heads[i]=Tone(headMaterial,headMaps[i],"Look088_Head_S"+i);
                    bodies[i]=Tone(bodyMaterial,bodyMaps[i],"Look088_Body_S"+i);
                }
                var bank=ScriptableObject.CreateInstance<SurvivorLooks088>();
                bank.Configure(releasedHead.sharedMesh,mesh,headMaterial,bodyMaterial,heads,bodies);
                Folder("Assets/Resources/Sector17/Player");
                Store(bank,BankPath);AssetDatabase.SaveAssets();AssetDatabase.Refresh();
                Debug.Log("Looks088 imported three head morphs into exact released skin mesh; all five atlas pairs verified; index0 retains original exact atlases; index1-4 shared HDRP variants. No source FBX, prefab, controller, bone or hair replacement.");
            }finally{if(mapped)Object.DestroyImmediate(mapped);}
        }
    }
}
#endif
