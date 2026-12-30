using System;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Sector17
{
    // Keep the number with the player, including QA builds and later repackaging.
    internal sealed class WindowsBuildStamp : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            var summary = report.summary;
            if (summary.platform != BuildTarget.StandaloneWindows64 && summary.platform != BuildTarget.StandaloneWindows)
                return;

            // Unity 6000.0.85f2 returns UTC ticks with DateTimeKind.Unspecified.
            string number = DateTime.SpecifyKind(summary.buildStartedAt, DateTimeKind.Utc).ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string exe = summary.outputPath;
            string data = Path.Combine(Path.GetDirectoryName(exe), Path.GetFileNameWithoutExtension(exe) + "_Data");
            File.WriteAllLines(Path.Combine(data, "sector17-build.txt"), new[] { number, summary.guid.ToString() });
            Debug.Log($"SECTOR17_BUILD number={number} guid={summary.guid} version={PlayerSettings.bundleVersion}");
        }
    }

    internal static class SectorBuild
    {
        [MenuItem("Sector 17/Build Windows")]
        public static void Windows()
        {
            string output = Environment.GetEnvironmentVariable("SECTOR17_BUILD_OUTPUT") ?? "Build/Latest"; Directory.CreateDirectory(output);
            bool isolated = Environment.GetEnvironmentVariable("SECTOR17_ISOLATED_CHECKS") == "1";
            string previousCompany=PlayerSettings.companyName;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.productName = "Sector 17";
            // The product version lives in Player Settings, independently of patch notes.
            if(string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion))
                throw new BuildFailedException("Missing Sector 17 product version");
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[] {
                UnityEngine.Rendering.GraphicsDeviceType.Direct3D12,
                UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            PlayerSettings.SplashScreen.show = false;
            SetBadge();
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = false;
            PortBuild.ValidateProductionSettings();
            // A missing importer/source should fail the build, never ship an invisible
            // creature or quietly substitute the old hand-built mesh.
            var briar=AssetDatabase.LoadAssetAtPath<Briar096Data>("Assets/Resources/Sector17/Briar/Briar096.briar");
            if(!briar || briar.lods==null || briar.lods.Length<2 || !briar.lods[0] || briar.lods[0].subMeshCount!=5 ||
                !string.Equals(briar.sourceSha256,"CD8C7BF12808F945E864D69247BDA473A8B80443E583F41D8F61F5EB79FB32F9",StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Missing/invalid source mesh for game SCP-096: CH_Briar_v2");
            Debug.Log("BRIAR096_SOURCE "+briar.sourceSha256+" lods="+briar.lods.Length+" closeVertices="+briar.lods[0].vertexCount);
            // The player creates glass instances on demand. A serialized material
            // keeps the transparent Forward variant during HDRP shader stripping.
            const string glassPath="Assets/Resources/Sector17/ResearchGlassSurface.mat";
            var surface=AssetDatabase.LoadAssetAtPath<Material>(glassPath);
            if(!surface)throw new BuildFailedException("Missing research glass material");
            // Use the native HDRP Lit transparent surface instead of relying on a
            // Shader Graph pass that was stripped or misconfigured in the player.
            var lit = Shader.Find("HDRP/Lit");
            if(!lit || !lit.isSupported)throw new BuildFailedException("HDRP/Lit unavailable for research glass");
            if(surface.shader!=lit)surface.shader=lit;
            surface.SetFloat("_SurfaceType",1f);
            surface.SetFloat("_BlendMode",0f);
            surface.SetFloat("_DoubleSidedEnable",1f);
            surface.SetFloat("_TransparentZWrite",0f);
            surface.SetFloat("_ReceivesSSRTransparent",0f);
            surface.SetFloat("_Smoothness",.45f);
            surface.SetFloat("_Metallic",0f);
            surface.SetColor("_BaseColor",new Color(.22f,.9f,.52f,.35f));
            UnityEngine.Rendering.HighDefinition.HDMaterial.SetEmissiveColor(surface,new Color(.03f,.13f,.045f));
            if(!UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(surface))
                throw new BuildFailedException("HDRP could not validate native research glass");
            EditorUtility.SetDirty(surface);
            Debug.Log($"RESEARCH_GLASS shader={surface.shader.name} queue={surface.renderQueue} transparent={surface.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")} Forward={surface.FindPass("Forward")}");
            if(!surface.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || surface.renderQueue < (int)UnityEngine.Rendering.RenderQueue.Transparent)
                throw new BuildFailedException("Native research glass failed transparent material validation");
            AssetDatabase.SaveAssets();
            BuildReport report;
            try {
                if(isolated)PlayerSettings.companyName="Sector17QA";
                report = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/Expedition.unity", "Assets/Scenes/RustEnvironmentQA.unity" },
                    Path.Combine(output,"Sector17.exe"), BuildTarget.StandaloneWindows64, BuildOptions.None);
            }finally{
                if(isolated){PlayerSettings.companyName=previousCompany;AssetDatabase.SaveAssets();}
            }
            Debug.Log("SECTOR17_RELEASE_BUILD "+report.summary.result+" errors="+report.summary.totalErrors+" bytes="+report.summary.totalSize);
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                throw new InvalidOperationException($"Windows build {report.summary.result}, errors={report.summary.totalErrors}");
            File.Copy("CREDITS.md",Path.Combine(output,"CREDITS.md"),true);
            File.Copy("README.md",Path.Combine(output,"README.md"),true);
            File.Copy("Tools/Sector17-DX11.cmd",Path.Combine(output,"Sector17-DX11.cmd"),true);
            File.Copy("Tools/Sector17-DX12.cmd",Path.Combine(output,"Sector17-DX12.cmd"),true);
            File.Copy("Tools/Sector17-RustEnvironment-DX12.cmd",Path.Combine(output,"Sector17-RustEnvironment-DX12.cmd"),true);
            File.Copy("Tools/Sector17-RustPlayer-DX12.cmd",Path.Combine(output,"Sector17-RustPlayer-DX12.cmd"),true);
            File.Copy("DiscordApplicationId.txt",Path.Combine(output,"DiscordApplicationId.txt"),true);
            BuildDx12Launcher(output);
            // Explicit QA-only candidate path: the full default release still builds ZIP and setup.
            // Package the exact same successfully tested player afterward via RepackageWindows.
            if(string.Equals(Environment.GetEnvironmentVariable("SECTOR17_QA_PLAYER_ONLY"),"1",StringComparison.Ordinal))
            {
                Debug.Log("SECTOR17_QA_PLAYER_READY "+Path.GetFullPath(output));
                return;
            }
            PackageWindows(output);
            BuildSetup(output);
            Debug.Log("Sector 17: " + Path.Combine(output,"Sector17.exe"));
        }

        // Retry only packaging after a successful player build; never overwrite the player.
        public static void RepackageWindows()
        {
            string output=Environment.GetEnvironmentVariable("SECTOR17_BUILD_OUTPUT") ?? "Build/Latest";
            if(!File.Exists(Path.Combine(output,"Sector17.exe")) || !File.Exists(Path.Combine(output,"Sector17_Data","Managed","Assembly-CSharp.dll")))
                throw new InvalidOperationException("Repackage requires an already built Windows player.");
            PackageWindows(output);
            BuildSetup(output);
            Debug.Log("SECTOR17_RELEASE_REPACKAGE Succeeded");
        }

        // Use the compiler already shipped with supported Windows 10/11 x64 machines.
        // End users need only the ordinary built-in .NET Framework runtime, not an SDK.
        static void BuildDx12Launcher(string output)
        {
            string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string csc=Path.Combine(windows,@"Microsoft.NET\Framework64\v4.0.30319\csc.exe");
            if(!File.Exists(csc))throw new FileNotFoundException("Windows x64 .NET Framework compiler is required to build the DX12 launcher.",csc);
            string path=Path.GetFullPath(Path.Combine(output,"Sector17-DX12.exe"));
            string source=Path.GetFullPath("Tools/Sector17Dx12Launcher.cs");
            // Compile in a unique sibling directory on the destination volume so replacement is atomic.
            string scratch=Path.Combine(Path.GetDirectoryName(path),".Sector17-launcher-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(scratch);
            string next=Path.Combine(scratch,"Sector17-DX12.exe");
            string icon=Path.Combine(Path.GetTempPath(),"Sector17-"+Guid.NewGuid().ToString("N")+".ico");
            try {
                WriteLauncherIcon(icon);
                var info=new System.Diagnostics.ProcessStartInfo(csc,
                    "/nologo /target:winexe /platform:anycpu /optimize+ /utf8output /reference:System.Windows.Forms.dll /win32icon:\""+icon+"\" /out:\""+next+"\" \""+source+"\"") {
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
                };
                using(var p=System.Diagnostics.Process.Start(info)){
                    string log=p.StandardOutput.ReadToEnd();p.WaitForExit();
                    if(p.ExitCode!=0||!File.Exists(next))throw new InvalidOperationException("DX12 launcher build failed: "+log);
                }
                PublishArtifact(next,path);
            }finally{if(File.Exists(next))File.Delete(next);if(Directory.Exists(scratch))Directory.Delete(scratch,false);if(File.Exists(icon))File.Delete(icon);}
        }

        static void WriteLauncherIcon(string path)
        {
            const int size=256;
            var src=new Texture2D(2,2,TextureFormat.RGBA32,false);
            var dst=new Texture2D(size,size,TextureFormat.RGBA32,false);
            try {
                if(!src.LoadImage(File.ReadAllBytes("Assets/Sector17/Badge.png")))throw new InvalidDataException("Game badge could not be decoded");
                var pixels=src.GetPixels32();var output=new Color32[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)output[y*size+x]=pixels[(y*src.height/size)*src.width+x*src.width/size];
                dst.SetPixels32(output);dst.Apply();var png=dst.EncodeToPNG();
                using(var w=new BinaryWriter(File.Create(path))){
                    w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)1);
                    w.Write(0);w.Write((ushort)1);w.Write((ushort)32);w.Write(png.Length);w.Write(22);w.Write(png);
                }
            }finally{UnityEngine.Object.DestroyImmediate(src);UnityEngine.Object.DestroyImmediate(dst);}
        }

        static void PackageWindows(string output)
        {
            var root=Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            var zip=Path.Combine(root,"Sector17-Windows-x64.zip");var tmp=zip+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))
                using(var archive=new ZipArchive(file,ZipArchiveMode.Create)){
                    void Add(string path){var entry=archive.CreateEntry(path.Substring(root.Length+1).Replace('\\','/'),System.IO.Compression.CompressionLevel.Optimal);
                        using(var source=File.OpenRead(path))using(var dest=entry.Open())source.CopyTo(dest);}
                    foreach(var name in new[]{"Sector17.exe","Sector17-DX12.exe","Sector17-DX12.cmd","Sector17-DX11.cmd","Sector17-RustEnvironment-DX12.cmd","Sector17-RustPlayer-DX12.cmd","UnityPlayer.dll","UnityCrashHandler64.exe","README.md","CREDITS.md","DiscordApplicationId.txt"})Add(Path.Combine(root,name));
                    foreach(var name in new[]{"Sector17_Data","MonoBleedingEdge","D3D12"})foreach(var path in Directory.GetFiles(Path.Combine(root,name),"*",SearchOption.AllDirectories))Add(path);
                }
                PublishArtifact(tmp,zip);
                Debug.Log("Sector 17 Windows package: "+zip);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }

        // The installer embeds exactly the release ZIP, not the output folder (which may also
        // contain previous packages). No user profile, private configuration or server access.
        static void BuildSetup(string output)
        {
            string root=Path.GetFullPath(output),zip=Path.Combine(root,"Sector17-Windows-x64.zip");
            var csc=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Microsoft.NET\Framework64\v4.0.30319\csc.exe");
            string id=Guid.NewGuid().ToString("N"),final=Path.Combine(root,"Sector17-Setup.exe");
            string tmp=Path.Combine(root,".Sector17-Setup-"+id+".exe");
            string hash=Path.Combine(Path.GetTempPath(),"Sector17-"+id+".sha256"),icon=Path.ChangeExtension(hash,"ico");
            try{
                using(var f=File.OpenRead(zip))using(var sha=System.Security.Cryptography.SHA256.Create())
                    File.WriteAllText(hash,BitConverter.ToString(sha.ComputeHash(f)).Replace("-",""),System.Text.Encoding.ASCII);
                WriteLauncherIcon(icon);
                var info=new System.Diagnostics.ProcessStartInfo(csc,
                    "/nologo /target:winexe /platform:x64 /optimize+ /utf8output /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll "+
                    "/win32icon:\""+icon+"\" /resource:\""+zip+"\",Sector17.Game.zip /resource:\""+hash+"\",Sector17.Game.sha256 /out:\""+tmp+"\" \""+Path.GetFullPath("Tools/Sector17Setup.cs")+"\""){
                    CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true
                };
                using(var p=System.Diagnostics.Process.Start(info)){
                    string log=p.StandardOutput.ReadToEnd();p.WaitForExit();if(p.ExitCode!=0||!File.Exists(tmp))throw new InvalidOperationException("Windows setup compile failed: "+log);
                }
                PublishArtifact(tmp,final);
                Debug.Log("Sector 17 standalone setup: "+final);
            }finally{if(File.Exists(tmp))File.Delete(tmp);if(File.Exists(hash))File.Delete(hash);if(File.Exists(icon))File.Delete(icon);}
        }

        // Windows may briefly withhold delete sharing on the old or freshly compiled EXE.
        // Never delete/truncate a working installer to get around that lock.
        static void PublishArtifact(string staged,string target)
        {
            if(!File.Exists(target)){File.Move(staged,target);return;}
            for(int attempt=0;;attempt++){
                try{File.Replace(staged,target,null);return;}
                catch(IOException ex){
                    if(attempt>=10 || !File.Exists(staged) || !File.Exists(target))
                        throw new IOException("Could not atomically replace release artifact at "+target+". Close the application holding the file and retry.",ex);
                    System.Threading.Thread.Sleep(Math.Min(1000,125 << Math.Min(attempt,3)));
                }
            }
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
