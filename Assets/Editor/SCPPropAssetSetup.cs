#if UNITY_EDITOR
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

namespace Sector17
{
    /// <summary>
    /// Explicit, guarded Editor-only importer for the downloaded CC0 SCP visual analogs.
    /// No automatic import hook, no procedural render meshes, no scene edits, no gameplay logic.
    /// Geometry/texture inputs are SHA-256 locked before touching any Unity import settings.
    /// </summary>
    public static partial class SCPPropAssetSetup
    {
        const string ModelRoot="Assets/Models/SCPProps/";
        const string ManifestPath=ModelRoot+"SCPPropManifest.json";
        const string LockPath=ModelRoot+"SCPPropImportLock.json";
        const string Credits=ModelRoot+"ASSETS_CREDITS.txt";
        const string PrefabRoot="Assets/Prefabs/SCPInteractive/";
        const string ResourcesRoot="Assets/Resources/Sector17/SCPInteractive/";
        const string ResourceKey="Sector17/SCPInteractive/";
        const string Owner="Sector17SCPPropGeneratedV1";
        const string ExpectedProject="C:/Users/offic/Desktop/Sector17-Archive-0.3.0-source/Sector17-Unity";
        const string Floor="SCP_SourceFloor", Front="SCP_SourceFront", Up="SCP_SourceUp", Eye="SCP_SourceWearAnchor";
        const string ColliderChild="PhysicalCollider", VisualChild="ImportedVisual";

        struct Plan
        {
            public readonly string resource,model;
            public readonly bool wearable;
            public Plan(string key,string id,bool wear=false){resource=key;model=id;wearable=wear;}
        }

        // This is the runtime's exact Resources.Load contract; no incorrect aliases for unsourced SCPs.
        static readonly Plan[] PartA={
            new Plan("079","079_crt"),
            new Plan("035","035_mask"),
            new Plan("035_Wearable","035_mask",true),
            new Plan("500","500_bottle_real"),
            new Plan("500_Pill","500_capsule"),
            new Plan("409","409_geode")
        };

        // Explicit future opt-in set, does not get built by ConfigurePartA.
        static readonly Plan[] Additional={
            new Plan("294","294_vending"),
            new Plan("914","914_engine"),
            new Plan("914_Gears","914_gears"),
            new Plan("914_Clock","914_clock"),
            new Plan("178","goggles"),
            new Plan("1499","1499_gasmask"),
            new Plan("662","handbell"),
            new Plan("458","458_box"),
            new Plan("458_Slice","458_slice"),
            new Plan("Radio","radio"),
            new Plan("Gramophone","gramophone"),
            new Plan("500_BottleOpen","500_bottle"),
            new Plan("500_Medicine","500_medicine"),
            new Plan("409_Colored","409_crystal"),
            new Plan("895","895_coffin"),
            new Plan("012","012_parchment")
        };

#pragma warning disable 0649 // Unity JsonUtility deserializes source data fields.
        [Serializable] sealed class Slot
        {
            public string slot,originalSlot,albedo,normal,mask,emissionMap;
            public float[] color,emissionColor;
            public float smoothness,metallic,cutoff,normalStrength,emissionStrength,transmission,ior;
            public bool normalDX,alphaCutout,transparent,doubleSided;
        }
        [Serializable] sealed class SourceImage
        {
            public string path,sourceSha256;
            public int width,height;
        }
        [Serializable] sealed class MeshPart
        {
            public string name;
            public int triangles;
            public string[] materials;
            public float[] pivotUnity;
        }
        [Serializable] sealed class Model
        {
            public string id,path,provider,source,license,licensePage,wearablePath,wearableSHA256,sha256;
            public string[] sourceOrientationMarkers,wearableOrientationMarkers;
            public int sourceTriangles,triangles,wearableTriangles,native2kImageCount;
            public float[] dimensionsUnity,wearableDimensionsUnity;
            public Slot[] materials;
            public MeshPart[] meshes;
            public SourceImage[] sourceImages;
        }
        [Serializable] sealed class Manifest{public Model[] models;}
        [Serializable] sealed class LockEntry{public string path,sha256;public long bytes;}
        [Serializable] sealed class ImportLock{public int version;public LockEntry[] files;}
#pragma warning restore 0649
        [Serializable] sealed class Result
        {
            public string resource,model,source,license,prefab,resourcesPrefab,assetPath;
            public int meshes,triangles,materialSlots,native2kSourceImages,physicalColliderCount;
            public Vector3 dimensions,origin,front,up;
            public float wearableBackClearance;
            public bool wearable,validBounds,validSourceAxis,sourceHashesVerified;
        }
        [Serializable] sealed class Report
        {
            public string scope,checkedUtc;
            public bool successful;
            public Result[] results;
        }

        sealed class Data
        {
            public readonly Dictionary<string,Model> models;
            public readonly Dictionary<string,LockEntry> hashes;
            public readonly HashSet<string> verified=new HashSet<string>(StringComparer.Ordinal);
            public Data()
            {
                RequireFile(ManifestPath);RequireFile(LockPath);RequireFile(Credits);
                var l=JsonUtility.FromJson<ImportLock>(File.ReadAllText(LockPath));
                if(l==null||l.version!=1||l.files==null||l.files.Length==0)
                    throw new InvalidDataException("SCP prop SHA-256 lock is missing or incompatible.");
                hashes=l.files.ToDictionary(x=>x.path,StringComparer.Ordinal);

                Verify(ManifestPath); Verify(Credits);
                var m=JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
                if(m==null||m.models==null||m.models.Length!=21)
                    throw new InvalidDataException("Expected 21 licensed static source model families.");
                models=m.models.ToDictionary(x=>x.id,StringComparer.Ordinal);
            }
            public void Verify(string p)
            {
                if(string.IsNullOrEmpty(p)||verified.Contains(p))return;
                RequireFile(p);
                if(!hashes.TryGetValue(p,out var entry)||new FileInfo(p).Length!=entry.bytes)
                    throw new InvalidDataException("Missing SHA-locked source or wrong byte length: "+p);
                string sha;
                using(var fs=File.OpenRead(p))
                using(var h=SHA256.Create())
                    sha=BitConverter.ToString(h.ComputeHash(fs)).Replace("-","").ToLowerInvariant();
                if(!string.Equals(sha,entry.sha256,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unexpected source content; do not overwrite user's files: "+p);
                verified.Add(p);
            }
            public Model Get(Plan plan)
            {
                if(!models.TryGetValue(plan.model,out var m))
                    throw new InvalidDataException("Unknown source model: "+plan.model);
                if(m.materials==null||m.materials.Length==0||m.sourceImages==null||string.IsNullOrEmpty(m.licensePage)
                    ||!m.license.StartsWith("CC0",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Source license/material description incomplete: "+m.id);
                if(plan.wearable&&string.IsNullOrEmpty(m.wearablePath))
                    throw new InvalidDataException("A verified wearable model is required for "+m.id);
                var markers=plan.wearable?m.wearableOrientationMarkers:m.sourceOrientationMarkers;
                if(markers==null||!markers.Contains(Floor)||!markers.Contains(Front)||!markers.Contains(Up)
                    ||(plan.wearable&&!markers.Contains(Eye)))
                    throw new InvalidDataException("Source orientation metadata missing: "+m.id);
                Verify(PathFor(plan,m));foreach(var s in m.sourceImages)Verify(s.path);
                foreach(var s in m.materials)
                {
                    if(string.IsNullOrEmpty(s.slot)||s.color==null||s.color.Length!=4||s.emissionColor==null||s.emissionColor.Length!=3)
                        throw new InvalidDataException("Missing actual source material factor: "+m.id);
                    Verify(s.albedo);Verify(s.normal);Verify(s.mask);Verify(s.emissionMap);
                }
                return m;
            }
        }

        static string PathFor(Plan plan,Model m)=>plan.wearable?m.wearablePath:m.path;
        static Vector3 Dimensions(Plan p,Model m)
        {
            var a=p.wearable?m.wearableDimensionsUnity:m.dimensionsUnity;
            if(a==null||a.Length!=3||a.Any(x=>float.IsNaN(x)||float.IsInfinity(x)||x<=0||x>100))
                throw new InvalidDataException("Invalid measured source model dimensions: "+m.id);
            return new Vector3(a[0],a[1],a[2]);
        }

        static void RequireFile(string p)
        {
            if(string.IsNullOrEmpty(p)||!p.StartsWith(ModelRoot,StringComparison.Ordinal)||p.Contains("..")||!File.Exists(p)||new FileInfo(p).Length<1)
                throw new FileNotFoundException("Missing verified SCP source asset. Copy only authorized staging files first.",p);
        }

        static void Guard(bool write)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the SCP asset importer/validator outside Play Mode.");
            if(write)
            {
                var root=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).Replace('\\','/').TrimEnd('/');
                if(!string.Equals(root,ExpectedProject,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Refusing to write assets in any checkout other than the explicitly selected Sector17 project.");
            }
        }

        static void EnsureFolder(string p)
        {
            p=p.TrimEnd('/');
            if(AssetDatabase.IsValidFolder(p))return;
            int slash=p.LastIndexOf('/');
            if(slash<1)throw new IOException("Missing asset root "+p);
            EnsureFolder(p.Substring(0,slash));
            AssetDatabase.CreateFolder(p.Substring(0,slash),p.Substring(slash+1));
            if(!AssetDatabase.IsValidFolder(p))throw new IOException("Cannot create "+p);
        }

        static T Existing<T>(string p) where T:Object
        {
            var a=AssetDatabase.LoadAssetAtPath<T>(p);
            if(a&&!AssetDatabase.GetLabels(a).Contains(Owner))
                throw new InvalidOperationException("Refusing to overwrite an unrelated project asset: "+p);
            if(!a&&File.Exists(p))throw new InvalidOperationException("An unexpected asset type already exists: "+p);
            return a;
        }

        static void Own(Object a)
        {
            var tags=AssetDatabase.GetLabels(a);
            if(!tags.Contains(Owner))AssetDatabase.SetLabels(a,tags.Concat(new[]{Owner}).ToArray());
        }

        /// <summary>Manual only; exact approved Part A resources. There is intentionally no InitializeOnLoad or automatic hook.</summary>
        public static void ConfigurePartA()=>Configure(PartA,"PartA");
        /// <summary>Separate explicit later release; never called from Part A. Includes downloaded coffin/paper and original rigged MIT helper.</summary>
        public static void ConfigureAdditional(){Guard(true);var data=new Data();CheckHelperInputs(data);CheckBellAudioInputs();Configure(Additional,"Additional");ConfigureHelper(data);ConfigureBellAudio();}
        public static void ValidatePartA()=>Validate(PartA,"PartA");

        public static void ValidateAdditional(){Guard(false);var data=new Data();CheckHelperInputs(data);CheckBellAudioInputs();Validate(Additional,"Additional");ValidateHelper(data);ValidateBellAudio();}

        static void Configure(Plan[] plans,string scope)
        {
            Guard(true);
            var data=new Data();
            // The complete selected subset must verify before any Unity import or asset write.
            foreach(var p in plans){var m=data.Get(p);Dimensions(p,m);}
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolder(PrefabRoot);EnsureFolder(ResourcesRoot);
            // Never replace a manually made prefab or an unrelated Resources key.
            foreach(var p in plans)
            {
                Existing<GameObject>(PrefabRoot+p.resource+".prefab");
                Existing<GameObject>(ResourcesRoot+p.resource+".prefab");
                var m=data.Get(p);
                foreach(var s in m.materials)Existing<Material>(MaterialPath(m,s));
            }
            var shader=Shader.Find("HDRP/Lit");
            if(!shader)throw new InvalidOperationException("Required HDRP/Lit shader is missing.");
            var materialCache=new Dictionary<string,Dictionary<string,Material>>(StringComparer.Ordinal);
            foreach(var p in plans)
            {
                var m=data.Get(p);
                if(!materialCache.TryGetValue(m.id,out var mats))
                    materialCache[m.id]=mats=Materials(m,shader);
                ImportModel(PathFor(p,m),mats);
                GeneratePrefab(p,m,mats);
            }
            AssetDatabase.SaveAssets();
            Validate(plans,scope);
        }

        static string MaterialPath(Model m,Slot s)=>ModelRoot+m.id+"/Materials/"+s.slot+".mat";

        struct Role
        {
            public readonly string path;
            public readonly bool normal,linear,flip;
            public Role(string p,bool n,bool l,bool f=false){path=p;normal=n;linear=l;flip=f;}
        }

        static Dictionary<string,Material> Materials(Model m,Shader shader)
        {
            EnsureFolder(ModelRoot+m.id+"/Materials");
            var result=new Dictionary<string,Material>(StringComparer.Ordinal);
            var textures=new Dictionary<string,(Texture2D texture,Role role)>(StringComparer.Ordinal);
            Texture2D Get(Role role)
            {
                if(string.IsNullOrEmpty(role.path))return null;
                if(textures.TryGetValue(role.path,out var prior))
                {
                    if(prior.role.normal!=role.normal||prior.role.linear!=role.linear||prior.role.flip!=role.flip)
                        throw new InvalidDataException("One source texture was declared with conflicting color-space roles: "+role.path);
                    return prior.texture;
                }
                var t=ImportTexture(role,m);textures[role.path]=(t,role);return t;
            }
            foreach(var slot in m.materials)
            {
                var dest=MaterialPath(m,slot);
                var mat=Existing<Material>(dest);
                if(!mat)
                {
                    mat=new Material(shader){name=slot.slot};AssetDatabase.CreateAsset(mat,dest);Own(mat);
                }
                else mat.shader=shader;
                mat.SetTexture("_BaseColorMap",Get(new Role(slot.albedo,false,false)));
                mat.SetTexture("_NormalMap",Get(new Role(slot.normal,true,true,slot.normalDX)));
                mat.SetTexture("_MaskMap",Get(new Role(slot.mask,false,true)));
                mat.SetTexture("_EmissiveColorMap",Get(new Role(slot.emissionMap,false,false)));
                var color=new Color(slot.color[0],slot.color[1],slot.color[2],slot.color[3]);
                mat.SetColor("_BaseColor",color);
                mat.SetFloat("_NormalScale",slot.normalStrength);
                mat.SetFloat("_Metallic",slot.metallic);mat.SetFloat("_Smoothness",slot.smoothness);
                mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",1);
                mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
                mat.SetFloat("_AORemapMin",0);mat.SetFloat("_AORemapMax",1);
                mat.SetFloat("_SurfaceType",slot.transparent?1:0);mat.SetFloat("_BlendMode",0);
                mat.SetFloat("_AlphaCutoffEnable",slot.alphaCutout?1:0);mat.SetFloat("_AlphaCutoff",slot.cutoff);
                mat.SetFloat("_DoubleSidedEnable",slot.doubleSided?1:0);
                mat.SetFloat("_TransparentZWrite",0);
                // KHR_transmission is approximated by HDRP Thin refraction using the author's actual IOR.
                // Alpha blend source materials retain original alpha/tints. No invented opacity texture.
                mat.SetFloat("_RefractionModel",slot.transmission>.01f?3:0);
                mat.SetFloat("_Ior",slot.ior>1?slot.ior:1.5f);
                if(slot.transmission>.01f)mat.SetColor("_TransmittanceColor",color);
                var emissive=new Color(slot.emissionColor[0],slot.emissionColor[1],slot.emissionColor[2],1)*slot.emissionStrength;
                mat.SetFloat("_UseEmissiveIntensity",0);HDMaterial.SetEmissiveColor(mat,emissive);
                mat.enableInstancing=true;
                HDMaterial.ValidateMaterial(mat);EditorUtility.SetDirty(mat);
                result.Add(slot.slot,mat);
            }
            return result;
        }

        static Texture2D ImportTexture(Role role,Model m)
        {
            var importer=AssetImporter.GetAtPath(role.path) as TextureImporter;
            if(!importer)throw new InvalidDataException("Not a readable downloaded PBR texture: "+role.path);
            importer.textureType=role.normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            importer.sRGBTexture=!role.normal&&!role.linear;
            importer.flipGreenChannel=role.normal&&role.flip;
            importer.alphaSource=TextureImporterAlphaSource.FromInput;

            importer.mipmapEnabled=true;importer.maxTextureSize=2048;importer.anisoLevel=8;
            importer.npotScale=TextureImporterNPOTScale.None;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(role.path);
            var image=m.sourceImages.FirstOrDefault(x=>x.path==role.path);
            if(!t||t.width<1||t.height<1||(image!=null&&(t.width!=image.width||t.height!=image.height)))
                throw new InvalidDataException("Wrong imported texture dimensions: "+role.path);
            return t;
        }

        static void ImportModel(string path,Dictionary<string,Material> mats)
        {
            var im=AssetImporter.GetAtPath(path) as ModelImporter;
            if(!im)throw new InvalidDataException("No FBX importer for "+path);
            im.animationType=ModelImporterAnimationType.None;im.importAnimation=false;
            im.preserveHierarchy=true;im.optimizeGameObjects=false;im.globalScale=1f;im.useFileScale=true;
            im.importLights=false;im.importCameras=false;im.addCollider=false;
            im.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            im.importNormals=ModelImporterNormals.Import;im.importTangents=ModelImporterTangents.Import;
            // Preserve authored FBX triangle topology. Unity welding can collapse intentional source triangles.
            im.weldVertices=false;
            foreach(var pair in mats)im.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),pair.Key),pair.Value);
            im.SaveAndReimport();
        }

        static Transform Mark(GameObject art,string name)
        {
            var found=art.GetComponentsInChildren<Transform>(true).Where(x=>x.name==name).ToArray();
            if(found.Length!=1)throw new InvalidDataException("Exactly one original FBX orientation marker required: "+art.name+" / "+name);
            return found[0];
        }

        static void PlaceArt(GameObject art,Transform parent,bool wearable)
        {
            var tr=art.transform;var floor=Mark(art,Floor);var front=Mark(art,Front);var up=Mark(art,Up);
            var f=(front.position-floor.position).normalized;var u=(up.position-floor.position).normalized;
            if(f.sqrMagnitude<.9f||u.sqrMagnitude<.9f||Mathf.Abs(Vector3.Dot(f,u))>.001f)
                throw new InvalidDataException("Source coordinate axes are degenerate: "+art.name);
            var wantedFront=wearable?parent.forward:-parent.forward;
            var correctUp=Quaternion.FromToRotation(u,parent.up);
            var newFront=Vector3.ProjectOnPlane(correctUp*f,parent.up).normalized;
            var yaw=Quaternion.AngleAxis(Vector3.SignedAngle(newFront,wantedFront,parent.up),parent.up);
            tr.rotation=yaw*correctUp*tr.rotation;
            var pivot=wearable?Mark(art,Eye):floor;
            tr.position+=parent.position-pivot.position;
            VerifyAxis(art,parent,wearable);
        }

        static (Vector3 front,Vector3 up,Vector3 origin) VerifyAxis(GameObject art,Transform parent,bool wearable)
        {
            var floor=Mark(art,Floor);var f=parent.InverseTransformDirection(Mark(art,Front).position-floor.position).normalized;
            var u=parent.InverseTransformDirection(Mark(art,Up).position-floor.position).normalized;
            var origin=parent.InverseTransformPoint((wearable?Mark(art,Eye):floor).position);
            if(Vector3.Dot(f,wearable?Vector3.forward:Vector3.back)<.9995f||Vector3.Dot(u,Vector3.up)<.9995f||origin.magnitude>.0005f)
                throw new InvalidDataException("Imported prop is not canonical upright front/pivot: "+art.name);
            return(f,u,origin);
        }

        static (Bounds bounds,int meshes,int triangles,HashSet<string> slots) ReadArt(GameObject art,Transform root)
        {
            var filters=art.GetComponentsInChildren<MeshFilter>(true);
            if(filters.Length==0||art.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length!=0)
                throw new InvalidDataException("Expected the actual static downloaded mesh surfaces: "+art.name);
            var bound=new Bounds();bool first=true;int tris=0;var slots=new HashSet<string>(StringComparer.Ordinal);
            foreach(var mf in filters)
            {
                var mesh=mf.sharedMesh;var renderer=mf.GetComponent<MeshRenderer>();
                if(!mesh||!renderer||mesh.subMeshCount==0||renderer.sharedMaterials.Length!=mesh.subMeshCount)
                    throw new InvalidDataException("Missing source renderer/materials: "+mf.name);
                var min=mesh.bounds.min;var max=mesh.bounds.max;
                for(int k=0;k<8;k++)
                {
                    var q=mf.transform.TransformPoint(new Vector3((k&1)==0?min.x:max.x,(k&2)==0?min.y:max.y,(k&4)==0?min.z:max.z));
                    var p=root.InverseTransformPoint(q);
                    if(first){bound=new Bounds(p,Vector3.zero);first=false;}else bound.Encapsulate(p);
                }
                for(int j=0;j<mesh.subMeshCount;j++)
                {
                    if(mesh.GetTopology(j)!=MeshTopology.Triangles)throw new InvalidDataException("Unexpected untriangulated source mesh");
                    tris+=(int)mesh.GetIndexCount(j)/3;
                    var m=renderer.sharedMaterials[j];
                    if(!m||m.shader.name!="HDRP/Lit")throw new InvalidDataException("A source material slot was not mapped to HDRP/Lit: "+mf.name);
                    slots.Add(m.name);
                }
            }
            return(bound,filters.Length,tris,slots);
        }

        static void CheckDimensions(Bounds b,Vector3 wanted,bool wear)
        {
            for(int i=0;i<3;i++)
                if(Mathf.Abs(b.size[i]-wanted[i])>Mathf.Max(.001f,.022f*wanted[i]))
                    throw new InvalidDataException("Imported geometry units do not match Blender source measurement: "+b.size+" versus "+wanted);

            if(!wear&&(Mathf.Abs(b.min.y)>.002f||Mathf.Abs(b.center.x)>.002f||Mathf.Abs(b.center.z)>.002f))
                throw new InvalidDataException("Expected lower-center physical model pivot: "+b);
            if(wear&&(b.min.y>-.08f||b.max.y<.06f||b.min.z<-.004f||b.min.z>.014f))
                throw new InvalidDataException("Wearable geometry is not correctly placed forward from its face-eye anchor: "+b);
        }

        static void GeneratePrefab(Plan plan,Model m,Dictionary<string,Material> mats)
        {
            var canonical=PrefabRoot+plan.resource+".prefab";var runtime=ResourcesRoot+plan.resource+".prefab";
            var preview=EditorSceneManager.NewPreviewScene();
            GameObject root=null,variant=null;
            try
            {
                root=EditorUtility.CreateGameObjectWithHideFlags("SCP_"+plan.resource,HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(root,preview);root.hideFlags=HideFlags.None;
                root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(plan,m));
                if(!model)throw new FileNotFoundException("Unity failed to import downloaded geometry",PathFor(plan,m));
                var art=(GameObject)PrefabUtility.InstantiatePrefab(model,preview);
                art.transform.SetParent(root.transform,false);art.name=VisualChild;
                foreach(var r in art.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots=r.sharedMaterials;
                    for(int i=0;i<slots.Length;i++)
                    {
                        if(!slots[i]||!mats.TryGetValue(slots[i].name,out var material))
                            throw new InvalidDataException("Exact source material slot not found on "+r.name);
                        slots[i]=material;
                    }
                    r.sharedMaterials=slots;
                }
                if(art.GetComponentsInChildren<Collider>(true).Length!=0||art.GetComponentsInChildren<Rigidbody>(true).Length!=0)
                    throw new InvalidDataException("Unexpected imported collider/body; physics must be separated from art");
                PlaceArt(art,root.transform,plan.wearable);
                var v=ReadArt(art,root.transform);
                CheckDimensions(v.bounds,Dimensions(plan,m),plan.wearable);
                if(v.triangles!=(plan.wearable?m.wearableTriangles:m.triangles)||!v.slots.SetEquals(m.materials.Select(x=>x.slot)))
                    throw new InvalidDataException("Source topology/slot validation failed for "+plan.resource+": imported "+v.triangles+" triangles, expected "+(plan.wearable?m.wearableTriangles:m.triangles)+"; actual slots ["+string.Join(",",v.slots)+"] expected ["+string.Join(",",m.materials.Select(x=>x.slot))+"]");
                if(!plan.wearable)
                {
                    // Independent, precise fitted broad collider. Runtime station uses its own authored contact/interaction,
                    // and explicitly disables this collider; never put visible primitive stand-ins under ImportedVisual.
                    var physics=EditorUtility.CreateGameObjectWithHideFlags(ColliderChild,HideFlags.HideAndDontSave);
                    SceneManager.MoveGameObjectToScene(physics,preview);physics.hideFlags=HideFlags.None;
                    physics.transform.SetParent(root.transform,false);
                    var box=physics.AddComponent<BoxCollider>();box.center=v.bounds.center;box.size=v.bounds.size;
                    box.isTrigger=false;
                }
                var saved=PrefabUtility.SaveAsPrefabAsset(root,canonical);
                if(!saved)throw new IOException("Cannot save canonical prefab "+canonical);
                Own(saved);
                var existing=AssetDatabase.LoadAssetAtPath<GameObject>(runtime);
                if(!existing)
                {
                    variant=(GameObject)PrefabUtility.InstantiatePrefab(saved,preview);
                    var resource=PrefabUtility.SaveAsPrefabAsset(variant,runtime);
                    if(!resource)throw new IOException("Cannot save deterministic Resources prefab "+runtime);
                    Own(resource);
                }
                else VerifyVariant(existing,saved,runtime);
            }
            finally
            {
                if(variant)Object.DestroyImmediate(variant);
                if(root)Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        static void VerifyVariant(GameObject resource,GameObject canonical,string path)
        {
            if(!resource||!canonical||PrefabUtility.GetPrefabAssetType(resource)!=PrefabAssetType.Variant
                ||PrefabUtility.GetCorrespondingObjectFromSource(resource)!=canonical)
                throw new InvalidDataException("Resource is not the expected nested-source prefab variant: "+path);
        }

        static void EqualTexture(Material mat,string prop,string path)
        {
            var tex=mat.GetTexture(prop);
            if(string.IsNullOrEmpty(path))
            {
                // A missing author image legitimately uses the scalar PBR factor.
                if(tex&&AssetDatabase.GetAssetPath(tex).StartsWith(ModelRoot,StringComparison.Ordinal))
                    throw new InvalidDataException("Unexpected map on authored scalar slot: "+mat.name+" / "+prop);
            }
            else if(!tex||AssetDatabase.GetAssetPath(tex)!=path)
                throw new InvalidDataException("Incorrect source PBR assignment: "+mat.name+" / "+prop);
        }

        static void ValidateMaterial(Model m,Slot s)
        {
            var mat=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(m,s));
            if(!mat||!AssetDatabase.GetLabels(mat).Contains(Owner)||mat.shader.name!="HDRP/Lit")
                throw new InvalidDataException("Missing generated HDRP source material "+s.slot);
            EqualTexture(mat,"_BaseColorMap",s.albedo);EqualTexture(mat,"_NormalMap",s.normal);
            EqualTexture(mat,"_MaskMap",s.mask);EqualTexture(mat,"_EmissiveColorMap",s.emissionMap);
            if(Mathf.Abs(mat.GetFloat("_SurfaceType")-(s.transparent?1:0))>.1f||

                Mathf.Abs(mat.GetFloat("_AlphaCutoffEnable")-(s.alphaCutout?1:0))>.1f||
                Mathf.Abs(mat.GetFloat("_DoubleSidedEnable")-(s.doubleSided?1:0))>.1f)
                throw new InvalidDataException("Source opacity/double-sided mode mismatch: "+s.slot);
            var expectedColor=new Color(s.color[0],s.color[1],s.color[2],s.color[3]);
            var actualColor=mat.GetColor("_BaseColor");
            if(Mathf.Abs(mat.GetFloat("_Metallic")-s.metallic)>.001f||
                Mathf.Abs(mat.GetFloat("_Smoothness")-s.smoothness)>.001f||
                Mathf.Abs(mat.GetFloat("_NormalScale")-s.normalStrength)>.001f||
                Mathf.Abs(actualColor.r-expectedColor.r)>.001f||Mathf.Abs(actualColor.g-expectedColor.g)>.001f||
                Mathf.Abs(actualColor.b-expectedColor.b)>.001f||Mathf.Abs(actualColor.a-expectedColor.a)>.001f)
                throw new InvalidDataException("HDRP scalar/color mapping mismatch: "+s.slot);
            if(s.transmission>.01f&&(Mathf.Abs(mat.GetFloat("_RefractionModel")-3)>.1f||
                Mathf.Abs(mat.GetFloat("_Ior")-(s.ior>1?s.ior:1.5f))>.001f))
                throw new InvalidDataException("Source transmission/IOR mapping mismatch: "+s.slot);
            foreach(var role in new[]{new Role(s.albedo,false,false),new Role(s.normal,true,true,s.normalDX),new Role(s.mask,false,true),new Role(s.emissionMap,false,false)})
            {
                if(string.IsNullOrEmpty(role.path))continue;
                var ti=AssetImporter.GetAtPath(role.path) as TextureImporter;
                if(!ti||ti.sRGBTexture!=( !role.normal&&!role.linear)||
                    (role.normal&&(ti.textureType!=TextureImporterType.NormalMap||ti.flipGreenChannel!=role.flip)))
                    throw new InvalidDataException("Wrong PBR texture importer settings for "+role.path);
            }
        }

        static Result CheckResource(Plan plan,Model m)
        {
            var canonical=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot+plan.resource+".prefab");
            var resource=AssetDatabase.LoadAssetAtPath<GameObject>(ResourcesRoot+plan.resource+".prefab");
            VerifyVariant(resource,canonical,ResourcesRoot+plan.resource+".prefab");
            if(!AssetDatabase.GetLabels(canonical).Contains(Owner)||!AssetDatabase.GetLabels(resource).Contains(Owner))
                throw new InvalidDataException("Generated asset ownership label missing: "+plan.resource);
            if(Resources.Load<GameObject>(ResourceKey+plan.resource)!=resource)
                throw new InvalidDataException("Resources.Load exact runtime contract failed: "+plan.resource);
            var preview=EditorSceneManager.NewPreviewScene();GameObject go=null;
            try
            {
                go=(GameObject)PrefabUtility.InstantiatePrefab(resource,preview);
                var tr=go.transform;var art=tr.Find(VisualChild)?.gameObject;
                if(!art)throw new InvalidDataException("No actual downloaded renderer hierarchy in "+plan.resource);
                var orientation=VerifyAxis(art,tr,plan.wearable);var v=ReadArt(art,tr);
                CheckDimensions(v.bounds,Dimensions(plan,m),plan.wearable);
                var expected=plan.wearable?m.wearableTriangles:m.triangles;
                if(v.triangles!=expected||!v.slots.SetEquals(m.materials.Select(s=>s.slot))||
                    (!plan.wearable&&v.meshes!=m.meshes.Length))
                    throw new InvalidDataException("Visual source geometry/slot count mismatch "+plan.resource);
                if(art.GetComponentsInChildren<Collider>(true).Length!=0||go.GetComponentsInChildren<Rigidbody>(true).Length!=0)
                    throw new InvalidDataException("Renderable hierarchy contains active physics or rigidbody.");
                var cols=go.GetComponentsInChildren<Collider>(true);
                if(plan.wearable&&cols.Length!=0)throw new InvalidDataException("Wearable mask must be visual-only.");
                if(!plan.wearable)
                {
                    if(cols.Length!=1||!(cols[0] is BoxCollider box)||box.transform.parent!=tr||
                        box.name!=ColliderChild||box.isTrigger||Vector3.Distance(box.center,v.bounds.center)>.0005f||
                        Vector3.Distance(box.size,v.bounds.size)>.0005f)
                        throw new InvalidDataException("Missing independent fitted source bounds collider: "+plan.resource);
                }
                foreach(var s in m.materials)ValidateMaterial(m,s);
                return new Result{resource=ResourceKey+plan.resource,model=m.id,source=m.source,license=m.license,
                    prefab=PrefabRoot+plan.resource+".prefab",resourcesPrefab=ResourcesRoot+plan.resource+".prefab",
                    assetPath=PathFor(plan,m),meshes=v.meshes,triangles=v.triangles,materialSlots=v.slots.Count,
                    native2kSourceImages=m.native2kImageCount,physicalColliderCount=cols.Length,dimensions=v.bounds.size,
                    origin=orientation.origin,front=orientation.front,up=orientation.up,wearable=plan.wearable,
                    wearableBackClearance=plan.wearable?v.bounds.min.z:0,validBounds=true,validSourceAxis=true,sourceHashesVerified=true};
            }
            finally
            {
                if(go)Object.DestroyImmediate(go);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        static void Validate(Plan[] plans,string scope)
        {
            Guard(false);var data=new Data();var results=new List<Result>();
            foreach(var p in plans){var m=data.Get(p);results.Add(CheckResource(p,m));}
            var report=new Report{scope=scope,checkedUtc=DateTime.UtcNow.ToString("o"),successful=true,results=results.ToArray()};
            var qa="Logs/SCP049/InteractiveStage/PropsImporter";Directory.CreateDirectory(qa);
            File.WriteAllText(qa+"/Unity-"+scope+"-validation.json",JsonUtility.ToJson(report,true));
            Debug.Log("[SCPPropAssetSetup] "+scope+" validated "+results.Count+" actual licensed prefab resources; "+
                results.Sum(x=>x.triangles)+" source triangles, "+results.Sum(x=>x.materialSlots)+
                " mapped HDRP material slots, source hashes and orientation/collider separation verified.");
        }
    }

    /// <summary>Read-only independent entrypoints for explicit MCP/reflection QA after approved import.</summary>
    public static partial class SCPPropAssetSetupCheck
    {
        public static void RunPartA()=>SCPPropAssetSetup.ValidatePartA();
        public static void RunAdditional()=>SCPPropAssetSetup.ValidateAdditional();
    }
}
#endif

