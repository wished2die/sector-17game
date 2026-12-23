using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

// Narrow release preflight: test Shader Graph generation plus the platform compiler,
// not just the standalone custom include. No scene/saved-game changes.
public static class HandSurfaceShaderCheck
{
    public static void Check()
    {
        const string graphPath="Assets/Resources/Sector17/HandSkin.shadergraph";
        const string common="Assets/Resources/Sector17/SectorSurfaceGraphFunctions.hlsl";
        const string include="Assets/Resources/Sector17/DryHandSurface.hlsl";
        const ImportAssetOptions force=ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate;
        AssetDatabase.ImportAsset(common,force);
        AssetDatabase.ImportAsset(include,force);
        AssetDatabase.ImportAsset(graphPath,force);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(graphPath);
        if(!shader) throw new Exception("Hand Shader Graph didn't import.");
        var importer=AssetImporter.GetAtPath(graphPath).GetType();
        var method=importer.GetMethods(BindingFlags.Static|BindingFlags.NonPublic)
            .Single(m=>m.Name=="GetShaderText" && m.GetParameters().Length==4 && m.GetParameters()[3].IsOut);
        var source=(string)method.Invoke(null,new object[]{graphPath,null,null,null});
        var calls=source.Split('\n').Where(x=>x.Contains("S17DryHand_float(")||x.Contains("S17DryHand_half(")).Select(x=>x.Trim()).Distinct().ToArray();
        if(calls.Length==0) throw new Exception("Compiled graph missing S17DryHand entry point.");
        var dir="Build/MorningGraphicsABC"; Directory.CreateDirectory(dir);
        File.WriteAllText(dir+"/hand-generated.shader.txt",source);
        foreach(var line in calls) Debug.Log("S17_HAND_GENERATED_CALL "+line);
        var sub=ShaderUtil.GetShaderData(shader).GetSubshader(0);
        int checkedVariants=0;
        for(int i=0;i<sub.PassCount;i++) {
            var pass=sub.GetPass(i);
            if(pass.Name!="ShadowCaster" && pass.Name!="GBuffer" && pass.Name!="Forward") continue;
            foreach(var stage in new[]{ShaderType.Vertex,ShaderType.Fragment}) {
                var keywords=pass.Name=="Forward" ? new[]{"PUNCTUAL_SHADOW_LOW","DIRECTIONAL_SHADOW_LOW","AREA_SHADOW_MEDIUM"} : Array.Empty<string>();
                var result=pass.CompileVariant(stage,keywords,ShaderCompilerPlatform.D3D,BuildTarget.StandaloneWindows64);
                if(!result.Success) throw new Exception(pass.Name+" "+stage+": "+string.Join("\n",result.Messages.Select(x=>x.message)));
                Debug.Log("S17_HAND_D3D_VARIANT_OK "+pass.Name+" "+stage); checkedVariants++;
            }
        }
        if(checkedVariants<2) throw new Exception("No relevant hand passes compiled.");
        Debug.Log("S17_HAND_SHADER_CHECK_OK count="+checkedVariants);
    }
}
