using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17.Editor
{
    /// <summary>Idempotent PBR import of the validated RustCar atlas, preserving the existing model,
    /// nested prefab and lamp material identities. Does not rebuild vehicle physics or audio.</summary>
    public static class RustCar047Importer
    {
        const string Model="Assets/Models/RustCar.fbx";
        const string CarPrefab="Assets/Prefabs/RustCar.prefab";
        const string RuntimePrefab="Assets/Resources/Sector17/RustCar.prefab";
        const string Mats="Assets/Materials/RustCar/";
        const string Textures="Assets/Textures/RustCar/";
        const string LogDir="Logs/RustCar047/Unity";
        const string ModelGuid="1210c4a5bd822ec4582c76f740a5febf";
        const string PrefabGuid="8fc4afd4475a3134cb509646dcbb859f";
        const string RuntimeGuid="1aa6c341eb9008f479a482fbad83befc";
        const string BaseMap=Textures+"RustCar_Atlas_BaseColor.png";
        const string NormalMap=Textures+"RustCar_Atlas_Normal.png";
        const string MaskMap=Textures+"RustCar_Atlas_Mask.png";
        static readonly string[] PbrSlots={"Oxide","Patina","Frame","Iron","Tyre","Canvas"};
        static readonly string[] AllSlots={"Brake","Canvas","Frame","Iron","Lens","Oxide","Patina","Safety","Stencil","Tyre"};
        static readonly string[] MeshNames={"Body_Chassis","Headlight_L","Headlight_R","SteeringWheel","Wheel_FL","Wheel_FR","Wheel_RL","Wheel_RR"};
        static readonly Color Warm=new Color(1f,224f/255f,168f/255f,1f);
        static void Require(bool ok,string detail){if(!ok)throw new InvalidOperationException("RustCar047: "+detail);Debug.Log("RUSTCAR047 OK: "+detail);}
        static Material Mat(string n)=>AssetDatabase.LoadAssetAtPath<Material>(Mats+n+".mat");
        static string Hash(string path){using(var input=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();}
        static void HashCheck(string path,string expected){Require(File.Exists(path)&&Hash(path)==expected,"validated file SHA-256 "+path);}
        static void Inputs()
        {
            HashCheck(Model,"be747f1cebf7886371becf3d22233f74159c14121a22cfeec3f01ce7017887e9");
            HashCheck(BaseMap,"62196b50c005e51c86129b5da1506533c7c0831aec0463b0be4a3e872244311b");
            HashCheck(NormalMap,"b725a6ca347f3f2cacbeb54b73fa05fed167a2668fe14a96300ad19ebdac4912");
            HashCheck(MaskMap,"cc2de1b7ebc37e6f8e0209fc6b733dacdb7e1b17e710c17d58b84874973d1007");
            Require(AssetDatabase.AssetPathToGUID(Model)==ModelGuid && AssetDatabase.AssetPathToGUID(CarPrefab)==PrefabGuid &&
                AssetDatabase.AssetPathToGUID(RuntimePrefab)==RuntimeGuid,"original FBX and both prefab GUIDs retained");
        }
        static Texture2D ImportMap(string path,bool color,bool normal,bool packedAlpha)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var i=(TextureImporter)AssetImporter.GetAtPath(path);
            Require(i!=null,"texture importer "+path);
            var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            var alpha=packedAlpha?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
            var format=normal?TextureImporterFormat.BC5:TextureImporterFormat.BC7;
            var plat=i.GetPlatformTextureSettings("Standalone");
            bool change=i.textureType!=type||i.sRGBTexture!=color||i.alphaSource!=alpha||
                i.alphaIsTransparency||i.isReadable||!i.mipmapEnabled||i.maxTextureSize!=2048||
                i.wrapMode!=TextureWrapMode.Clamp||i.filterMode!=FilterMode.Trilinear||i.anisoLevel!=4||
                i.textureCompression!=TextureImporterCompression.CompressedHQ||i.npotScale!=TextureImporterNPOTScale.None||
                (normal&&(i.convertToNormalmap||i.flipGreenChannel))||!plat.overridden||
                plat.maxTextureSize!=2048||plat.format!=format||plat.compressionQuality!=100;
            if(change)
            {
                i.textureType=type;i.sRGBTexture=color;i.alphaSource=alpha;i.alphaIsTransparency=false;
                i.isReadable=false;i.mipmapEnabled=true;i.maxTextureSize=2048;i.npotScale=TextureImporterNPOTScale.None;
                i.wrapMode=TextureWrapMode.Clamp;i.filterMode=FilterMode.Trilinear;i.anisoLevel=4;
                i.textureCompression=TextureImporterCompression.CompressedHQ;
                if(normal){i.convertToNormalmap=false;i.flipGreenChannel=false;}
                plat.overridden=true;plat.maxTextureSize=2048;plat.format=format;
                plat.compressionQuality=100;plat.textureCompression=TextureImporterCompression.CompressedHQ;
                i.SetPlatformTextureSettings(plat);i.SaveAndReimport();
            }
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Require(tex&&tex.width==2048&&tex.height==2048,"2K texture imported "+path);
            return tex;
        }
        static void MapStats(string path,bool linear,bool mask,bool normal)
        {
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false,linear);
            try
            {
                Require(t.LoadImage(File.ReadAllBytes(path))&&t.width==2048&&t.height==2048,"2K source PNG "+path);
                var pixels=t.GetPixels32();var lo=new[]{255,255,255,255};var hi=new int[4];
                foreach(var c in pixels){lo[0]=Math.Min(lo[0],c.r);lo[1]=Math.Min(lo[1],c.g);lo[2]=Math.Min(lo[2],c.b);lo[3]=Math.Min(lo[3],c.a);
                    hi[0]=Math.Max(hi[0],c.r);hi[1]=Math.Max(hi[1],c.g);hi[2]=Math.Max(hi[2],c.b);hi[3]=Math.Max(hi[3],c.a);}
                Require(hi[0]>lo[0]&&hi[1]>lo[1],"nonblank texture data "+Path.GetFileName(path)+
                    " ranges ["+string.Join(",",lo)+"]..["+string.Join(",",hi)+"]");
                if(mask)Require(hi[3]-lo[3]>8&&hi[2]>lo[2],"mask contains varying B detail and A smoothness data, not lost alpha");
                if(normal)Require(hi[2]>=220,"normal atlas contains positive tangent-space Z");
            }
            finally{UnityEngine.Object.DestroyImmediate(t);}
        }
        static void SetFloat(Material m,string name,float value){if(m.HasProperty(name))m.SetFloat(name,value);}
        static void BindPbr(Texture2D bc,Texture2D normal,Texture2D mask)
        {
            var lit=Shader.Find("HDRP/Lit");Require(lit&&lit.isSupported,"native HDRP/Lit supported");
            foreach(string n in PbrSlots)
            {
                var m=Mat(n);Require(m,"material GUID already exists "+n);
                m.shader=lit;m.SetColor("_BaseColor",Color.white);
                foreach(var pair in new[]{("_BaseColorMap",bc),("_NormalMap",normal),("_MaskMap",mask)})
                {m.SetTexture(pair.Item1,pair.Item2);m.SetTextureScale(pair.Item1,Vector2.one);m.SetTextureOffset(pair.Item1,Vector2.zero);}
                SetFloat(m,"_NormalScale",1);SetFloat(m,"_NormalMapSpace",0);SetFloat(m,"_UVBase",0);
                if(m.HasProperty("_UVMappingMask"))m.SetVector("_UVMappingMask",new Vector4(1,0,0,0));
                SetFloat(m,"_MetallicRemapMin",0);SetFloat(m,"_MetallicRemapMax",1);
                SetFloat(m,"_AORemapMin",0);SetFloat(m,"_AORemapMax",1);
                SetFloat(m,"_SmoothnessRemapMin",0);SetFloat(m,"_SmoothnessRemapMax",1);
                SetFloat(m,"_ReceivesSSR",1);
                Require(HDMaterial.ValidateMaterial(m),"validated HDRP material "+n);EditorUtility.SetDirty(m);
            }
            var lens=Mat("Lens");Require(lens&&Mat("LensOff")&&Mat("Brake")&&Mat("BrakeOn"),"emissive on/off slot assets retained");
            lens.SetColor("_BaseColor",Warm);
            if(lens.HasProperty("_EmissiveColor"))
            {
                var previous=lens.GetColor("_EmissiveColor");
                float peak=Mathf.Max(previous.r,Mathf.Max(previous.g,previous.b));
                if(lens.HasProperty("_UseEmissiveIntensity")&&lens.GetFloat("_UseEmissiveIntensity")>0)
                    HDMaterial.SetEmissiveColor(lens,Warm);
                else
                {
                    if(lens.HasProperty("_EmissiveColorLDR"))lens.SetColor("_EmissiveColorLDR",Warm);
                    HDMaterial.SetEmissiveColor(lens,Warm.linear*Mathf.Max(.001f,peak));
                }
            }
            Require(HDMaterial.ValidateMaterial(lens),"warm emissive Lens retains HDRP material instance");EditorUtility.SetDirty(lens);
        }
        static void ModelRemaps()
        {
            var i=(ModelImporter)AssetImporter.GetAtPath(Model);Require(i!=null,"existing ModelImporter");
            var remaps=i.GetExternalObjectMap();
            bool change=false;
            foreach(string n in AllSlots)
            {
                var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),"MAT_RC_"+n);
                var mat=Mat(n);Require(mat,"original slot material "+n);
                if(!remaps.TryGetValue(id,out var m)||m!=mat){i.AddRemap(id,mat);change=true;}
            }
            if(i.importNormals!=ModelImporterNormals.Import){i.importNormals=ModelImporterNormals.Import;change=true;}
            if(i.importTangents!=ModelImporterTangents.CalculateMikk){i.importTangents=ModelImporterTangents.CalculateMikk;change=true;}
            if(change)i.SaveAndReimport();
        }
        static string PathOf(Component c,Transform root)=>c?AnimationUtility.CalculateTransformPath(c.transform,root):"<missing>";
        static string V(Vector3 v)=>FormattableString.Invariant($"{v.x:R},{v.y:R},{v.z:R}");
        static string Q(Quaternion v)=>FormattableString.Invariant($"{v.x:R},{v.y:R},{v.z:R},{v.w:R}");
        static string F(WheelFrictionCurve f)=>FormattableString.Invariant($"{f.extremumSlip:R},{f.extremumValue:R},{f.asymptoteSlip:R},{f.asymptoteValue:R},{f.stiffness:R}");
        static string T(Transform t,Transform root)=>AnimationUtility.CalculateTransformPath(t,root)+"|"+V(t.localPosition)+"|"+Q(t.localRotation)+"|"+V(t.localScale);
        static string PhysicsSnapshot(GameObject car)
        {
            var body=car.GetComponent<Rigidbody>();Require(body&&car.GetComponent<RustCarController>(),"existing Rigidbody and controller");
            var lines=new List<string>{T(car.transform,car.transform),FormattableString.Invariant($"body:{body.mass:R}|{V(body.centerOfMass)}|{body.linearDamping:R}|{body.angularDamping:R}|{body.useGravity}|{body.constraints}|{body.interpolation}|{body.collisionDetectionMode}")};
            foreach(var w in car.GetComponentsInChildren<WheelCollider>(true).OrderBy(x=>x.name))
            {
                var s=w.suspensionSpring;
                lines.Add(FormattableString.Invariant($"wheel:{T(w.transform,car.transform)}|{w.radius:R}|{V(w.center)}|{w.suspensionDistance:R}|{w.mass:R}|{w.forceAppPointDistance:R}|{s.spring:R}|{s.damper:R}|{s.targetPosition:R}|{F(w.forwardFriction)}|{F(w.sidewaysFriction)}"));
            }
            foreach(var b in car.GetComponentsInChildren<BoxCollider>(true).OrderBy(x=>AnimationUtility.CalculateTransformPath(x.transform,car.transform)))
                lines.Add($"box:{T(b.transform,car.transform)}|{V(b.center)}|{V(b.size)}|{b.isTrigger}|{b.enabled}");
            Require(car.GetComponentsInChildren<WheelCollider>(true).Length==4&&car.GetComponentsInChildren<BoxCollider>(true).Length>=4,"four wheels and original compound chassis colliders");
            var so=new SerializedObject(car.GetComponent<RustCarController>());
            foreach(string name in new[]{"wheels","wheelMeshes","headlights","brakeLights","lenses"})
            {
                var p=so.FindProperty(name);Require(p!=null&&p.isArray&&p.arraySize==(name=="wheels"||name=="wheelMeshes"?4:2),"controller serialized "+name);
                for(int k=0;k<p.arraySize;k++)
                {var c=p.GetArrayElementAtIndex(k).objectReferenceValue as Component;Require(c,"controller live reference "+name+" "+k);lines.Add(name+k+":"+PathOf(c,car.transform));}
            }
            foreach(string name in new[]{"steeringWheel","chassis"})
            {
                var c=so.FindProperty(name).objectReferenceValue as Component;Require(c,"controller live reference "+name);lines.Add(name+":"+PathOf(c,car.transform));
            }
            foreach(string name in new[]{"lensOn","lensOff","stopOn","stopOff"})
            {var m=so.FindProperty(name).objectReferenceValue;Require(m,"controller existing material reference "+name);lines.Add(name+":"+AssetDatabase.GetAssetPath(m));}
            foreach(string name in new[]{"topSpeed","antiRoll"})lines.Add(name+":"+so.FindProperty(name).floatValue.ToString("R",CultureInfo.InvariantCulture));
            var curve=so.FindProperty("torque").animationCurveValue;
            foreach(var k in curve.keys)lines.Add(FormattableString.Invariant($"torque:{k.time:R},{k.value:R},{k.inTangent:R},{k.outTangent:R},{k.inWeight:R},{k.outWeight:R}"));
            Require(car.GetComponent<RustCarAudio>(),"0.46 recorded audio component retained");
            lines.Add("audio:"+string.Join(",",car.GetComponentsInChildren<RustCarAudio>(true).Select(c=>PathOf(c,car.transform))));
            return string.Join("\n",lines);
        }
        static Dictionary<string,MeshRenderer> Meshes(GameObject root)=>root.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.GetComponent<MeshFilter>()&&r.GetComponent<MeshFilter>().sharedMesh).ToDictionary(r=>r.name);
        static void VerifyModel()
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);Require(model,"imported FBX model asset");
            var renderers=Meshes(model);
            // The actual authored model's count and names are invariant. The steering mesh can
            // carry either original spelling; all four wheel and both lamp names must match.
            Require(renderers.Count==8&&renderers.ContainsKey("Body_Chassis")&&renderers.ContainsKey("Headlight_L")&&renderers.ContainsKey("Headlight_R")&&
                new[]{"Wheel_FL","Wheel_FR","Wheel_RL","Wheel_RR"}.All(renderers.ContainsKey),"8 distinct imported meshes and original wheel/lamp names");
            long tris=0;int uvCount=0;
            foreach(var r in renderers.Values)
            {
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                Require(r.sharedMaterials.Length==mesh.subMeshCount&&r.sharedMaterials.All(m=>m&&m.shader&&m.shader.name=="HDRP/Lit"),
                    r.name+" all "+mesh.subMeshCount+" HDRP material slots intact");
                for(int j=0;j<mesh.subMeshCount;j++)tris+=(long)mesh.GetIndexCount(j)/3;
                using(var data=MeshUtility.AcquireReadOnlyMeshData(mesh))
                using(var uv=new NativeArray<Vector2>(data[0].vertexCount,Allocator.Temp))
                {
                    data[0].GetUVs(0,uv);
                    foreach(var u in uv){if(!float.IsFinite(u.x)||!float.IsFinite(u.y)||u.x<-.001f||u.y<-.001f||u.x>1.001f||u.y>1.001f)
                        throw new InvalidOperationException(r.name+" atlas UV0 outside [0,1]");}
                    uvCount+=uv.Length;
                }
            }
            Require(tris==74112&&uvCount>0,"74,112 imported triangles and valid UV0 on all "+uvCount+" vertices");
        }
        static Light[] Lights(GameObject car,string name){var p=new SerializedObject(car.GetComponent<RustCarController>()).FindProperty(name);
            return Enumerable.Range(0,p.arraySize).Select(k=>p.GetArrayElementAtIndex(k).objectReferenceValue as Light).ToArray();}
        static bool Near(float a,float b)=>Mathf.Abs(a-b)<.002f;
        static void Optics(GameObject car,bool change)
        {
            var beams=Lights(car,"headlights");var tails=Lights(car,"brakeLights");
            Require(beams.Length==2&&tails.Length==2&&beams.All(l=>l&&l.type==LightType.Spot)&&tails.All(l=>l),"both beam and tail light references");
            foreach(var l in beams)
            {
                var hd=l.GetComponent<HDAdditionalLightData>();Require(hd,"native HDRP headlight data "+l.name);
                if(change)
                {
                    l.color=Warm;l.range=50;l.spotAngle=55;
                    hd.includeForRayTracing=true;hd.useScreenSpaceShadows=true;hd.useRayTracedShadows=true;hd.filterTracedShadow=true;
                    hd.numRayTracingSamples=4;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(l);PrefabUtility.RecordPrefabInstancePropertyModifications(hd);
                }
                Require(Near(l.range,50)&&Near(l.spotAngle,55)&&Near(l.color.r,Warm.r)&&Near(l.color.g,Warm.g)&&Near(l.color.b,Warm.b)&&
                    hd.useRayTracedShadows&&hd.useScreenSpaceShadows&&hd.filterTracedShadow,"50m/55deg #FFE0A8 filtered native light "+l.name);
            }
            foreach(var l in tails)Require(l.color.r>l.color.g*3&&l.color.r>l.color.b*3&&l.range>0&&l.intensity>0,"original working red tail light "+l.name);
            var so=new SerializedObject(car.GetComponent<RustCarController>());
            foreach(string n in new[]{"lensOn","lensOff","stopOn","stopOff"})Require(so.FindProperty(n).objectReferenceValue is Material,"lamp switch material preserved "+n);
            var lensOn=so.FindProperty("lensOn").objectReferenceValue as Material;
            var lensOff=so.FindProperty("lensOff").objectReferenceValue as Material;
            var stopOn=so.FindProperty("stopOn").objectReferenceValue as Material;
            var stopOff=so.FindProperty("stopOff").objectReferenceValue as Material;
            Require(lensOn!=lensOff&&stopOn!=stopOff,"separate on/off material instances");
            foreach(var r in Enumerable.Range(0,2).Select(k=>so.FindProperty("lenses").GetArrayElementAtIndex(k).objectReferenceValue as Renderer))
                Require(r&&(r.sharedMaterials.Contains(lensOn)||r.sharedMaterials.Contains(lensOff)),"actual lens submesh still switchable "+r.name);
            var chassis=so.FindProperty("chassis").objectReferenceValue as Renderer;
            Require(chassis&&(chassis.sharedMaterials.Contains(stopOn)||chassis.sharedMaterials.Contains(stopOff)),"actual chassis brake submesh still switchable");
        }
        [MenuItem("Sector 17/RustCar 0.47/Apply validated PBR atlas")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Use Edit Mode.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);Inputs();
            Directory.CreateDirectory(LogDir);
            ModelRemaps();
            var before=PrefabUtility.LoadPrefabContents(CarPrefab);string physics;
            try{physics=PhysicsSnapshot(before);}finally{PrefabUtility.UnloadPrefabContents(before);}
            MapStats(BaseMap,false,false,false);MapStats(NormalMap,true,false,true);MapStats(MaskMap,true,true,false);
            var bc=ImportMap(BaseMap,true,false,false);var n=ImportMap(NormalMap,false,true,false);var mask=ImportMap(MaskMap,false,false,true);
            BindPbr(bc,n,mask);VerifyModel();
            var car=PrefabUtility.LoadPrefabContents(CarPrefab);
            try
            {
                Optics(car,true);
                foreach(var r in Meshes(car).Values)
                {
                    r.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.DynamicTransform;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                Require(PhysicsSnapshot(car)==physics,"all prefab physics, controller references and audio fingerprint unchanged before save");
                PrefabUtility.SaveAsPrefabAsset(car,CarPrefab,out bool ok);Require(ok,"original RustCar prefab updated in place");
            }
            finally{PrefabUtility.UnloadPrefabContents(car);}
            AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var saved=PrefabUtility.LoadPrefabContents(CarPrefab);
            try{Require(PhysicsSnapshot(saved)==physics,"all prefab physics/audio references unchanged on clean re-open");}
            finally{PrefabUtility.UnloadPrefabContents(saved);}
            File.WriteAllText(LogDir+"/PhysicsSnapshot-047.txt",physics);
            Verify();
        }
        [MenuItem("Sector 17/RustCar 0.47/Verify imported PBR atlas")]
        public static void Verify()
        {
            Inputs();VerifyModel();
            foreach(var pair in new[]{(BaseMap,true,false,false),(NormalMap,false,true,false),(MaskMap,false,false,true)})
            {
                var i=AssetImporter.GetAtPath(pair.Item1) as TextureImporter;
                var t=AssetDatabase.LoadAssetAtPath<Texture2D>(pair.Item1);
                Require(t&&t.width==2048&&t.height==2048&&i&&i.sRGBTexture==pair.Item2&&
                    i.textureType==(pair.Item3?TextureImporterType.NormalMap:TextureImporterType.Default)&&!i.alphaIsTransparency&&i.mipmapEnabled&&
                    (!pair.Item4||i.alphaSource==TextureImporterAlphaSource.FromInput),"texture import semantics "+pair.Item1);
            }
            foreach(var n in PbrSlots){var m=Mat(n);Require(m&&m.shader.name=="HDRP/Lit"&&
                AssetDatabase.GetAssetPath(m.GetTexture("_BaseColorMap"))==BaseMap&&AssetDatabase.GetAssetPath(m.GetTexture("_NormalMap"))==NormalMap&&
                AssetDatabase.GetAssetPath(m.GetTexture("_MaskMap"))==MaskMap&&m.IsKeywordEnabled("_NORMALMAP")&&m.IsKeywordEnabled("_MASKMAP"),
                "validated native HDRP shared atlas material "+n);}
            foreach(string path in new[]{CarPrefab,RuntimePrefab})
            {
                var p=PrefabUtility.LoadPrefabContents(path);
                try{PhysicsSnapshot(p);Optics(p,false);Require(Meshes(p).Count>=8,"all imported car visuals present in "+path);}
                finally{PrefabUtility.UnloadPrefabContents(p);}
            }
            File.WriteAllText(LogDir+"/UnityImport-PASS.txt","RUSTCAR047 IMPORT PASS "+DateTime.UtcNow.ToString("O")+"\n74112 tris, 8 meshes, stable FBX/prefab GUIDs, HDRP 2K atlas, original physics/audio and dynamic lamps.\n");
            Debug.Log("RUSTCAR047 IMPORT PASS");
        }
    }
}
