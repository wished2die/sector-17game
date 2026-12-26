using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17.Editor
{
    /// <summary>Explicit post-conversion importer. It never silently installs a fallback model or edits a game scene.</summary>
    internal static class FactionNpcAssetSetup
    {
        const string Models="Assets/Models/Factions";
        const string ResourcesFolder="Assets/Resources/Sector17/Factions";
        static readonly string[] Names={"Scientist","Heavy","Mtf"};
        static string Canonical(string text)=>new string(text.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        static Dictionary<string,string> BoneMap(bool mtf)
        {
            var map=new Dictionary<string,string>{
                ["Hips"]="Hips",["Spine"]=mtf?"Spine02":"Spine",["Chest"]=mtf?"Spine01":"Chest",
                ["Neck"]=mtf?"neck":"Neck",["Head"]="Head"
            };
            if(mtf)map["UpperChest"]="Spine";
            foreach(string side in new[]{"Left","Right"})
            {
                map[side+"UpperArm"]=side+(mtf?"Arm":"UpperArm");
                map[side+"LowerArm"]=side+(mtf?"ForeArm":"LowerArm");
                map[side+"Hand"]=side+"Hand";
                map[side+"UpperLeg"]=side+(mtf?"UpLeg":"UpperLeg");
                map[side+"LowerLeg"]=side+(mtf?"Leg":"LowerLeg");
                map[side+"Foot"]=side+"Foot";
                if(mtf){map[side+"Toes"]=side+"ToeBase";map[side+"Shoulder"]=side+"Shoulder";}
            }
            return map;
        }
        static Texture2D Texture(string folder,string stem,bool linear,bool normal)
        {
            string path=folder+"/"+stem+".png";
            if(!File.Exists(path))path=folder+"/"+stem+".jpg";
            if(!File.Exists(path))throw new IOException("Missing verified texture "+path);
            var im=AssetImporter.GetAtPath(path) as TextureImporter;
            if(im==null)throw new IOException("Texture import unavailable: "+path);
            im.maxTextureSize=2048;im.sRGBTexture=!linear;im.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            im.alphaSource=TextureImporterAlphaSource.FromInput;im.alphaIsTransparency=false;
            im.SaveAndReimport();
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!tex||tex.width!=2048||tex.height!=2048)throw new InvalidDataException("Expected actual 2K texture: "+path);
            return tex;
        }
        static void Materials(string path,string role)
        {
            string folder=Path.GetDirectoryName(path).Replace('\\','/');
            var albedo=Texture(folder,"Albedo",false,false);var normal=Texture(folder,"Normal",true,true);var mask=Texture(folder,"Mask",true,false);
            var shader=Shader.Find("HDRP/Lit");if(!shader)throw new InvalidDataException("HDRP/Lit unavailable");
            string mp=folder+"/"+role+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(mp);
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,mp);}else mat.shader=shader;
            mat.SetColor("_BaseColor",Color.white);mat.SetTexture("_BaseColorMap",albedo);
            mat.SetTexture("_NormalMap",normal);mat.SetTexture("_MaskMap",mask);mat.SetFloat("_NormalScale",1f);
            mat.SetFloat("_Metallic",1f);mat.SetFloat("_Smoothness",1f);
            mat.SetFloat("_MetallicRemapMin",0f);mat.SetFloat("_MetallicRemapMax",1f);
            mat.SetFloat("_SmoothnessRemapMin",0f);mat.SetFloat("_SmoothnessRemapMax",1f);
            if(!HDMaterial.ValidateMaterial(mat))throw new InvalidDataException("HDRP material validation failed: "+mp);
            EditorUtility.SetDirty(mat);
            var im=(ModelImporter)AssetImporter.GetAtPath(path);
            // Both native GLB sources have exactly one authored material. Resolve known original material name.
            string source=role=="Mtf"?"Material_1":"Material_0";
            im.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),source),mat);
            foreach(var material in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                im.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),material.name),mat);
            im.SaveAndReimport();
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach(var actual in renderer.sharedMaterials)
                    if(actual!=mat)throw new InvalidDataException("PBR material remap did not apply to "+path);
        }
        static void Configure(string path,bool mtf)
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!model)throw new IOException("Missing verified FBX: "+path);
            var im=AssetImporter.GetAtPath(path) as ModelImporter;
            if(im==null)throw new IOException("Not an FBX ModelImporter: "+path);
            var transforms=new HashSet<string>(model.GetComponentsInChildren<Transform>(true).Select(b=>b.name));
            var map=BoneMap(mtf);var bones=new List<HumanBone>();
            for(int i=0;i<HumanTrait.BoneCount;i++)
            {
                var human=HumanTrait.BoneName[i];
                var pair=map.FirstOrDefault(k=>Canonical(k.Key)==Canonical(human));
                if(string.IsNullOrEmpty(pair.Key)||!transforms.Contains(pair.Value))
                {
                    if(HumanTrait.RequiredBone(i))throw new InvalidDataException("Required Humanoid bone not found: "+human+" in "+path);
                    continue;
                }
                bones.Add(new HumanBone{humanName=human,boneName=pair.Value,limit=new HumanLimit{useDefaultValues=true}});
            }
            im.animationType=ModelImporterAnimationType.Human;im.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            im.optimizeGameObjects=false;im.preserveHierarchy=true;im.globalScale=1;
            im.importCameras=false;im.importLights=false;im.importAnimation=false;
            var desc=im.humanDescription;desc.human=bones.ToArray();im.humanDescription=desc;im.SaveAndReimport();
        }
        [MenuItem("Sector 17/Assets/Import Verified Faction NPCs")]
        public static void Build()
        {
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Models/Player/RustPlayer.controller");
            if(!controller||controller.layers.Length==0||!controller.layers[0].iKPass)
                throw new InvalidDataException("Licensed Humanoid player controller, with IK pass, is required");
            // Preflight all sources first. Paths match staging contract; no source download is implicit.
            foreach(var name in Names)
            {
                var src=$"{Models}/{name}/{name}.fbx";
                if(!File.Exists(src))throw new IOException("Missing verified NPC source "+src);
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(src);
                if(!model)throw new IOException("Import source before prefab setup: "+src);
                if(model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length!=1)
                    throw new InvalidDataException("Expected exactly one real skinned mesh: "+src);
                var dir=Path.GetDirectoryName(src);
                foreach(string map in new[]{"Albedo","Normal","Mask"})
                    if(!File.Exists(Path.Combine(dir,map+".png"))&&!File.Exists(Path.Combine(dir,map+".jpg")))
                        throw new IOException("Missing source sidecar "+map+" for "+src);
            }
            if(!AssetDatabase.IsValidFolder(ResourcesFolder))AssetDatabase.CreateFolder("Assets/Resources/Sector17","Factions");
            foreach(var name in Names)
            {
                string src=$"{Models}/{name}/{name}.fbx";Configure(src,true);Materials(src,name);
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(src);var avatar=AssetDatabase.LoadAllAssetsAtPath(src).OfType<Avatar>().FirstOrDefault(a=>a.isHuman&&a.isValid);
                if(!asset||!avatar)throw new InvalidDataException("Humanoid retarget validation failed: "+src);
                var wrapper=new GameObject(name);
                try
                {
                    var model=(GameObject)PrefabUtility.InstantiatePrefab(asset,wrapper.transform);
                    var animator=model.GetComponentInChildren<Animator>(true);if(!animator)animator=model.AddComponent<Animator>();
                    animator.avatar=avatar;animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;
                    animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
                    var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    if(skins.Length==0)throw new InvalidDataException("No skinned mesh: "+src);
                    foreach(var c in model.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
                    foreach(var a in model.GetComponentsInChildren<AudioListener>(true))UnityEngine.Object.DestroyImmediate(a);
                    foreach(var c in model.GetComponentsInChildren<Camera>(true))UnityEngine.Object.DestroyImmediate(c);
                    string target=$"{ResourcesFolder}/{name}.prefab";
                    var saved=PrefabUtility.SaveAsPrefabAsset(wrapper,target);
                    if(!saved)throw new IOException("Failed prefab save: "+target);
                    Debug.Log($"NPC gameplay: {target}; avatar {avatar.name}; skin count {skins.Length}");
                }
                finally{UnityEngine.Object.DestroyImmediate(wrapper);}
            }
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        }
    }
}
