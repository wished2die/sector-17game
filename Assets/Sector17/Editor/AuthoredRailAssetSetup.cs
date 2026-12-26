using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17.Editor
{
    internal static class AuthoredRailAssetSetup
    {
        const string Models="Assets/Models/Rail",Textures="Assets/Textures/Rail",Output="Assets/Resources/Sector17/Rail";
        static readonly string[] Types={"Diesel","Workcart","Flatbed","Tanker","Subway"};
        readonly struct MaterialSpec
        {
            internal readonly string Role,Name,Kind;internal readonly int Lod;internal readonly Color Base,Emission;
            internal readonly float Metal,Smooth,Strength;
            internal MaterialSpec(string role,int lod,string name,string kind,Color color,float metal,float smooth,Color emission,float strength)
            {Role=role;Lod=lod;Name=name;Kind=kind;Base=color;Metal=metal;Smooth=smooth;Emission=emission;Strength=strength;}
        }
        // Exact names of all FBX material slots parsed from delivered binaries. The original source glTF factors
        // supply glass/emissive/metallic semantics even when the FBX exporter truncated duplicate material names.
        static readonly MaterialSpec[] Slots={
            new MaterialSpec("Diesel",0,"Rail_Diesel_Atlas_LOD0","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Diesel",0,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Ra","glass",new Color(0.15f,0.18f,0.18f,1f),0f,0.95f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Diesel",0,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_R","lamp",new Color(0.85f,0.85f,0.85f,1f),0f,0.92f,new Color(1f,0.95f,0.85f,1f),3f),
            new MaterialSpec("Diesel",0,"Rail_Diesel_red","red",new Color(0.4f,0.01f,0.01f,1f),0f,0.88f,new Color(0.5f,0.01f,0.005f,1f),1f),
            new MaterialSpec("Diesel",0,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_","mirror",new Color(0.9f,0.9f,0.9f,1f),1f,0.96f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Diesel",0,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rai","chrome",new Color(0.8f,0.8f,0.78f,1f),1f,0.82f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Diesel",0,"Rail_Diesel_screen","screen",new Color(0.02f,0.03f,0.04f,1f),0f,0.9f,new Color(0.2f,0.44f,0.72f,1f),1f),
            new MaterialSpec("Diesel",1,"Rail_Diesel_Atlas_LOD1","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Diesel",1,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Ra","glass",new Color(0.15f,0.18f,0.18f,1f),0f,0.95f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Diesel",1,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_R","lamp",new Color(0.85f,0.85f,0.85f,1f),0f,0.92f,new Color(1f,0.95f,0.85f,1f),3f),
            new MaterialSpec("Diesel",1,"Rail_Diesel_red","red",new Color(0.4f,0.01f,0.01f,1f),0f,0.88f,new Color(0.5f,0.01f,0.005f,1f),1f),
            new MaterialSpec("Diesel",1,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_","mirror",new Color(0.9f,0.9f,0.9f,1f),1f,0.96f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Diesel",1,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rai","chrome",new Color(0.8f,0.8f,0.78f,1f),1f,0.82f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Diesel",1,"Rail_Diesel_screen","screen",new Color(0.02f,0.03f,0.04f,1f),0f,0.9f,new Color(0.2f,0.44f,0.72f,1f),1f),
            new MaterialSpec("Diesel",2,"Rail_Diesel_Atlas_LOD2","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Diesel",2,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rai","glass",new Color(0.15f,0.18f,0.18f,1f),0f,0.95f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Diesel",2,"Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Rail_Diesel_Ra","lamp",new Color(0.85f,0.85f,0.85f,1f),0f,0.92f,new Color(1f,0.95f,0.85f,1f),3f),
            new MaterialSpec("Diesel",2,"Rail_Diesel_red","red",new Color(0.4f,0.01f,0.01f,1f),0f,0.88f,new Color(0.5f,0.01f,0.005f,1f),1f),
            new MaterialSpec("Flatbed",0,"Rail_Flatbed_Atlas_LOD0","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Flatbed",1,"Rail_Flatbed_Atlas_LOD1","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Flatbed",2,"Rail_Flatbed_Atlas_LOD2","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Subway",0,"Rail_Subway_Atlas_LOD0","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Subway",0,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_R","glass",new Color(0.15f,0.18f,0.18f,1f),0f,0.95f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Subway",0,"Rail_Subway_screen","screen",new Color(0.02f,0.03f,0.04f,1f),0f,0.9f,new Color(0.2f,0.44f,0.72f,1f),1f),
            new MaterialSpec("Subway",0,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_","lamp",new Color(0.85f,0.85f,0.85f,1f),0f,0.92f,new Color(1f,0.95f,0.85f,1f),3f),
            new MaterialSpec("Subway",0,"Rail_Subway_red","red",new Color(0.4f,0.01f,0.01f,1f),0f,0.88f,new Color(0.5f,0.01f,0.005f,1f),1f),
            new MaterialSpec("Subway",0,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Ra","ceiling",new Color(0.9f,0.9f,0.88f,1f),0f,0.8f,new Color(1f,0.97f,0.92f,1f),8f),
            new MaterialSpec("Subway",0,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rai","beacon",new Color(0.85f,0.38f,0.02f,1f),0f,0.85f,new Color(1f,0.45f,0.02f,1f),2f),
            new MaterialSpec("Subway",1,"Rail_Subway_Atlas_LOD1","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Subway",1,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_R","glass",new Color(0.15f,0.18f,0.18f,1f),0f,0.95f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Subway",1,"Rail_Subway_screen","screen",new Color(0.02f,0.03f,0.04f,1f),0f,0.9f,new Color(0.2f,0.44f,0.72f,1f),1f),
            new MaterialSpec("Subway",1,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_","lamp",new Color(0.85f,0.85f,0.85f,1f),0f,0.92f,new Color(1f,0.95f,0.85f,1f),3f),
            new MaterialSpec("Subway",1,"Rail_Subway_red","red",new Color(0.4f,0.01f,0.01f,1f),0f,0.88f,new Color(0.5f,0.01f,0.005f,1f),1f),
            new MaterialSpec("Subway",1,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Ra","ceiling",new Color(0.9f,0.9f,0.88f,1f),0f,0.8f,new Color(1f,0.97f,0.92f,1f),8f),
            new MaterialSpec("Subway",1,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rai","beacon",new Color(0.85f,0.38f,0.02f,1f),0f,0.85f,new Color(1f,0.45f,0.02f,1f),2f),
            new MaterialSpec("Subway",2,"Rail_Subway_Atlas_LOD2","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Subway",2,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Ra","glass",new Color(0.15f,0.18f,0.18f,1f),0f,0.95f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Subway",2,"Rail_Subway_screen","screen",new Color(0.02f,0.03f,0.04f,1f),0f,0.9f,new Color(0.2f,0.44f,0.72f,1f),1f),
            new MaterialSpec("Subway",2,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_R","lamp",new Color(0.85f,0.85f,0.85f,1f),0f,0.92f,new Color(1f,0.95f,0.85f,1f),3f),
            new MaterialSpec("Subway",2,"Rail_Subway_red","red",new Color(0.4f,0.01f,0.01f,1f),0f,0.88f,new Color(0.5f,0.01f,0.005f,1f),1f),
            new MaterialSpec("Subway",2,"Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rail_Subway_Rai","beacon",new Color(0.85f,0.38f,0.02f,1f),0f,0.85f,new Color(1f,0.45f,0.02f,1f),2f),
            new MaterialSpec("Tanker",0,"Rail_Tanker_Atlas_LOD0","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Tanker",1,"Rail_Tanker_Atlas_LOD1","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Tanker",2,"Rail_Tanker_Atlas_LOD2","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Workcart",0,"Rail_Workcart_Atlas_LOD0.001","Bogie",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Workcart",0,"Rail_Workcart_Atlas_LOD0","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Workcart",0,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_W","glass",new Color(0.15f,0.18f,0.18f,1f),0f,0.95f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Workcart",0,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_","lamp",new Color(0.85f,0.85f,0.85f,1f),0f,0.92f,new Color(1f,0.95f,0.85f,1f),3f),
            new MaterialSpec("Workcart",0,"Rail_Workcart_red","red",new Color(0.4f,0.01f,0.01f,1f),0f,0.88f,new Color(0.5f,0.01f,0.005f,1f),1f),
            new MaterialSpec("Workcart",0,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail","mirror",new Color(0.9f,0.9f,0.9f,1f),1f,0.96f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Workcart",0,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Wo","chrome",new Color(0.8f,0.8f,0.78f,1f),1f,0.82f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Workcart",0,"Rail_Workcart_screen","screen",new Color(0.02f,0.03f,0.04f,1f),0f,0.9f,new Color(0.2f,0.44f,0.72f,1f),1f),
            new MaterialSpec("Workcart",1,"Rail_Workcart_Atlas_LOD0.001","Bogie",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Workcart",1,"Rail_Workcart_Atlas_LOD0","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Workcart",1,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_W","glass",new Color(0.15f,0.18f,0.18f,1f),0f,0.95f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Workcart",1,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_","lamp",new Color(0.85f,0.85f,0.85f,1f),0f,0.92f,new Color(1f,0.95f,0.85f,1f),3f),
            new MaterialSpec("Workcart",1,"Rail_Workcart_red","red",new Color(0.4f,0.01f,0.01f,1f),0f,0.88f,new Color(0.5f,0.01f,0.005f,1f),1f),
            new MaterialSpec("Workcart",1,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail","mirror",new Color(0.9f,0.9f,0.9f,1f),1f,0.96f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Workcart",1,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Wo","chrome",new Color(0.8f,0.8f,0.78f,1f),1f,0.82f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Workcart",1,"Rail_Workcart_screen","screen",new Color(0.02f,0.03f,0.04f,1f),0f,0.9f,new Color(0.2f,0.44f,0.72f,1f),1f),
            new MaterialSpec("Workcart",2,"Rail_Workcart_Atlas_LOD0.001","Bogie",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Workcart",2,"Rail_Workcart_Atlas_LOD0","Atlas",new Color(0.8f,0.8f,0.8f,1f),1f,1f,new Color(1f,1f,1f,1f),0f),
            new MaterialSpec("Workcart",2,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_W","glass",new Color(0.15f,0.18f,0.18f,1f),0f,0.95f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Workcart",2,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_","lamp",new Color(0.85f,0.85f,0.85f,1f),0f,0.92f,new Color(1f,0.95f,0.85f,1f),3f),
            new MaterialSpec("Workcart",2,"Rail_Workcart_red","red",new Color(0.4f,0.01f,0.01f,1f),0f,0.88f,new Color(0.5f,0.01f,0.005f,1f),1f),
            new MaterialSpec("Workcart",2,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail","mirror",new Color(0.9f,0.9f,0.9f,1f),1f,0.96f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Workcart",2,"Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Workcart_Rail_Wo","chrome",new Color(0.8f,0.8f,0.78f,1f),1f,0.82f,new Color(0f,0f,0f,1f),0f),
            new MaterialSpec("Workcart",2,"Rail_Workcart_screen","screen",new Color(0.02f,0.03f,0.04f,1f),0f,0.9f,new Color(0.2f,0.44f,0.72f,1f),1f),
        };
        static Texture2D Tex(string folder,string name,int nativeSize,bool linear,bool normal,bool required=true)
        {
            string path=folder+"/"+name+".png";
            if(!File.Exists(path)){if(required)throw new IOException(path);return null;}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var im=AssetImporter.GetAtPath(path) as TextureImporter;
            if(im==null)throw new InvalidDataException("Not a texture importer: "+path);
            im.GetSourceTextureWidthAndHeight(out int width,out int height);
            if(width!=nativeSize||height!=nativeSize)throw new InvalidDataException($"Source native LOD texture {path}: {width}x{height}, expected {nativeSize}");
            bool packed=name=="MaskMap";
            if(packed&&!im.DoesSourceTextureHaveAlpha())throw new InvalidDataException("Source packed HDRP smoothness alpha missing: "+path);
            var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            var alpha=packed?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
            var format=normal?TextureImporterFormat.BC5:TextureImporterFormat.BC7;
            var plat=im.GetPlatformTextureSettings("Standalone");
            // Publisher normals are glTF tangent-space +Y (NormalGL). Preserve +Y.
            // Packed mask is linear RGBA: metal R, AO G, detail B, smoothness A.
            bool change=im.textureType!=type||im.sRGBTexture==linear||im.alphaSource!=alpha||
                im.alphaIsTransparency||im.isReadable||!im.mipmapEnabled||im.maxTextureSize!=nativeSize||
                im.npotScale!=TextureImporterNPOTScale.None||im.wrapMode!=TextureWrapMode.Clamp||
                im.filterMode!=FilterMode.Trilinear||im.anisoLevel!=4||
                im.textureCompression!=TextureImporterCompression.CompressedHQ||
                (normal&&(im.convertToNormalmap||im.flipGreenChannel))||!plat.overridden||
                plat.maxTextureSize!=nativeSize||plat.format!=format||plat.compressionQuality!=100;
            if(change){
                im.textureType=type;im.sRGBTexture=!linear;im.alphaSource=alpha;im.alphaIsTransparency=false;
                im.isReadable=false;im.mipmapEnabled=true;im.maxTextureSize=nativeSize;im.npotScale=TextureImporterNPOTScale.None;
                im.wrapMode=TextureWrapMode.Clamp;im.filterMode=FilterMode.Trilinear;im.anisoLevel=4;
                im.textureCompression=TextureImporterCompression.CompressedHQ;
                if(normal){im.convertToNormalmap=false;im.flipGreenChannel=false;}
                plat.overridden=true;plat.maxTextureSize=nativeSize;plat.format=format;
                plat.compressionQuality=100;plat.textureCompression=TextureImporterCompression.CompressedHQ;
                im.SetPlatformTextureSettings(plat);im.SaveAndReimport();
            }
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(!tex||tex.width!=nativeSize||tex.height!=nativeSize||tex.mipmapCount<=1)
                throw new InvalidDataException($"Imported texture changed native dimensions/mips: {path} expected {nativeSize}");
            Debug.Log($"Rail native PBR {path}: {tex.width}x{tex.height} mips={tex.mipmapCount} sRGB={!linear} normalGL={normal} packedAlpha={packed}");
            return tex;
        }
        static Material Build(MaterialSpec spec)
        {
            string folder=$"{Models}/{spec.Role}/Materials";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder($"{Models}/{spec.Role}","Materials");
            string mp=$"{folder}/{spec.Kind}_LOD{spec.Lod}.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(mp);var shader=Shader.Find("HDRP/Lit");
            if(!shader)throw new InvalidDataException("HDRP/Lit missing");
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,mp);}else mat.shader=shader;
            bool atlas=spec.Kind=="Atlas"||spec.Kind=="Bogie";
            mat.SetColor("_BaseColor",atlas?Color.white:spec.Base);
            mat.SetFloat("_Metallic",spec.Metal);mat.SetFloat("_Smoothness",spec.Smooth);
            if(atlas)
            {
                string role=spec.Kind=="Bogie"?"Workcart_Bogie":spec.Role;
                int lod=spec.Role=="Workcart"?0:spec.Lod;
                var dir=$"{Textures}/{role}/LOD{lod}";
                int colorSize=2048>>lod,maskSize=1024>>lod;
                mat.SetTexture("_BaseColorMap",Tex(dir,"BaseColor",colorSize,false,false));
                mat.SetTexture("_MaskMap",Tex(dir,"MaskMap",maskSize,true,false));
                // All LOD0/1 have publisher normals; only Flatbed has a native
                // LOD2 normal. Other LOD2s intentionally omit rather than invent.
                var normal=Tex(dir,"NormalGL",colorSize,true,true,lod<2||role=="Flatbed");
                mat.SetTexture("_NormalMap",normal);
                mat.SetFloat("_NormalScale",1f);mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",1);
                mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
            }
            if(spec.Kind=="glass")
            {
                var glass=spec.Base;glass.a=.24f;mat.SetColor("_BaseColor",glass);
                mat.SetFloat("_SurfaceType",1);mat.SetFloat("_BlendMode",0);mat.SetFloat("_DoubleSidedEnable",1);
                mat.SetFloat("_TransparentZWrite",0);mat.SetFloat("_TransparentDepthPrepassEnable",1);mat.SetFloat("_ReceivesSSRTransparent",1);
                mat.SetFloat("_Ior",1.51f);mat.renderQueue=3000;
            }
            if(spec.Strength>0)mat.SetColor("_EmissiveColor",spec.Emission*spec.Strength);
            if(!HDMaterial.ValidateMaterial(mat))throw new InvalidDataException("HDRP validation failed: "+mp);
            EditorUtility.SetDirty(mat);return mat;
        }
        static GameObject Import(string type,int lod)
        {
            string path=$"{Models}/{type}/{type}_LOD{lod}.fbx";
            var im=AssetImporter.GetAtPath(path) as ModelImporter;
            if(im==null)throw new InvalidDataException("Missing delivered FBX "+path);
            im.globalScale=1;im.importAnimation=false;im.importCameras=false;im.importLights=false;im.preserveHierarchy=true;
            // Only the LOD0 Subway FBX body supplies a runtime nonconvex MeshCollider.
            // Keep lower LODs and all other rail stock render-only.
            im.isReadable=type=="Subway"&&lod==0;
            foreach(var spec in Slots)if(spec.Role==type&&spec.Lod==lod)
                im.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),spec.Name),Build(spec));
            im.SaveAndReimport();
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!asset||asset.GetComponentsInChildren<MeshRenderer>(true).Length<1)throw new InvalidDataException("No real imported meshes: "+path);
            if(type=="Subway"&&lod==0&&!asset.GetComponentsInChildren<MeshFilter>(true).Any(m=>m.name=="body"&&m.sharedMesh&&m.sharedMesh.isReadable))
                throw new InvalidDataException("Subway body CPU mesh data required for its runtime collider: "+path);
            foreach(var renderer in asset.GetComponentsInChildren<MeshRenderer>(true))
                foreach(var mat in renderer.sharedMaterials)
                    if(!mat||!mat.shader||mat.shader.name!="HDRP/Lit"||!AssetDatabase.GetAssetPath(mat).StartsWith($"{Models}/{type}/Materials/"))
                        throw new InvalidDataException("Unmapped FBX material slot: "+path+" "+mat);
            return asset;
        }
        static Bounds BoundsLocal(Transform root,Renderer[] renderers)
        {
            bool any=false;Bounds b=default;
            foreach(var r in renderers)
            {
                if(r is not MeshRenderer||!r.TryGetComponent<MeshFilter>(out var f)||!f.sharedMesh)continue;
                var box=f.sharedMesh.bounds;
                for(int c=0;c<8;c++)
                {
                    Vector3 local=new Vector3((c&1)==0?box.min.x:box.max.x,(c&2)==0?box.min.y:box.max.y,(c&4)==0?box.min.z:box.max.z);
                    var point=root.InverseTransformPoint(r.transform.TransformPoint(local));
                    if(!any){b=new Bounds(point,Vector3.zero);any=true;}else b.Encapsulate(point);
                }
            }
            if(!any)throw new InvalidDataException("No renderer bounds");
            return b;
        }
        [MenuItem("Sector 17/Assets/Import Authored Rail Stock")]
        public static void BuildAll()
        {
            // Validate delivered file inventory before editing generated prefabs.
            foreach(var type in Types)for(int lod=0;lod<3;lod++)
                if(!File.Exists($"{Models}/{type}/{type}_LOD{lod}.fbx"))throw new IOException("Missing verified FBX: "+type+"/"+lod);
            if(!AssetDatabase.IsValidFolder(Output))AssetDatabase.CreateFolder("Assets/Resources/Sector17","Rail");
            foreach(var type in Types)
            {
                var root=new GameObject(type);
                try
                {
                    var lods=new LOD[3];Bounds b=default;var leaves=new List<Transform>();var signs=new List<int>();var travels=new List<float>();
                    Vector3 plus=new Vector3(1.38f,1.66f,1.55f),minus=new Vector3(-1.38f,1.66f,1.55f);
                    for(int i=0;i<3;i++)
                    {
                        var prefab=(GameObject)PrefabUtility.InstantiatePrefab(Import(type,i),root.transform);prefab.name="LOD"+i;
                        foreach(var c in prefab.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
                        var rs=prefab.GetComponentsInChildren<Renderer>(true);lods[i]=new LOD(i==0?.24f:i==1?.075f:.012f,rs);
                        if(i==0){b=BoundsLocal(root.transform,rs);
                            if(type=="Subway")
                            {
                                int plusCount=0,minusCount=0;Vector3 plusSum=default,minusSum=default;
                                foreach(var t in prefab.GetComponentsInChildren<Transform>(true))
                                {
                                    var name=t.name;
                                    if(!name.StartsWith("door_")||name.EndsWith("_mesh")||name.EndsWith("_fittings"))continue;
                                    char leaf=name[name.Length-1];if(leaf!='a'&&leaf!='b')continue;
                                    var pos=root.transform.InverseTransformPoint(t.position);
                                    int side=pos.x<0?-1:1;
                                    leaves.Add(t);signs.Add(side);travels.Add(leaf=='a'?.57f:-.57f);
                                    if(name.Contains("2a")||name.Contains("2b")){
                                        if(side<0){minusSum+=pos;minusCount++;}else{plusSum+=pos;plusCount++;}
                                    }
                                }
                                if(leaves.Count<4||plusCount!=2||minusCount!=2)throw new InvalidDataException("Measured source subway boarding pivots unavailable");
                                plus=plusSum/plusCount;minus=minusSum/minusCount;plus.y=minus.y=1.66f;
                            }
                        }
                    }
                    float length=type switch{"Diesel"=>19.90f,"Workcart"=>7.477f,"Flatbed"=>11.852f,"Tanker"=>12.70f,_=>19.64f};
                    if(Mathf.Abs(b.size.z-length)>.2f||Mathf.Abs(b.min.y+.035f)>.12f)throw new InvalidDataException("Scale/rail contact mismatch: "+type+" bounds "+b);
                    var lod=root.AddComponent<LODGroup>();lod.SetLODs(lods);lod.RecalculateBounds();
                    root.AddComponent<AuthoredRailVisual>().Configure(b,new Vector3(1.02f,2.52f,.40f),plus,minus,lod,leaves.ToArray(),signs.ToArray(),travels.ToArray());
                    string outPath=$"{Output}/{type}.prefab";
                    if(!PrefabUtility.SaveAsPrefabAsset(root,outPath))throw new IOException(outPath);
                    Debug.Log($"Rail prefab {outPath} length {b.size.z:F3}m, bounds {b}, door pivots {leaves.Count}, 3 LOD");
                }
                finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        }
    }
}
