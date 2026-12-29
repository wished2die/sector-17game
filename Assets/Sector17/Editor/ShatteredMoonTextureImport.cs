using UnityEditor;
using UnityEngine;

namespace Sector17
{
    // One imported NASA map in sRGB and one compact linear tangent-space relief map.
    internal sealed class ShatteredMoonTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            const string root="Assets/Resources/Sector17/ShatteredMoon/";
            if(assetPath!=root+"LunarAlbedo.tif"&&assetPath!=root+"LunarRelief.png")return;
            var t=(TextureImporter)assetImporter;
            t.textureType=TextureImporterType.Default;
            t.sRGBTexture=assetPath.EndsWith("LunarAlbedo.tif",System.StringComparison.Ordinal);
            t.mipmapEnabled=true;t.filterMode=FilterMode.Trilinear;t.wrapModeU=TextureWrapMode.Repeat;t.wrapModeV=TextureWrapMode.Clamp;t.anisoLevel=2;
            t.maxTextureSize=t.sRGBTexture?4096:2048;
            t.textureCompression=TextureImporterCompression.CompressedHQ;
            t.isReadable=false;
        }
    }
}
