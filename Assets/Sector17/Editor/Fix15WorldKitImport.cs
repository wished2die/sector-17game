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
    [Serializable] sealed class W15Plan {public W15Material[] materials;public W15Asset[] assets;}
    [Serializable] sealed class W15Material {public string name,albedo,normal,mask,roughness;}
    [Serializable] sealed class W15Asset {public string id,revision;public W15Variant[] variants;public float[] thresholds;public bool cave;public W15Box[] boxes;public W15Point[] pathPoints;}
    [Serializable] sealed class W15Variant {public int level,triangles;public string path;public float[] min,max;public W15Node[] nodes;}
    [Serializable] sealed class W15Node {public string name;public int triangles;public W15Slot[] slots;}
    [Serializable] sealed class W15Slot {public string name;public int triangles;}
    [Serializable] sealed class W15Box {public float[] center,size;}
    [Serializable] sealed class W15Point {public float[] position;}

    // Imports only Blender-authored bytes and references, never synthesizes meshes or textures.
    public static class Fix15WorldKitImport
    {
        const string Art="Assets/Sector17/Art/FIX15/WorldKit/", Bindings=Art+"Bindings/";
        const string ResourcesFolder="Assets/Resources/Sector17/FIX15/WorldKit/";
        static void Need(bool condition,string detail){if(!condition)throw new BuildFailedException("FIX15 WORLDKIT: "+detail);}
        static void Dir(string path){if(!Directory.Exists(path)){Directory.CreateDirectory(path);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);}}
        static Vector3 Map(float[] a,int sx,int sz)=>new Vector3(a[0]*sx,a[2],a[1]*sz);
        static Vector3 Size(float[] a)=>new Vector3(a[0],a[2],a[1]);
        static Vector3 Abs(Vector3 v)=>new Vector3(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z));
        static bool Near(float a,float b)=>Mathf.Abs(a-b)<=Mathf.Max(.035f,Mathf.Abs(b)*.02f);
        static bool Near(Vector3 a,Vector3 b)=>Near(a.x,b.x)&&Near(a.y,b.y)&&Near(a.z,b.z);

        static Texture2D ImportMap(string path,string role)
        {
            var ti=AssetImporter.GetAtPath(path) as TextureImporter;
            Need(ti,"missing texture importer "+path);
            var expected=role=="normal"?TextureImporterType.NormalMap:TextureImporterType.Default;
            bool srgb=role=="albedo";
            if(ti.textureType!=expected||ti.sRGBTexture!=srgb||!ti.mipmapEnabled||
                ti.wrapModeU!=TextureWrapMode.Repeat||ti.wrapModeV!=TextureWrapMode.Repeat||
                ti.alphaIsTransparency||ti.alphaSource!=TextureImporterAlphaSource.FromInput){
                ti.textureType=expected;ti.sRGBTexture=srgb;ti.mipmapEnabled=true;
                ti.alphaSource=TextureImporterAlphaSource.FromInput;ti.alphaIsTransparency=false;
                ti.wrapMode=TextureWrapMode.Repeat;ti.filterMode=FilterMode.Trilinear;ti.anisoLevel=4;
                ti.textureCompression=TextureImporterCompression.Compressed;ti.SaveAndReimport();
            }
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Need(tex&&tex.mipmapCount>1&&tex.wrapModeU==TextureWrapMode.Repeat&&tex.wrapModeV==TextureWrapMode.Repeat,"bad map import "+path);
            if(role=="mask")Need(ti.DoesSourceTextureHaveAlpha(),"HDRP mask alpha lost "+path);
            return tex;
        }
        static Material Bind(W15Material s,Shader shader)
        {
            Texture2D albedo=ImportMap(s.albedo,"albedo"),normal=ImportMap(s.normal,"normal"),mask=ImportMap(s.mask,"mask");
            ImportMap(s.roughness,"roughness");
            string path=Bindings+s.name+".mat";
            Material m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}
            m.shader=shader;m.SetColor("_BaseColor",Color.white);m.SetTexture("_BaseColorMap",albedo);
            m.SetTexture("_NormalMap",normal);m.SetTexture("_MaskMap",mask);m.SetFloat("_NormalScale",1);
            m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",.5f);m.SetFloat("_SmoothnessRemapMin",0);m.SetFloat("_SmoothnessRemapMax",1);
            m.SetFloat("_AORemapMin",0);m.SetFloat("_AORemapMax",1);
            m.SetFloat("_SurfaceType",0);m.SetFloat("_AlphaCutoffEnable",0);m.SetFloat("_DoubleSidedEnable",0);
            m.SetColor("_EmissiveColor",Color.black);m.enableInstancing=true;
            foreach(string k in new[]{"_BaseColorMap","_NormalMap","_MaskMap"}){m.SetTextureScale(k,Vector2.one);m.SetTextureOffset(k,Vector2.zero);}
            Need(HDMaterial.ValidateMaterial(m)&&!m.IsKeywordEnabled("_ALPHATEST_ON"),"material validation "+s.name);
            Need(m.GetTexture("_BaseColorMap")==albedo&&m.GetTexture("_NormalMap")==normal&&m.GetTexture("_MaskMap")==mask,"map binding mismatch "+s.name);
            EditorUtility.SetDirty(m);return m;
        }
        static GameObject ImportModel(W15Variant v,bool readable)
        {
            var mi=AssetImporter.GetAtPath(v.path) as ModelImporter;Need(mi,"missing FBX importer "+v.path);
            bool updated=mi.globalScale!=1||!mi.useFileScale||mi.importNormals!=ModelImporterNormals.Import||
                mi.importTangents!=ModelImporterTangents.CalculateMikk||mi.generateSecondaryUV||mi.isReadable!=readable||
                mi.materialImportMode!=ModelImporterMaterialImportMode.ImportStandard||
                mi.materialLocation!=ModelImporterMaterialLocation.InPrefab;
            if(updated){
                mi.globalScale=1;mi.useFileScale=true;mi.importNormals=ModelImporterNormals.Import;
                mi.importTangents=ModelImporterTangents.CalculateMikk;mi.generateSecondaryUV=false;
                mi.isReadable=readable;mi.meshCompression=ModelImporterMeshCompression.Off;
                mi.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
                mi.materialLocation=ModelImporterMaterialLocation.InPrefab;mi.SaveAndReimport();
            }
            var obj=AssetDatabase.LoadAssetAtPath<GameObject>(v.path);Need(obj,"cannot load FBX "+v.path);return obj;
        }
        static GameObject Instance(GameObject obj,Transform parent)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(obj,parent);
            Need(go,"FBX instantiate "+obj.name);
            PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            foreach(var l in go.GetComponentsInChildren<LODGroup>(true))l.enabled=false;
            return go;
        }
        // Derive signed ground-plane axes from native imported positions for asymmetric buildings.
        static float Coverage(Vector3[] points,W15Box[] boxes,int sx,int sz)
        {
            if(points.Length==0||boxes.Length==0)return 0;
            var centers=boxes.Select(b=>Map(b.center,sx,sz)).ToArray();
            var halves=boxes.Select(b=>Size(b.size)*.5f).ToArray();
            int hits=0;
            foreach(var p in points)for(int j=0;j<centers.Length;j++){
                var q=Abs(p-centers[j])-halves[j];float max=Mathf.Max(q.x,Mathf.Max(q.y,q.z));
                var outside=Vector3.Max(q,Vector3.zero);float distance=max>0?outside.magnitude:-max;
                if(distance<=.065f){hits++;break;}
            }
            return hits/(float)points.Length;
        }
        static Vector3[] Points(GameObject model)
        {
            var temp=new GameObject("FIX15 axis check");
            try{
                var go=Instance(model,temp.transform);var points=new List<Vector3>();
                foreach(var f in go.GetComponentsInChildren<MeshFilter>(true)){
                    Need(f.sharedMesh&&f.sharedMesh.isReadable,"axis probe native mesh not readable");
                    foreach(var vertex in f.sharedMesh.vertices)points.Add(temp.transform.InverseTransformPoint(f.transform.TransformPoint(vertex)));
                }
                return points.ToArray();
            }finally{Object.DestroyImmediate(temp);}
        }
        static Vector2Int DeriveAxes(W15Asset[] assets)
        {
            var candidates=new[]{new Vector2Int(1,1),new Vector2Int(-1,1),new Vector2Int(1,-1),new Vector2Int(-1,-1)};
            var scores=new float[candidates.Length];int checkedAssets=0;
            foreach(var a in assets.Where(a=>a.pathPoints!=null&&a.pathPoints.Length>0)){
                var points=Points(ImportModel(a.variants[0],true));
                Need(points.Length>0,"empty native axis points "+a.id);checkedAssets++;
                for(int i=0;i<candidates.Length;i++)scores[i]+=Coverage(points,a.boxes,candidates[i].x,candidates[i].y);
            }
            Need(checkedAssets==3,"three asymmetric access buildings required");
            var order=Enumerable.Range(0,scores.Length).OrderByDescending(i=>scores[i]).ToArray();
            int best=order[0];
            Debug.Log("FIX15_WORLDKIT_AXES "+string.Join(" ",order.Select(i=>candidates[i]+"="+(scores[i]/checkedAssets).ToString("F4"))));
            Need(scores[best]/checkedAssets>.30f && (scores[best]-scores[order[1]])/checkedAssets>.008f,
                "native horizontal axis mapping ambiguous or collider coverage too low; stop rather than guess");
            return candidates[best];
        }
        static Renderer[] BindVariant(W15Variant v,GameObject instance,Dictionary<string,Material> materials,Vector2Int axes)
        {
            var found=new List<Renderer>();Bounds bounds=default;int total=0;
            var renderers=instance.GetComponentsInChildren<MeshRenderer>(true);
            foreach(var node in v.nodes){
                var match=renderers.Where(r=>r.name==node.name).ToArray();
                // Unity may fold a single mesh into its FBX file root (renaming the GameObject).
                // Its verified source path + unique renderer + exact channels, material triangle counts
                // and aggregate native bounds below are still mandatory; never guess multi-node matches.
                if(match.Length==0)match=renderers.Where(r=>{
                    var f=r.GetComponent<MeshFilter>();return f&&f.sharedMesh&&f.sharedMesh.name==node.name;
                }).ToArray();
                if(match.Length==0&&renderers.Length==1&&v.nodes.Length==1){
                    var only=renderers[0];var f=only.GetComponent<MeshFilter>();
                    Debug.Log("FIX15_WORLDKIT_SINGLE_ROOT "+v.path+" node="+node.name+" nativeRenderer="+only.name+" nativeMesh="+(f&&f.sharedMesh?f.sharedMesh.name:"missing"));
                    match=new[]{only};
                }
                Need(match.Length==1&& !found.Contains(match[0]),v.path+" renderer "+node.name+" candidates="+string.Join(",",renderers.Select(r=>r.name)));
                var r=match[0];var mf=r.GetComponent<MeshFilter>();Need(mf&&mf.sharedMesh,"no mesh "+node.name);
                var mesh=mf.sharedMesh;var raw=r.sharedMaterials;
                Need(mesh.HasVertexAttribute(VertexAttribute.TexCoord0)&&mesh.HasVertexAttribute(VertexAttribute.Normal)&&mesh.HasVertexAttribute(VertexAttribute.Tangent),"missing imported vertex channels "+node.name);
                Need(raw.Length>=mesh.subMeshCount,"missing native material slots "+node.name);
                var actual=new Dictionary<string,int>();
                var assigned=new Material[mesh.subMeshCount];
                for(int j=0;j<mesh.subMeshCount;j++){
                    string name=raw[j]?raw[j].name:"";Need(materials.TryGetValue(name,out var mat),"unknown native material "+node.name+"/"+name);
                    int n=(int)mesh.GetIndexCount(j)/3;
                    actual[name]=(actual.TryGetValue(name,out int before)?before:0)+n;assigned[j]=mat;total+=n;
                }
                foreach(var s in node.slots){
                    int n=actual.TryGetValue(s.name,out int foundCount)?foundCount:0;
                    Need(n==s.triangles,"triangle/material mismatch "+node.name+"/"+s.name+" expected "+s.triangles+" got "+n);
                }
                Need(actual.Keys.All(k=>node.slots.Any(s=>s.name==k)),"extra native material "+node.name);
                r.sharedMaterials=assigned;r.allowOcclusionWhenDynamic=true;
                if(v.level>0){r.shadowCastingMode=ShadowCastingMode.Off;r.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;}
                if(found.Count==0)bounds=r.bounds;else bounds.Encapsulate(r.bounds);
                found.Add(r);
            }
            Vector3 a=Map(v.min,axes.x,axes.y),b=Map(v.max,axes.x,axes.y);
            Need(total==v.triangles&&found.Count==renderers.Length&&Near(bounds.min,Vector3.Min(a,b))&&Near(bounds.max,Vector3.Max(a,b)),
                "native triangle/renderer/bounds mismatch "+v.path+" actual "+bounds);
            return found.ToArray();
        }
        static void Compound(GameObject root,W15Asset asset,Vector2Int axes)
        {
            Need(asset.boxes!=null&&asset.boxes.Length>0,"missing authored compound boxes "+asset.id);
            var collisionRoot=new GameObject("Collision | authored static boxes");collisionRoot.transform.SetParent(root.transform,false);
            collisionRoot.layer=8;
            foreach(var b in asset.boxes){
                Vector3 size=Size(b.size);Need(size.x>0&&size.y>0&&size.z>0,"invalid box "+asset.id);
                var box=collisionRoot.AddComponent<BoxCollider>();box.center=Map(b.center,axes.x,axes.y);box.size=size;
            }
        }
        static void Cave(GameObject root,Renderer[] low,W15Asset asset)
        {
            foreach(var renderer in low){
                var mf=renderer.GetComponent<MeshFilter>();
                var collider=renderer.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh=mf.sharedMesh;collider.convex=false;renderer.gameObject.layer=8;
                Need(collider.sharedMesh&&!collider.convex&&!collider.isTrigger,"native nonconvex cave collider "+asset.id);
            }
        }
        static bool ClearCapsule(GameObject root,Vector3 foot,float step)
        {
            const float radius=.32f,height=1.76f;
            Vector3 low=foot+Vector3.up*(radius+step+.02f),high=foot+Vector3.up*(height-radius);
            return !Physics.OverlapCapsule(low,high,radius,1<<8,QueryTriggerInteraction.Ignore)
                .Any(c=>c&&c.transform.IsChildOf(root.transform));
        }
        static void Clearance(GameObject root,W15Asset asset,Vector2Int axes)
        {
            Physics.SyncTransforms();
            int checkedPoints=0;
            if(asset.pathPoints!=null)foreach(var p in asset.pathPoints){
                var foot=Map(p.position,axes.x,axes.y);
                Need(ClearCapsule(root,foot,.30f),"actual compound capsule obstructed "+asset.id+" at "+foot);
                checkedPoints++;
            }
            if(asset.cave){
                // Centerline clearance against actual imported non-convex collider; terrain hole still needs gameplay test.
                for(int i=0;i<=10;i++){
                    var foot=new Vector3(0,.13f,Mathf.Lerp(-2.35f,2.35f,i/10f));
                    Need(ClearCapsule(root,foot,.04f),"native cave corridor obstructed "+asset.id+" "+foot);
                    var hits=Physics.RaycastAll(foot+Vector3.up*.45f,Vector3.down,.75f,1<<8,QueryTriggerInteraction.Ignore);
                    Need(hits.Any(h=>h.collider&&h.collider.transform.IsChildOf(root.transform)),"native cave floor support absent "+asset.id+" "+foot);
                    checkedPoints++;
                }
            }
            Debug.Log("FIX15_WORLDKIT_CLEARANCE "+asset.id+" points="+checkedPoints+" colliderCount="+root.GetComponentsInChildren<Collider>().Length);
        }
        [MenuItem("Sector 17/FIX15/Import verified WorldKit")]
        public static void Prepare()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var plan=JsonUtility.FromJson<W15Plan>(File.ReadAllText(Art+"WorldKitImportPlan.json"));
            Need(plan!=null&&plan.assets.Length==8&&plan.materials.Length==7,"wrong verified import plan");
            Dir(Bindings);Dir(ResourcesFolder);
            var shader=Shader.Find("HDRP/Lit");Need(shader&&shader.isSupported,"HDRP/Lit unavailable");
            var mats=plan.materials.ToDictionary(x=>x.name,x=>Bind(x,shader));
            var axes=DeriveAxes(plan.assets);
            int models=0;
            foreach(var a in plan.assets){
                Need(a.variants.Length==2&&a.thresholds.Length==2,"two authored LODs required "+a.id);
                var root=new GameObject(a.id);
                try{
                    var lod=new LOD[2];Renderer[] low=null;
                    foreach(var v in a.variants.OrderBy(v=>v.level)){
                        // Readable geometry is needed only for a native cave LOD1 collider; static world models remain non-readable.
                        var model=ImportModel(v,a.cave&&v.level==1);
                        var child=Instance(model,root.transform);
                        var rs=BindVariant(v,child,mats,axes);lod[v.level]=new LOD(v.level==0?a.thresholds[0]:a.thresholds[1],rs);if(v.level==1)low=rs;models++;
                    }
                    var group=root.AddComponent<LODGroup>();group.fadeMode=LODFadeMode.None;group.SetLODs(lod);group.RecalculateBounds();
                    if(a.cave)Cave(root,low,a);else Compound(root,a,axes);
                    Clearance(root,a,axes);
                    string path=ResourcesFolder+a.id+".prefab";var saved=PrefabUtility.SaveAsPrefabAsset(root,path);
                    Need(saved&&saved.GetComponent<LODGroup>()&&saved.GetComponentsInChildren<Collider>(true).Length>0,"prefab save "+a.id);
                    Debug.Log("FIX15_WORLDKIT_PREFAB "+a.id+" revision="+a.revision+" path="+path+" LODs=2");
                }finally{Object.DestroyImmediate(root);}
            }
            Need(models==16,"wrong authored FBX count");
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Debug.Log("FIX15_WORLDKIT_IMPORT PASS 8 prefabs, 16 FBX, 7 PBR materials");
        }
    }
}
