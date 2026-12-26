using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEditor;
using UnityEditor.Build;
using Object=UnityEngine.Object;

namespace Sector17
{
    [Serializable] sealed class V14Plan {public V14Family[] families;public V14Job[] jobs;}
    [Serializable] sealed class V14Family {public string species,variant;public V14Level[] levels;}
    [Serializable] sealed class V14Level {public int level,triangles;public string path;public float[] dims,min,max;public float threshold;public V14Node[] nodes;public V14Mat[] materials;}
    [Serializable] sealed class V14Node {public string name;public int triangles;public V14Slot[] slots;}
    [Serializable] sealed class V14Slot {public string name;public int triangles;public bool uv0,uv1,normals;}
    [Serializable] sealed class V14Mat {public string name,materialAssetName,alphaMode,albedo,normal,mask;public float cutoff,roughness,metallic;public bool twoSided;}
    [Serializable] sealed class V14Job {public string path,role;public bool hasCutout;public float cutoff;}

    sealed class Fix14ImportSettings : AssetPostprocessor
    {
        internal const string Base="Assets/Sector17/Art/FIX14Vegetation/";
        static V14Plan cache;
        internal static V14Plan Plan() {
            if(cache!=null)return cache;
            string path=Path.GetFullPath(Base+"ImportPlan.json");
            if(!File.Exists(path))return null;
            return cache=JsonUtility.FromJson<V14Plan>(File.ReadAllText(path));
        }
        V14Job Job() {
            if(!assetPath.StartsWith(Base,StringComparison.Ordinal))return null;
            return Plan()?.jobs?.FirstOrDefault(j=>j.path==assetPath);
        }
        void OnPreprocessModel() {
            var j=Job();if(j==null||j.role!="model")return;
            Apply((ModelImporter)assetImporter);
        }
        void OnPreprocessTexture() {
            var j=Job();if(j==null||j.role=="model")return;
            Apply((TextureImporter)assetImporter,j);
        }
        internal static void Apply(ModelImporter m) {
            m.globalScale=1f;m.useFileScale=true;m.importNormals=ModelImporterNormals.Import;
            m.importTangents=ModelImporterTangents.CalculateMikk;m.generateSecondaryUV=false;
            m.isReadable=false;m.meshCompression=ModelImporterMeshCompression.Off;
            m.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            m.materialLocation=ModelImporterMaterialLocation.InPrefab;
        }
        internal static bool BarkRepeat(V14Job j)=>j!=null&&!j.hasCutout&&
            (j.path.IndexOf("BarkTile",StringComparison.OrdinalIgnoreCase)>=0||j.path.IndexOf("Birch_Bark_Fix15",StringComparison.OrdinalIgnoreCase)>=0);
        internal static void Apply(TextureImporter t,V14Job j) {
            t.textureType=j.role=="normal"?TextureImporterType.NormalMap:TextureImporterType.Default;
            t.sRGBTexture=j.role=="albedo";t.mipmapEnabled=true;t.alphaSource=TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency=j.hasCutout;t.mipMapsPreserveCoverage=j.hasCutout;
            if(j.hasCutout)t.alphaTestReferenceValue=j.cutoff;
            t.textureCompression=TextureImporterCompression.Compressed;t.maxTextureSize=4096;
            t.filterMode=FilterMode.Trilinear;t.anisoLevel=4;
            if(BarkRepeat(j))t.wrapMode=TextureWrapMode.Repeat;
            else if(j.hasCutout||j.path.IndexOf("Atlas",StringComparison.OrdinalIgnoreCase)>=0||j.path.Contains("BaseColor"))t.wrapMode=TextureWrapMode.Clamp;
        }
    }

    public static class Fix14VegetationImport
    {
        const string Base=Fix14ImportSettings.Base, Output=Base+"RuntimeBindings/";
        const string CatalogPath="Assets/Resources/Sector17/Fix14Vegetation.asset";
        static void Need(bool condition,string message){if(!condition)throw new BuildFailedException("FIX14 VEGETATION: "+message);}
        static bool Near(float got,float expected)=>Mathf.Abs(got-expected)<=Mathf.Max(.005f,Mathf.Abs(expected)*.02f);
        static void DirectoryAsset(string path){if(!Directory.Exists(path)){Directory.CreateDirectory(path);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);}}
        static Texture2D Tex(string path) {
            if(string.IsNullOrEmpty(path))return null;
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Need(t,"missing texture "+path);return t;
        }
        static Material Bind(V14Mat spec,string unique,Shader shader) {
            string path=Output+unique+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}
            m.shader=shader;m.SetColor("_BaseColor",Color.white);
            m.SetTexture("_BaseColorMap",Tex(spec.albedo));
            m.SetTexture("_NormalMap",Tex(spec.normal));m.SetFloat("_NormalScale",1f);
            m.SetTexture("_MaskMap",Tex(spec.mask));
            if(spec.name.IndexOf("Bark",StringComparison.OrdinalIgnoreCase)>=0){
                foreach(string map in new[]{"_BaseColorMap","_NormalMap","_MaskMap"}){
                    var tile=m.GetTexture(map);
                    if(tile)Need(tile.wrapModeU==TextureWrapMode.Repeat&&tile.wrapModeV==TextureWrapMode.Repeat,"bark tile must Repeat: "+unique+"/"+map);
                    m.SetTextureScale(map,Vector2.one);m.SetTextureOffset(map,Vector2.zero);
                }
            }
            m.SetFloat("_Metallic",spec.metallic);m.SetFloat("_Smoothness",1f-spec.roughness);
            m.SetFloat("_SmoothnessRemapMin",0f);m.SetFloat("_SmoothnessRemapMax",1f);
            m.SetFloat("_AORemapMin",0f);m.SetFloat("_AORemapMax",1f);
            m.SetFloat("_SurfaceType",0f);
            bool alpha=spec.alphaMode=="MASK";
            m.SetFloat("_AlphaCutoffEnable",alpha?1:0);m.SetFloat("_AlphaCutoff",alpha?spec.cutoff:.5f);
            m.SetFloat("_DoubleSidedEnable",spec.twoSided?1:0);m.SetFloat("_DoubleSidedNormalMode",1f);
            m.SetColor("_EmissiveColor",Color.black);m.SetTexture("_EmissiveColorMap",null);
            m.enableInstancing=true;
            Need(HDMaterial.ValidateMaterial(m),"invalid HDRP material "+unique);
            Need(m.IsKeywordEnabled("_ALPHATEST_ON")==alpha,"wrong alpha keyword "+unique);
            Need(m.GetTexture("_BaseColorMap")==Tex(spec.albedo)&&m.GetTexture("_NormalMap")==Tex(spec.normal)&&m.GetTexture("_MaskMap")==Tex(spec.mask),"wrong maps "+unique);
            EditorUtility.SetDirty(m);return m;
        }
        // Run in separate Editor batch before the shared candidate build; no Player build here.
        [MenuItem("Sector 17/Import FIX14 authored vegetation")]
        public static void Prepare() {
            var plan=Fix14ImportSettings.Plan();Need(plan!=null&&plan.jobs.Length==102&&plan.families.Length==12,"bad manifest");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach(var j in plan.jobs) {
                if(j.role=="model"){
                    var mi=AssetImporter.GetAtPath(j.path) as ModelImporter;Need(mi,"missing FBX importer "+j.path);
                    if(mi.globalScale!=1f||!mi.useFileScale||mi.importNormals!=ModelImporterNormals.Import||mi.importTangents!=ModelImporterTangents.CalculateMikk||mi.generateSecondaryUV||mi.isReadable){
                        Fix14ImportSettings.Apply(mi);mi.SaveAndReimport();}
                }else{
                    var ti=AssetImporter.GetAtPath(j.path) as TextureImporter;Need(ti,"missing texture importer "+j.path);
                    if(ti.textureType!=(j.role=="normal"?TextureImporterType.NormalMap:TextureImporterType.Default)||ti.sRGBTexture!=(j.role=="albedo")||!ti.mipmapEnabled||ti.alphaIsTransparency!=j.hasCutout||ti.mipMapsPreserveCoverage!=j.hasCutout||j.hasCutout&&Mathf.Abs(ti.alphaTestReferenceValue-j.cutoff)>.001f||Fix14ImportSettings.BarkRepeat(j)&&(ti.wrapModeU!=TextureWrapMode.Repeat||ti.wrapModeV!=TextureWrapMode.Repeat)){
                        Fix14ImportSettings.Apply(ti,j);ti.SaveAndReimport();}
                    var texture=Tex(j.path);Need(texture.mipmapCount>1,"no mipmaps "+j.path);
                    if(Fix14ImportSettings.BarkRepeat(j))
                        Need(texture.wrapModeU==TextureWrapMode.Repeat&&texture.wrapModeV==TextureWrapMode.Repeat,"incorrect Repeat import "+j.path);
                }
            }
            DirectoryAsset(Output);
            var shader=Shader.Find("HDRP/Lit");Need(shader,"HDRP/Lit missing");
            var records=new List<Fix14VegetationLibrary.Record>(12);
            int totalNodes=0,totalLevels=0;
            foreach(var f in plan.families){
                string family=f.species+"_"+f.variant;
                bool makePrefab=f.variant=="harvest"||f.species=="SpruceA"||f.species=="PineB"||f.species=="Birch";
                var root=new GameObject(f.variant=="harvest"?"BerryBush":f.species);
                var fruitRoot=f.variant=="harvest"?new GameObject("Fruit").transform:null;
                if(fruitRoot)fruitRoot.SetParent(root.transform,false);
                var record=new Fix14VegetationLibrary.Record{species=f.species,variant=f.variant,levels=new Fix14VegetationLibrary.Level[f.levels.Length]};
                var temporary=new List<GameObject>();var lods=new LOD[f.levels.Length];
                try {
                    foreach(var l in f.levels){
                        string prefix=family+"_LOD"+l.level+"_";
                        var mats=new Dictionary<string,Material>();
                        foreach(var m in l.materials)mats.Add(m.name,Bind(m,prefix+m.materialAssetName,shader));
                        var model=AssetDatabase.LoadAssetAtPath<GameObject>(l.path);Need(model,"missing FBX "+l.path);
                        var instance=(GameObject)PrefabUtility.InstantiatePrefab(model,root.transform);Need(instance,"could not instantiate "+l.path);
                        instance.name=model.name;PrefabUtility.UnpackPrefabInstance(instance,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);temporary.Add(instance);
                        foreach(var auto in instance.GetComponentsInChildren<LODGroup>(true))auto.enabled=false;
                        var all=instance.GetComponentsInChildren<MeshRenderer>(true);
                        var parts=new List<Fix14VegetationLibrary.Part>();var renderers=new List<Renderer>();var found=new List<MeshRenderer>();
                        Bounds bounds=default;bool gotBounds=false;int tris=0;
                        foreach(var node in l.nodes){
                            var matching=all.Where(r=>r.name==node.name).ToArray();Need(matching.Length==1,$"{family} LOD{l.level} renderer {node.name}: {matching.Length}");
                            var r=matching[0];var mf=r.GetComponent<MeshFilter>();Need(mf&&mf.sharedMesh,"missing mesh "+node.name);
                            var mesh=mf.sharedMesh;var raw=r.sharedMaterials;
                            Need(raw.Length==node.slots.Length&&mesh.subMeshCount==node.slots.Length,"slot count "+node.name);
                            Need(mesh.HasVertexAttribute(VertexAttribute.TexCoord0)&&mesh.HasVertexAttribute(VertexAttribute.Normal)&&mesh.HasVertexAttribute(VertexAttribute.Tangent)&&(!node.slots.Any(s=>s.uv1)||mesh.HasVertexAttribute(VertexAttribute.TexCoord1)),"vertex attributes "+node.name);
                            var assigned=new Material[raw.Length];int nodeTris=0;
                            for(int i=0;i<raw.Length;i++){
                                string name=raw[i]?raw[i].name:"";
                                var slot=node.slots.FirstOrDefault(x=>x.name==name);
                                Need(slot!=null&&mats.ContainsKey(name),"unknown raw material "+node.name+"/"+name);
                                int count=(int)mesh.GetIndexCount(i)/3;
                                Need(count==slot.triangles,"triangle slot mismatch "+node.name);
                                nodeTris+=count;assigned[i]=mats[name];
                            }
                            Need(nodeTris==node.triangles,"triangle renderer mismatch "+node.name);
                            tris+=nodeTris;totalNodes++;
                            r.sharedMaterials=assigned;r.allowOcclusionWhenDynamic=true;
                            r.shadowCastingMode=f.variant=="harvest"||l.level>1?ShadowCastingMode.Off:ShadowCastingMode.On;
                            if(l.level>0||f.variant=="harvest")r.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                            if(!gotBounds){bounds=r.bounds;gotBounds=true;}else bounds.Encapsulate(r.bounds);
                            parts.Add(new Fix14VegetationLibrary.Part{name=node.name,mesh=mesh,materials=assigned,local=r.localToWorldMatrix});
                            found.Add(r);renderers.Add(r);
                        }
                        Need(gotBounds&&tris==l.triangles&&Near(bounds.size.x,l.dims[0])&&Near(bounds.size.y,l.dims[1])&&Near(bounds.size.z,l.dims[2])&&Near(bounds.min.y,l.min[1]),"bounds/triangles "+family+" LOD"+l.level+" "+bounds+" tris="+tris);
                        record.levels[l.level]=new Fix14VegetationLibrary.Level{threshold=l.threshold,groundY=bounds.min.y,height=bounds.size.y,triangles=tris,parts=parts.ToArray()};
                        totalLevels++;
                        if(makePrefab){
                            // Move existing imported mesh renderer objects; no mesh baking or generation.
                            foreach(var r in found.OrderByDescending(r=>Depth(r.transform)))
                                r.transform.SetParent(fruitRoot&&r.name.Contains("_Fruit_")?fruitRoot:root.transform,true);
                            // The MeadowFine separate roots are not prefab cases; none of these prefab
                            // model roots is itself a renderer. Destroy only the temporary containers later.
                            lods[l.level]=new LOD(l.threshold,renderers.ToArray());
                        }
                    }
                    if(makePrefab){
                        foreach(var temp in temporary)if(temp&&temp.transform.parent==root.transform)Object.DestroyImmediate(temp);
                        temporary.Clear();
                        if(fruitRoot){
                            Need(fruitRoot.GetComponentsInChildren<MeshRenderer>(true).Length==3&&lods.All(l=>l.renderers.Length==2&&l.renderers.Count(r=>r.name.Contains("_Fruit_"))==1),"harvest body/fruit contract "+family);
                        }
                        var group=root.AddComponent<LODGroup>();group.fadeMode=LODFadeMode.None;group.SetLODs(lods);group.RecalculateBounds();
                        record.prefab=PrefabUtility.SaveAsPrefabAsset(root,Output+family+".prefab");
                        Need(record.prefab,"prefab save "+family);
                    }
                    records.Add(record);
                } finally {foreach(var temp in temporary)if(temp)Object.DestroyImmediate(temp);Object.DestroyImmediate(root);}
            }
            Need(totalNodes==72&&totalLevels==38,"catalog count "+totalNodes+"/"+totalLevels);
            var staged=ScriptableObject.CreateInstance<Fix14VegetationLibrary>();staged.records=records.ToArray();
            Need(staged.Complete,"incomplete catalog");
            var existing=AssetDatabase.LoadAssetAtPath<Fix14VegetationLibrary>(CatalogPath);
            if(existing){existing.records=staged.records;EditorUtility.SetDirty(existing);Object.DestroyImmediate(staged);}
            else AssetDatabase.CreateAsset(staged,CatalogPath);
            AssetDatabase.SaveAssets();
            Debug.Log("FIX15_BARK_IMPORT_OK 102 Blender files, 72 renderers, 38 levels, 12 records. Six conifer UV fixes; three Birch wood splits; explicit Repeat bark, no generated meshes.");
        }
        static int Depth(Transform t){int n=0;while(t.parent){n++;t=t.parent;}return n;}
    }
}
