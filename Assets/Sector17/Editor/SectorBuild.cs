using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Sector17
{
    internal static class SectorBuild
    {
        [MenuItem("Sector 17/Build Windows")]
        public static void Windows()
        {
            string output = Environment.GetEnvironmentVariable("SECTOR17_BUILD_OUTPUT") ?? "Build/Latest"; Directory.CreateDirectory(output);
            PlayerSettings.companyName = "Sector17";
            PlayerSettings.productName = "Sector 17";
            PlayerSettings.bundleVersion = "0.3.0";
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[] {
                UnityEngine.Rendering.GraphicsDeviceType.Direct3D11,
                UnityEngine.Rendering.GraphicsDeviceType.Direct3D12 });
            PlayerSettings.SplashScreen.show = false;
            SetBadge();
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = false;
            AssetDatabase.SaveAssets();
            var report = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/Expedition.unity" },
                Path.Combine(output,"Sector17.exe"), BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build: " + report.summary.result);
            File.Copy("CREDITS.md",Path.Combine(output,"CREDITS.md"),true);
            File.Copy("README.md",Path.Combine(output,"README.md"),true);
            File.Copy("Tools/Sector17-DX12.cmd",Path.Combine(output,"Sector17-DX12.cmd"),true);
            File.Copy("DiscordApplicationId.txt",Path.Combine(output,"DiscordApplicationId.txt"),true);
            Debug.Log("Sector 17: " + Path.Combine(output,"Sector17.exe"));
        }

        static void SetBadge()
        {
            const string asset="Assets/Sector17/Badge.png";
            if (!File.Exists(asset))
            {
                var image = new Texture2D(512,512,TextureFormat.RGBA32,false);
                var dark=new Color32(23,32,31,255);
                var light=new Color32(255,235,191,255);
                var amber=new Color32(222,123,39,255);
                var colors=new Color32[512*512];
                for(int y=0;y<512;y++)
                for(int x=0;x<512;x++)
                {
                    float a=x/512f,b=1-y/512f;
                    float dx=Mathf.Abs(a-.5f),dy=Mathf.Abs(b-.5f);
                    float rim=Mathf.Max(Mathf.Max(dx,dy),(dx+dy)*.594f);
                    if(rim>.492f) continue;
                    bool one=a>.296f && a<.411f && b>.238f && b<.768f ||
                        a>.167f && a<.31f && b>.238f && b<.481f && (a+b*.93f>.531f && a+b*.93f<.681f);
                    float slant=a+(b-.31f)*.387f;
                    bool seven=a>.478f && a<.839f && b>.238f && b<.345f ||
                        b>.302f && b<.768f && a<.839f && slant>.702f && slant<.849f;
                    bool band=dy>.341f && dy<.398f && dx<.28f && (a+b*.65f)%.13f<.07f;
                    colors[(y*512)+x]=one?light:seven || band || rim>.444f ? amber : dark;
                }
                image.SetPixels32(colors);
                image.Apply();
                File.WriteAllBytes(asset,image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
                AssetDatabase.ImportAsset(asset,ImportAssetOptions.ForceSynchronousImport);
                var importer=(TextureImporter)AssetImporter.GetAtPath(asset);
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency=true;
                importer.SaveAndReimport();
            }
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
            foreach(var platform in new[]{ NamedBuildTarget.Unknown, NamedBuildTarget.Standalone })
            {
                var sizes=PlayerSettings.GetIconSizes(platform,IconKind.Any);
                if(sizes.Length>0) PlayerSettings.SetIcons(platform,Array.ConvertAll(sizes,size=>icon),IconKind.Any);
            }
        }
    }
}
