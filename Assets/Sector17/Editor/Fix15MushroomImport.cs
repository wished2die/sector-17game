using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace Sector17
{
    // Imports independently authored Blender MCP meshes and texture bytes. No geometry/texture creation.
    public static class Fix15MushroomImport
    {
        const string Art="Assets/Sector17/Art/FIX15/Mushrooms/";
        const string ResourcesFolder="Assets/Resources/Sector17/FIX15";
        const string Stem="S17_MushroomsAtlas_";
        static readonly string[] Variants={"Cluster","Raw","Cooked"};
        static readonly Vector3[] Dimensions={new Vector3(.12955f,.11249f,.11627f),new Vector3(.08603f,.10855f,.07997f),new Vector3(.07512f,.08050f,.06764f)};
        static readonly int[] Triangles={2856,1632,1632};
        static void Need(bool condition,string why){if(!condition)throw new InvalidOperationException("FIX15 mushroom import: "+why);}
        static Texture2D ImportMap(string suffix,bool normal=false,bool srgb=false){
            string p=Art+"Textures/"+Stem+suffix+".png";
            Need(File.Exists(p),"missing "+p);AssetDatabase.ImportAsset(p,ImportAssetOptions.ForceSynchronousImport);
            var t=AssetImporter.GetAtPath(p) as TextureImporter;Need(t!=null,"texture importer "+p);
            t.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;t.sRGBTexture=srgb;
            t.mipmapEnabled=true;t.alphaSource=TextureImporterAlphaSource.FromInput;t.alphaIsTransparency=false;
            t.textureCompression=TextureImporterCompression.Compressed;t.maxTextureSize=512;t.filterMode=FilterMode.Trilinear;t.anisoLevel=2;
            t.SaveAndReimport();var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            Need(tex&&tex.width==512&&tex.height==512&&tex.mipmapCount>1,"wrong map dimensions/mips "+p);
            if(suffix=="mask")Need(t.DoesSourceTextureHaveAlpha(),"mask RGBA alpha lost");
            Need(!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(p)),"missing texture meta GUID "+p);return tex;
        }
        [MenuItem("Sector 17/FIX15/Import Mushrooms")]
        public static void Build(){
            var albedo=ImportMap("albedo",false,true);var normal=ImportMap("normal",true);var mask=ImportMap("mask");
            ImportMap("roughness"); // preserved raw authored auxiliary map, not used twice in HDRP.
            string matPath=Art+"MAT_S17_Mushrooms.mat";
            var shader=Shader.Find("HDRP/Lit");Need(shader,"HDRP/Lit is unavailable");
            var material=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!material){material=new Material(shader){name="MAT_S17_Mushrooms"};AssetDatabase.CreateAsset(material,matPath);}else material.shader=shader;
            material.SetColor("_BaseColor",Color.white);material.SetTexture("_BaseColorMap",albedo);
            material.SetTexture("_NormalMap",normal);material.SetFloat("_NormalScale",1f);material.SetTexture("_MaskMap",mask);
            material.SetFloat("_Metallic",0f);material.SetFloat("_Smoothness",1f);material.SetFloat("_SmoothnessRemapMin",0f);material.SetFloat("_SmoothnessRemapMax",1f);
            material.SetFloat("_AORemapMin",0f);material.SetFloat("_AORemapMax",1f);material.SetFloat("_SurfaceType",0f);material.SetFloat("_AlphaCutoffEnable",0f);
            material.SetFloat("_DoubleSidedEnable",0f);material.SetColor("_EmissiveColor",Color.black);material.SetTexture("_EmissiveColorMap",null);material.enableInstancing=true;
            Need(HDMaterial.ValidateMaterial(material),"invalid HDRP Lit material");Need(!material.IsKeywordEnabled("_ALPHATEST_ON"),"unexpected mushroom cutout");
            Need(material.GetTexture("_BaseColorMap")==albedo&&material.GetTexture("_NormalMap")==normal&&material.GetTexture("_MaskMap")==mask,"wrong texture references");
            EditorUtility.SetDirty(material);
            Directory.CreateDirectory(ResourcesFolder);AssetDatabase.Refresh();
            for(int i=0;i<Variants.Length;i++){
                string role=Variants[i], modelPath=Art+"Models/S17_Mushroom"+role+".fbx";
                Need(File.Exists(modelPath),"missing "+modelPath);AssetDatabase.ImportAsset(modelPath,ImportAssetOptions.ForceSynchronousImport);
                var importer=AssetImporter.GetAtPath(modelPath) as ModelImporter;Need(importer!=null,"model importer "+role);
                importer.globalScale=1f;importer.useFileScale=true;importer.bakeAxisConversion=true;importer.importNormals=ModelImporterNormals.Import;
                importer.importTangents=ModelImporterTangents.CalculateMikk;importer.importAnimation=false;importer.isReadable=true;
                importer.addCollider=false;importer.meshCompression=ModelImporterMeshCompression.Off;
                importer.materialImportMode=ModelImporterMaterialImportMode.None;importer.SaveAndReimport();
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);Need(prefab,"missing FBX model "+role);
                var go=PrefabUtility.InstantiatePrefab(prefab) as GameObject;Need(go,"instantiation "+role);
                var root=new GameObject("Mushroom"+role);
                try{
                    PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                    // Keep the FBX transform: some importers represent their axis conversion on the model root.
                    go.transform.SetParent(root.transform,false);
                    var renderers=go.GetComponentsInChildren<MeshRenderer>(true);Need(renderers.Length>0,"no renderers "+role);
                    int count=0;Bounds b=renderers[0].bounds;
                    foreach(var mr in renderers){
                        var filter=mr.GetComponent<MeshFilter>();Need(filter&&filter.sharedMesh,"no mesh "+role);
                        var mesh=filter.sharedMesh;Need(mesh.subMeshCount==1&&mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0),"mesh slots/UV "+role);
                        Need(AssetDatabase.GetAssetPath(mesh)==modelPath,"non-Blender mesh "+role);
                        count+=(int)mesh.GetIndexCount(0)/3;mr.sharedMaterials=new[]{material};b.Encapsulate(mr.bounds);
                    }
                    Need(count==Triangles[i],"triangle mismatch "+role+" "+count);
                    Need((b.size-Dimensions[i]).magnitude<.003f&&Mathf.Abs(b.min.y)<.003f,"bad dimensions or ground pivot "+role+" "+b);
                    Need(go.GetComponentsInChildren<Collider>(true).Length==0,"unexpected visual collider "+role);
                    string output=ResourcesFolder+"/Mushroom"+role+".prefab";
                    var saved=PrefabUtility.SaveAsPrefabAsset(root,output);Need(saved,"failed prefab save "+role);
                    Need(!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(output))&&!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(modelPath)),"missing meta GUID "+role);
                    foreach(var mr in saved.GetComponentsInChildren<MeshRenderer>(true))Need(mr.sharedMaterial==material,"prefab wrong material "+role);
                    Debug.Log($"FIX15_MUSHROOM role={role} triangles={count} bounds={b} fbxGuid={AssetDatabase.AssetPathToGUID(modelPath)} prefabGuid={AssetDatabase.AssetPathToGUID(output)} materialGuid={AssetDatabase.AssetPathToGUID(matPath)}");
                } finally {Object.DestroyImmediate(root);if(go)Object.DestroyImmediate(go);}
            }
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();Debug.Log("FIX15_MUSHROOM_IMPORT PASS (3/3 prefab meshes and HDRP assignments)");
        }
    }
}
