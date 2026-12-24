using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Sector17.EditorTools
{
    /// <summary>Imports the four measured Blender buildings. Never replaces existing Expedition
    /// hierarchy, collision geometry or coordinates. New prefabs are static, standalone geometry;
    /// their imported root TRS is authoritative. A renderer-only copy is appropriate for a
    /// separately surveyed existing building, never as an automatic whole-shell replacement.</summary>
    public static class RustArchitectureSetup
    {
        const string Models="Assets/Models/ArchitectureRust";
        const string Maps="Assets/Textures/ArchitectureRust";
        const string Mats="Assets/Materials/ArchitectureRust";
        const string Palette="Assets/Resources/Sector17/RustArchitecture";
        const string Prefabs="Assets/Prefabs/Buildings_Rust";
        const string OverridePath="Assets/Resources/Sector17/RadtownMaterialOverrides.asset";
        const string ManifestPath=Models+"/manifest.json";
        static readonly string[] Sets={"CorrugatedRust","WeatheredPlanks","CrackedConcrete","DampConcreteMoss","RustSteel","OldBrick"};
        static readonly string[] Names={"rt_raidbase_2floor","rt_warehouse_tower","rt_wood_shack","rt_roadside_checkpoint"};
        static readonly int[] Counts={53216,76496,29260,13844}, Probes={14,13,4,5};
        static readonly string[] Parts={"_Shell","_Roof","_Steelwork","_Details"};
        [Serializable] sealed class Manifest { public Shell[] shells; }
        [Serializable] sealed class Shell
        {
            public string name;public int triangles;public float[] footprint_m,geometry_bounds_min,geometry_bounds_max;
            public Opening[] openings;public Part[] parts;public FileRecord fbx;
        }
        [Serializable] sealed class FileRecord { public string file,sha256;public long bytes; }
        [Serializable] sealed class Part {public string mesh,uv;public int triangles,vertices,degenerate_faces;public string[] material_slots;}
        [Serializable] sealed class Opening {public float width,bottom,top,thickness;public float[] wall_center,direction;}
        [Serializable] sealed class Result
        {
            public string name,prefab,importRootEuler,importRootScale;
            public int triangles,renderMeshes,materialSlots,meshColliders,clearOpenings,expectedOpenings;
            public float[] boundsMin,boundsMax;public int doorBodySamples,clearBodySamples;
        }
        [Serializable] sealed class Report { public Result[] shells;public int triangles,openings;public string orientation,scope; }
        sealed class Geo
        {
            public Vector3[] vertices;
            public readonly List<int[]> tris=new List<int[]>();
        }
        static void Need(bool condition,string message)
        { if(!condition)throw new InvalidDataException("RustArchitecture: "+message); }
        static void Folder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            Folder(Path.GetDirectoryName(path).Replace('\\','/'));
            Need(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\','/'),Path.GetFileName(path))),"create folder "+path);
        }
        static string Hash(string path)
        { using(var stream=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant(); }
        static string Slot(string set)=>"MAT_AR57_"+set;
        static string Map(string set,string suffix)=>Maps+"/"+set+"/"+set+"_"+suffix+".png";
        static float Tile(string set)=>set=="DampConcreteMoss"?3f:2f;
        static float[] V(Vector3 p)=>new[]{p.x,p.y,p.z};
        static Vector3 From(float[] p,int sx,int sz)=>new Vector3(sx*p[0],p[2],sz*p[1]);
        static Manifest ReadManifest()
        {
            Need(File.Exists(ManifestPath),"missing source manifest");
            var m=JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            Need(m!=null&&m.shells!=null&&m.shells.Length==4,"exactly four source shells");
            for(int i=0;i<Names.Length;i++){
                var s=m.shells.SingleOrDefault(x=>x!=null&&x.name==Names[i]);
                Need(s!=null&&s.triangles==Counts[i]&&s.openings.Length==Probes[i]&&s.parts.Length==4,"source manifest "+Names[i]);
                string path=Models+"/"+s.fbx.file;
                Need(File.Exists(path)&&new FileInfo(path).Length==s.fbx.bytes&&Hash(path)==s.fbx.sha256,"source FBX size/SHA "+path);
                Need(s.parts.All(p=>p.degenerate_faces==0&&p.uv=="SurfaceUV"),"source UV/topology "+s.name);
            }
            return m;
        }
        static Texture2D ImportMap(string path,bool srgb,bool normal,bool packed)
        {
            var i=AssetImporter.GetAtPath(path) as TextureImporter;
            Need(i!=null,"missing real texture "+path);
            var expected=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            var alpha=packed?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
            var format=normal?TextureImporterFormat.BC5:TextureImporterFormat.BC7;
            var plat=i.GetPlatformTextureSettings("Standalone");
            bool change=i.textureType!=expected||i.sRGBTexture!=srgb||i.alphaSource!=alpha||
                i.alphaIsTransparency||!i.mipmapEnabled||i.wrapMode!=TextureWrapMode.Repeat||
                i.anisoLevel!=8||i.filterMode!=FilterMode.Trilinear||i.npotScale!=TextureImporterNPOTScale.None||
                i.maxTextureSize!=2048||!plat.overridden||plat.maxTextureSize!=2048||plat.format!=format||
                i.isReadable||i.textureCompression!=TextureImporterCompression.CompressedHQ||
                (normal&&(i.convertToNormalmap||!i.flipGreenChannel));
            if(change){
                i.textureType=expected;i.sRGBTexture=srgb;i.alphaSource=alpha;i.alphaIsTransparency=false;
                i.mipmapEnabled=true;i.wrapMode=TextureWrapMode.Repeat;i.anisoLevel=8;i.filterMode=FilterMode.Trilinear;
                i.npotScale=TextureImporterNPOTScale.None;i.maxTextureSize=2048;i.isReadable=false;
                i.textureCompression=TextureImporterCompression.CompressedHQ;
                if(normal){i.convertToNormalmap=false;i.flipGreenChannel=true;}
                plat.overridden=true;plat.maxTextureSize=2048;plat.format=format;plat.compressionQuality=100;
                i.SetPlatformTextureSettings(plat);i.SaveAndReimport();
            }
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Need(tex&&tex.width==2048&&tex.height==2048,"import 2K map "+path);
            return tex;
        }
        static void F(Material m,string name,float value){if(m.HasProperty(name))m.SetFloat(name,value);}
        static Material BuildMaterial(string set,Texture2D color,Texture2D normal,Texture2D mask,bool procedural)
        {
            string path=(procedural?Palette:Mats)+"/"+(procedural?set:Slot(set))+".mat";
            var lit=Shader.Find("HDRP/Lit");Need(lit&&lit.isSupported,"HDRP/Lit");
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(lit);AssetDatabase.CreateAsset(m,path);}
            m.shader=lit;m.name=procedural?"RustArchitecture | "+set:Slot(set);
            m.SetColor("_BaseColor",Color.white);
            foreach(var pair in new[]{("_BaseColorMap",color),("_NormalMap",normal),("_MaskMap",mask)})
            {m.SetTexture(pair.Item1,pair.Item2);m.SetTextureScale(pair.Item1,Vector2.one);m.SetTextureOffset(pair.Item1,Vector2.zero);}
            F(m,"_NormalMapSpace",0); F(m,"_NormalScale",1f);
            F(m,"_UVBase",procedural?5:0);F(m,"_TexWorldScale",procedural?1f/Tile(set):1f);F(m,"_ObjectSpaceUVMapping",0);
            if(m.HasProperty("_UVMappingMask"))m.SetVector("_UVMappingMask",procedural?Vector4.zero:new Vector4(1,0,0,0));
            F(m,"_SurfaceType",0); F(m,"_MaterialID",1);F(m,"_DoubleSidedEnable",0);F(m,"_AlphaCutoffEnable",0);
            F(m,"_Metallic",0);F(m,"_MetallicRemapMin",0);F(m,"_MetallicRemapMax",1);
            F(m,"_Smoothness",.27f);F(m,"_SmoothnessRemapMin",0);F(m,"_SmoothnessRemapMax",1);
            F(m,"_AORemapMin",0);F(m,"_AORemapMax",1);F(m,"_ReceivesSSR",1);
            m.enableInstancing=true;m.renderQueue=-1;
            Need(HDMaterial.ValidateMaterial(m),"HDRP validates "+path);
            Need(m.IsKeywordEnabled("_NORMALMAP")&&m.IsKeywordEnabled("_MASKMAP"),"native normal+mask keywords "+path);
            if(procedural)Need(m.IsKeywordEnabled("_MAPPING_TRIPLANAR"),"metre triplanar "+path);
            EditorUtility.SetDirty(m);return m;
        }
        static void ConfigureModel(Shell s,Dictionary<string,Material> materials)
        {
            string path=Models+"/"+s.fbx.file;var i=AssetImporter.GetAtPath(path) as ModelImporter;
            Need(i!=null,"missing model importer "+path);
            // Do not alter bakeAxisConversion/preserveHierarchy: the exported FBX axis/root is authoritative.
            i.globalScale=1f;i.useFileScale=true;i.importNormals=ModelImporterNormals.Import;
            i.importTangents=ModelImporterTangents.CalculateMikk;i.isReadable=true;i.addCollider=false;
            i.importCameras=false;i.importLights=false;i.importAnimation=false;
            i.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            foreach(string slot in s.parts.SelectMany(p=>p.material_slots).Distinct())
            {
                Need(materials.TryGetValue(slot,out var mat),"unknown source slot "+slot);
                i.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),slot),mat);
            }
            i.SaveAndReimport();
        }
        static Bounds Expected(Shell s,int sx,int sz)
        {
            Vector3 a=From(s.geometry_bounds_min,sx,sz),b=From(s.geometry_bounds_max,sx,sz);
            var bound=new Bounds();bound.SetMinMax(Vector3.Min(a,b),Vector3.Max(a,b));return bound;
        }
        static bool EqualBounds(Bounds a,Bounds b,float epsilon=.055f)
            =>Vector3.Distance(a.min,b.min)<epsilon&&Vector3.Distance(a.max,b.max)<epsilon;
        // Two-sided triangle segment intersection (no collider backface/cooking artefacts).
        // Each stored collider refers to these exact imported mesh triangles.
        static bool SegmentHits(Vector3 origin,Vector3 direction,float length,List<Geo> geometry)
        {
            const float eps=1e-6f;
            foreach(var geo in geometry)foreach(var idx in geo.tris)
                for(int i=0;i<idx.Length;i+=3)
                {
                    Vector3 a=geo.vertices[idx[i]],e1=geo.vertices[idx[i+1]]-a,e2=geo.vertices[idx[i+2]]-a;
                    Vector3 h=Vector3.Cross(direction,e2);float det=Vector3.Dot(e1,h);
                    if(Mathf.Abs(det)<eps)continue;
                    float inv=1f/det;Vector3 v=origin-a;float u=Vector3.Dot(v,h)*inv;
                    if(u<0||u>1)continue;
                    Vector3 q=Vector3.Cross(v,e1);float w=Vector3.Dot(direction,q)*inv;
                    if(w<0||u+w>1)continue;
                    float t=Vector3.Dot(e2,q)*inv;if(t>=0&&t<=length)return true;
                }
            return false;
        }
        static bool Clear(Opening o,int sx,int sz,List<Geo> geometry,float side=0,float height=float.NaN)
        {
            var n=new Vector3(sx*o.direction[0],0,sz*o.direction[1]).normalized;
            var tangent=Vector3.Cross(Vector3.up,n);
            var c=new Vector3(sx*o.wall_center[0],float.IsNaN(height)?(o.bottom+o.top)*.5f:height,sz*o.wall_center[1])+side*tangent;
            return !SegmentHits(c-n*(o.thickness*.5f+.15f),n,o.thickness+.30f,geometry);
        }
        static Result Inspect(GameObject wrapper,Shell s,out List<Geo> geometry,out Bounds bounds,bool addColliders)
        {
            var mfs=wrapper.GetComponentsInChildren<MeshFilter>(true);
            Need(mfs.Length==4,"4 imported render mesh batches "+s.name);
            geometry=new List<Geo>(4);bounds=new Bounds();bool initial=true;int count=0,slots=0,colliders=0;
            foreach(var mf in mfs)
            {
                var m=mf.sharedMesh; var r=mf.GetComponent<MeshRenderer>();
                Need(m&&r,"actual imported mesh and renderer "+mf.name);
                var part=s.parts.SingleOrDefault(p=>p.mesh==mf.name||p.mesh==m.name||mf.name.EndsWith(p.mesh,StringComparison.Ordinal));
                if(part==null)part=s.parts.SingleOrDefault(p=>Parts.Any(suffix=>p.mesh.EndsWith(suffix,StringComparison.Ordinal)&&mf.name.EndsWith(suffix,StringComparison.Ordinal)));
                Need(part!=null,"known source part "+mf.name+" / "+m.name);
                Need(m.isReadable&&m.uv.Length==m.vertexCount&&m.normals.Length==m.vertexCount&&m.tangents.Length==m.vertexCount,
                     "imported UV0/normal/Mikk tangent arrays "+part.mesh);
                var tangents=m.tangents;
                Need(tangents.All(t=>float.IsFinite(t.x)&&float.IsFinite(t.y)&&float.IsFinite(t.z)&&float.IsFinite(t.w)),
                     "finite Mikk tangents "+part.mesh);
                var source=r.sharedMaterials;
                Need(source.Length==m.subMeshCount&&source.All(x=>x&&x.shader.name=="HDRP/Lit"),"native material assignment "+part.mesh);
                Need(source.Select(x=>x.name).ToHashSet().SetEquals(part.material_slots),"unchanged source slots "+part.mesh);
                slots+=source.Length;
                var geo=new Geo{vertices=m.vertices};
                var local=wrapper.transform.worldToLocalMatrix*mf.transform.localToWorldMatrix;
                for(int i=0;i<geo.vertices.Length;i++){
                    var v=local.MultiplyPoint3x4(geo.vertices[i]);geo.vertices[i]=v;
                    if(initial){bounds=new Bounds(v,Vector3.zero);initial=false;}else bounds.Encapsulate(v);
                }
                int triangles=0;
                for(int i=0;i<m.subMeshCount;i++){
                    Need(m.GetTopology(i)==MeshTopology.Triangles,"triangle topology "+part.mesh);
                    var indices=m.GetIndices(i);triangles+=indices.Length/3;geo.tris.Add(indices);
                }
                Need(triangles==part.triangles,"exact triangulated count "+part.mesh+" "+triangles+" expected "+part.triangles);
                geometry.Add(geo);count+=triangles;
                if(addColliders){
                    var c=mf.GetComponent<MeshCollider>();
                    if(!c)c=mf.gameObject.AddComponent<MeshCollider>();
                    Need(c,"explicitly attached static mesh collider "+mf.name);
                    c.convex=false;c.isTrigger=false;c.sharedMesh=m;
                    // Fixed standalone model only. Keep the world obstacle layer used by existing structures.
                    mf.gameObject.layer=8;
                    r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;
                    r.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Static;
                }
                var existing=mf.GetComponent<MeshCollider>();
                if(existing&&existing.enabled&&!existing.convex&&!existing.isTrigger&&existing.sharedMesh==m)colliders++;
            }
            Need(count==s.triangles&&colliders==4,"exact render/physical mesh identity "+s.name);
            Need(wrapper.GetComponentsInChildren<Rigidbody>(true).Length==0&&wrapper.GetComponentsInChildren<Collider>(true).Length==4,
                 "static opaque shell only; no Rigidbody/bounding box over apertures "+s.name);
            var model=wrapper.transform.GetChild(0);
            return new Result{name=s.name,prefab=Prefabs+"/"+s.name+".prefab",triangles=count,renderMeshes=mfs.Length,
                materialSlots=slots,meshColliders=colliders,expectedOpenings=s.openings.Length,boundsMin=V(bounds.min),boundsMax=V(bounds.max),
                importRootEuler=model.localEulerAngles.ToString("F4"),importRootScale=model.localScale.ToString("F4")};
        }
        static void VerifyAllOpenings(Manifest manifest,Dictionary<string,List<Geo>> geometry,Dictionary<string,Bounds> bounds,Report report,Dictionary<string,Result> results)
        {
            // Derive only the source coordinate convention, never rotate/rescale the imported model.
            // A *single* handedness mapping must agree with every FBX bound and every source opening.
            var accepted=new List<(int sx,int sz)>();
            foreach(int sx in new[]{1,-1})foreach(int sz in new[]{1,-1})
            {
                bool ok=true;
                foreach(var s in manifest.shells)
                {
                    if(!EqualBounds(bounds[s.name],Expected(s,sx,sz))){ok=false;break;}
                    if(s.openings.Any(o=>!Clear(o,sx,sz,geometry[s.name]))){ok=false;break;}
                }
                if(ok)accepted.Add((sx,sz));
            }
            Need(accepted.Count==1,"unique shared FBX axis matching source bounds and all 36 opening rays, found "+accepted.Count);
            var axis=accepted[0];report.orientation=$"Blender source X -> Unity {axis.sx:+#;-#}X; source Y -> {axis.sz:+#;-#}Z; source Z -> +Y; imported TRS untouched";
            foreach(var shell in manifest.shells)
            {
                var r=results[shell.name];
                var geo=geometry[shell.name];
                foreach(var o in shell.openings)
                {
                    if(Clear(o,axis.sx,axis.sz,geo))r.clearOpenings++;
                    // Extra body-grid samples for full-height ground-level doors; counted separately
                    // from the original point probes. These are geometry rays, not a Unity character test.
                    if(o.bottom<=.08f&&o.top>=1.9f&&o.width>=.85f)
                        foreach(float x in new[]{-.27f,0,.27f})foreach(float y in new[]{.42f,1.0f,1.55f})
                        {r.doorBodySamples++;if(Clear(o,axis.sx,axis.sz,geo,x,y))r.clearBodySamples++;}
                }
                Need(r.clearOpenings==r.expectedOpenings,"all source openings remain clear "+shell.name);
                report.openings+=r.clearOpenings;report.triangles+=r.triangles;
                Debug.Log($"RUST_ARCHITECTURE_SHELL {r.name} {r.triangles} tris, {r.renderMeshes} meshes, {r.meshColliders} static colliders, {r.clearOpenings}/{r.expectedOpenings} clear center openings, body rays {r.clearBodySamples}/{r.doorBodySamples}, root euler={r.importRootEuler}, scale={r.importRootScale}");
            }
            Need(report.openings==36&&report.triangles==172816,"aggregate counts");
        }
        static void BindRadtown(Dictionary<string,Material> procedural)
        {
            var o=AssetDatabase.LoadAssetAtPath<RadtownMaterialOverrides>(OverridePath);
            if(!o){o=ScriptableObject.CreateInstance<RadtownMaterialOverrides>();AssetDatabase.CreateAsset(o,OverridePath);}
            // Do not overwrite any user-supplied override or the existing transparent glass path.
            if(!o.dirtyConcrete||AssetDatabase.GetAssetPath(o.dirtyConcrete).StartsWith(Palette+"/"))o.dirtyConcrete=procedural["CrackedConcrete"];
            if(!o.oxidizedSteel||AssetDatabase.GetAssetPath(o.oxidizedSteel).StartsWith(Palette+"/"))o.oxidizedSteel=procedural["RustSteel"];
            if(!o.timber||AssetDatabase.GetAssetPath(o.timber).StartsWith(Palette+"/"))o.timber=procedural["WeatheredPlanks"];
            EditorUtility.SetDirty(o);
        }
        [MenuItem("Tools/Sector 17/Rust Architecture/Import 4 licensed standalone shells")]
        public static void Build()
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode,"exit Play Mode");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var manifest=ReadManifest();
            Folder(Mats);Folder(Palette);Folder(Prefabs);
            var modelMaterials=new Dictionary<string,Material>();var procedural=new Dictionary<string,Material>();
            foreach(string set in Sets)
            {
                var color=ImportMap(Map(set,"BaseColor"),true,false,false);
                var mask=ImportMap(Map(set,"Mask"),false,false,true);
                var normal=ImportMap(Map(set,"NormalDX"),false,true,false);
                modelMaterials[Slot(set)]=BuildMaterial(set,color,normal,mask,false);
                procedural[set]=BuildMaterial(set,color,normal,mask,true);
            }
            foreach(var s in manifest.shells)ConfigureModel(s,modelMaterials);
            var preview=EditorSceneManager.NewPreviewScene();
            var roots=new Dictionary<string,GameObject>();
            var geos=new Dictionary<string,List<Geo>>();
            var bounds=new Dictionary<string,Bounds>();
            var results=new Dictionary<string,Result>();
            var report=new Report{scope="Four static standalone prefabs only. Exact mesh aperture rays, not character/navmesh QA. Existing scene geometry and physics unchanged."};
            try
            {
                foreach(var s in manifest.shells)
                {
                    var model=AssetDatabase.LoadAssetAtPath<GameObject>(Models+"/"+s.fbx.file);
                    Need(model,"model asset "+s.name);
                    var wrapper=new GameObject(s.name);SceneManager.MoveGameObjectToScene(wrapper,preview);
                    roots.Add(s.name,wrapper);
                    var instance=(GameObject)PrefabUtility.InstantiatePrefab(model,preview);
                    Need(instance,"instantiated imported model "+s.name);
                    var pos=instance.transform.localPosition;var rot=instance.transform.localRotation;var scale=instance.transform.localScale;
                    instance.transform.SetParent(wrapper.transform,false);
                    Need(instance.transform.localPosition==pos&&instance.transform.localRotation==rot&&instance.transform.localScale==scale,"imported TRS preserved "+s.name);
                    results[s.name]=Inspect(wrapper,s,out var geo,out var b,true);geos[s.name]=geo;bounds[s.name]=b;
                }
                VerifyAllOpenings(manifest,geos,bounds,report,results);
                // All four must validate before writing any prefab.
                foreach(var s in manifest.shells)
                {
                    var prefab=PrefabUtility.SaveAsPrefabAsset(roots[s.name],results[s.name].prefab);
                    Need(prefab,"write prefab "+s.name);
                }
                BindRadtown(procedural);
                report.shells=Names.Select(n=>results[n]).ToArray();
                string log="Logs/ArchitectureRust/Integration/UnityImportReport.json";
                Directory.CreateDirectory(Path.GetDirectoryName(log));File.WriteAllText(log,JsonUtility.ToJson(report,true));
                AssetDatabase.SaveAssets();AssetDatabase.Refresh();
                Debug.Log("RUST_ARCHITECTURE_IMPORT_PASS: 4 static prefabs, 6 UV0/6 native triplanar shared materials, 172816 triangles, 36/36 openings. "+report.orientation);
            }
            finally{EditorSceneManager.ClosePreviewScene(preview);}
        }
    }
}
