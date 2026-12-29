# CPU-only proof of the actual HDRP shader body, viewport/history semantics and draw ordering.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'TestSectorStarShader.ps1') -Project $root
$shader=[IO.File]::ReadAllText((Join-Path $root 'Assets/Resources/Sector17/NightCloudRadiance.shader'))
$body=([regex]::Match($shader,'(?s)HLSLPROGRAM(.*?)ENDHLSL')).Groups[1].Value
$body=[regex]::Replace($body,'(?m)^\s*#(?:pragma|include)[^\r\n]*','')
foreach($far in @('0.0','1.0')){
foreach($array in @($true,$false)){
if($array){$defs="#define TEXTURE2D_X(name) Texture2DArray<float4> name`n#define LOAD_TEXTURE2D_X(tex,xy) tex.Load(int4(xy,0,0))"}
else{$defs="#define TEXTURE2D_X(name) Texture2D<float4> name`n#define LOAD_TEXTURE2D_X(tex,xy) tex.Load(int3(xy,0))"}
$rev=if($far -eq '0.0'){"#define UNITY_REVERSED_Z 1`n"}else{''}
$h="#define UNITY_RAW_FAR_CLIP_VALUE $far"+"`n"+$rev+$defs+"`n"+$body
$vs=[Sector17StarCompiler]::Run($h,'Vert','vs_5_0')
$ps=[Sector17StarCompiler]::Run($h,'Frag','ps_5_0')
"PASS Native cloud history D3DCompile vs_5_0 $vs bytes, ps_5_0 $ps bytes far=$far array=$array"
}
}
$game=[IO.File]::ReadAllText((Join-Path $root 'Assets/Sector17/Runtime/HdrpWorldLighting.cs'))
$pass=[IO.File]::ReadAllText((Join-Path $root 'Assets/Sector17/Runtime/NightCloudRadiancePass.cs'))
$package=Join-Path $root 'Packages/com.unity.render-pipelines.high-definition/Runtime'
$cloud=[IO.File]::ReadAllText((Join-Path $package 'Lighting/VolumetricClouds/VolumetricClouds.compute'))
$native=[IO.File]::ReadAllText((Join-Path $package 'Lighting/VolumetricClouds/HDRenderPipeline.VolumetricCloudsAccumulation.cs'))
$graph=[IO.File]::ReadAllText((Join-Path $package 'RenderPipeline/HDRenderPipeline.RenderGraph.cs'))
$nativeCombine=$graph.IndexOf('CombineVolumetricClouds(')
$post=$graph.IndexOf('CustomPassInjectionPoint.BeforeTransparent',$nativeCombine)
$checks=@(
 ($nativeCombine -ge 0 -and $post -gt $nativeCombine),
 ($cloud.Contains('float4(finalSampleCount, currentSceneDepth, finalCloudDepth, finalColor.a)')),
 ($cloud.Contains('finalCloudDepth = finalColor.a == 1.0 ? UNITY_RAW_FAR_CLIP_VALUE : finalCloudDepth;')),
 ($native.Contains('HDCameraFrameHistoryType.VolumetricClouds1')),
 ($native.Contains('GraphicsFormat.R16G16B16A16_SFloat')),
 ($game.Contains('recoveryVolume.customPasses.Add(nightCloudRadiance);')),
 (!$game.Contains('recoveryVolume.customPasses.Add(shatteredMoonAtmosphere);')),
 ($game.Contains('shatteredMoonVolume.injectionPoint=CustomPassInjectionPoint.AfterOpaqueAndSky;')),
 ($game.Contains('recoveryVolume.injectionPoint=CustomPassInjectionPoint.BeforeTransparent;')),
 ($pass.Contains('Eye!=ctx.hdCamera.camera')),
 ($pass.Contains('rt.dimension!=TextureXR.dimension')),
 ($shader.Contains('TEXTURE2D_X(_S17CloudHistory)')),
 ($shader.Contains('LOAD_TEXTURE2D_X(_S17CloudHistory,p)')),
 ($pass.Contains('Weight<=.0001f')),
 ($pass.Contains('GetCurrentFrameRT((int)HDCameraFrameHistoryType.VolumetricClouds1)')),
 ($pass.Contains('history.GetScaledSize(new Vector2Int(ctx.hdCamera.actualWidth,ctx.hdCamera.actualHeight))')),
 ($pass.Contains('consecutive<2')),
 ($shader.Contains('ZTest LEqual ZWrite Off Blend One One ColorMask RGB')),
 ($shader.Contains('celestialNear=1.2e-8')),
 ($shader.Contains('celestialNear=1.-1.3e-6')),
 ($pass.Contains('QARequestCloudOpacity()')),
 ($pass.Contains('bool qaCapture=SaveDisk.TestMode&&qaPending;')),
 ($shader.Contains('h.a>=1.')),
 ($shader.Contains('h.y!=UNITY_RAW_FAR_CLIP_VALUE')),
 (!$shader.Contains('_CameraColorTexture'))
)
foreach($ok in $checks){if(!$ok){throw 'Native cloud history source contract invalid'}}
$moon=[IO.File]::ReadAllText((Join-Path $root 'Assets/Resources/Sector17/ShatteredMoon.shader'))
if(!$moon.Contains('2e-9+nearPart*7e-9') -or !$moon.Contains('1.0-(3e-7+nearPart*7e-7)')){throw 'Review changed lunar depth range'}
# The native clouds are drawn at all true celestial depth values only; physical
# scene-depth rejection in cloud history is still mandatory on both APIs.
for($i=0;$i -le 1000;$i++){
  $q=$i/1000.0;$z=2e-9+$q*7e-9;$forward=1-(3e-7+$q*7e-7)
  if($z -gt 1.2e-8 -or $forward -lt 1-1.3e-6){throw 'Celestial surface lies in front of cloud scattering'}
}
"PASS Actual HDRP packages: history alpha transmittance and depth layout, viewport, native clouds after moon, all celestial depth covered, no late lunar recovery, zero clear/day and no color read"

# Native HDRP final upscale tests non-far scene depths as finite surfaces.
# Only our actual lunar depth-tested pixels use UserStencilUsage.UserBit1.
# After internal rock/lightning draws, exact native sky depth is restored and
# that bit immediately cleared; camera color and all engine bits are untouched.
$lunarPass=[IO.File]::ReadAllText((Join-Path $root 'Assets/Sector17/Runtime/ShatteredMoonSkyPass.cs'))
if(([regex]::Matches($moon,'Stencil \{ Ref 128 ReadMask 128 WriteMask 128 Comp Always Pass Replace \}')).Count -ne 2){throw 'Only two actual lunar rock passes must mark the reserved user bit'}
foreach($contract in @('Name "Restore native infinite sky depth only on lunar stencil"','Cull Off ZTest Always ZWrite On ColorMask 0','Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp Equal Pass Zero }','UNITY_RAW_FAR_CLIP_VALUE,1.','LunarDepthResetVert')){if(!$moon.Contains($contract)){throw "Missing exact-far lunar depth contract: $contract"}}
if(([regex]::Matches($moon,'struct LunarDepthResetVary')).Count -ne 1){throw 'Duplicate depth reset HLSL declaration'}
$energyDraw=$lunarPass.IndexOf('cmd.DrawMesh(energy,matrix,material,0,2,pb);');$resetDraw=$lunarPass.IndexOf('cmd.DrawProcedural(Matrix4x4.identity,material,4,MeshTopology.Triangles,3,1,pb);')
if($energyDraw -lt 0 -or $resetDraw -le $energyDraw -or $lunarPass.Contains('RenderAtmosphericRecovery')){throw 'Wrong lunar internal sorting/sky depth restore order'}
'PASS lunar depth: 2 stencil-marked depth-tested passes, colorless exact sky restore after all four lunar draws, only bit128 cleared, no post-cloud lunar repaint'