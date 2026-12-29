using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
namespace Sector17
{
 public static class PortBuild
 {
  public static void ValidateProductionSettings()
  {
   const string scene="Assets/Scenes/Expedition.unity";if(!File.Exists(scene))throw new BuildFailedException("Missing real Expedition scene.");
   if(PlayerSettings.colorSpace!=ColorSpace.Linear || !(GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset pipeline))throw new BuildFailedException("Expected HDRP/Linear.");
   if(!pipeline.currentPlatformRenderPipelineSettings.supportCustomPass || !pipeline.currentPlatformRenderPipelineSettings.supportLightLayers || pipeline.currentPlatformRenderPipelineSettings.colorBufferFormat!=RenderPipelineSettings.ColorBufferFormat.R16G16B16A16) throw new BuildFailedException("HDRP camera/lighting/alpha configuration incomplete.");
   var api=PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64);
   if(api.Length<2||api[0]!=GraphicsDeviceType.Direct3D12||Array.IndexOf(api,GraphicsDeviceType.Direct3D11)<0)
    throw new BuildFailedException("Expected Direct3D12 with an explicit Direct3D11 fallback.");
   foreach(var tier in new[]{"Balanced","High Fidelity","Performant"}){
    var asset=AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>("Assets/Settings/HDRP "+tier+".asset");
    if(!asset)throw new BuildFailedException("Missing HDRP quality asset: "+tier);
    var s=asset.currentPlatformRenderPipelineSettings;
    if(!s.supportRayTracing||!s.supportSSAO||!s.supportSSGI||!s.supportSSR||!s.supportSSRTransparent||
       !s.supportTransparentDepthPrepass||!s.hdShadowInitParams.supportScreenSpaceShadows||
       s.hdShadowInitParams.maxScreenSpaceShadowSlots<2||
       (s.supportedRayTracingMode & RenderPipelineSettings.SupportedRayTracingMode.Quality)==0)
     throw new BuildFailedException("Native DXR resources would be disabled or stripped for "+tier);
   }
   const string pkg="Packages/com.unity.render-pipelines.high-definition/";
   string graph=pkg+"Runtime/RenderPipelineResources/ShaderGraph/AutodeskInteractiveTransparent.ShaderGraph";
   var installed=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(graph);
   if(installed==null||installed.version!="17.0.4")throw new BuildFailedException("Expected Unity 6000.0.85f2 with HDRP 17.0.4.");
   if(!AssetDatabase.LoadAssetAtPath<Shader>(graph))AssetDatabase.ImportAsset(graph,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
   if(!AssetDatabase.LoadAssetAtPath<Shader>(graph))throw new BuildFailedException("Official HDRP shader graph import failed. See README.");
   foreach(string variant in new[]{"L1","L2","Off"}){
    string resource=pkg+"Runtime/RenderPipeline/Raytracing/Shaders/IndirectDiffuse/RayTracingIndirectDiffuse_APV"+variant+".raytrace";
    if(!AssetDatabase.LoadMainAssetAtPath(resource))throw new BuildFailedException("Missing official HDRP resource: "+resource+". See README.");
   }
   Debug.Log("OFFICIAL_HDRP "+installed.version+" actual imported shaders=4/4");
   EditorSceneManager.OpenScene(scene);
   string[] names={"GroundHDRP","Industrial","Lettering","Vista","VistaCanopy","DistrictVista","Heath","SketchWater","Monitor","HandSkin","Shy096Dermis","ResearchGlass","VehicleGlass","Ember","Workbench","ShatteredMoon","SectorStarSky"};
   int errors=0;
   foreach(string n in names){var sh=Resources.Load<Shader>("Sector17/"+n);Debug.Log("GAMEPORT_SHADER "+n+" = "+(sh==null?"null":sh.name)+" supported="+(sh!=null&&sh.isSupported));if(sh==null||!sh.isSupported){errors++;continue;} foreach(var m in ShaderUtil.GetShaderMessages(sh))if(m.severity.ToString()=="Error"){errors++;Debug.LogError("GAMEPORT_SHADER_ERROR "+n+": "+m.message+" file="+m.file+" line="+m.line);}}
   if(errors!=0) throw new BuildFailedException("Gameport preflight shader errors: "+errors);
   Debug.Log("GAMEPORT_SETTINGS pipeline="+pipeline.name+" linear="+PlayerSettings.colorSpace+" scene="+scene+" profile="+PlayerSettings.productName);
  }
 }
}
