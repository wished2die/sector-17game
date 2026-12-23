# Read-only check of key resources in Unity 6000.0.85f2 / HDRP 17.0.4.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$PackageRoot)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $PackageRoot).ProviderPath
$identity = Get-Content -LiteralPath (Join-Path $root 'package.json') -Raw | ConvertFrom-Json
if ($identity.name -ne 'com.unity.render-pipelines.high-definition' -or $identity.version -ne '17.0.4') {
    throw 'Expected the official com.unity.render-pipelines.high-definition package, version 17.0.4.'
}
$expected = @{
    'Runtime/RenderPipeline/Raytracing/Shaders/IndirectDiffuse/RayTracingIndirectDiffuse_APVL1.raytrace' = 'b2ddf61151d99215706cbac9dd3915f5e955c6018c6cede1ffaa8d431d1d7629'
    'Runtime/RenderPipeline/Raytracing/Shaders/IndirectDiffuse/RayTracingIndirectDiffuse_APVL1.raytrace.meta' = '9d7723f64c9cc104f6eeed5eb610907807a0e0426837877b1b478d42c794eb0c'
    'Runtime/RenderPipeline/Raytracing/Shaders/IndirectDiffuse/RayTracingIndirectDiffuse_APVL2.raytrace' = '680a4f917f7fd6a2ffd6845253224ea22c00b0da1f3b840df61b2af8ee5cb8b3'
    'Runtime/RenderPipeline/Raytracing/Shaders/IndirectDiffuse/RayTracingIndirectDiffuse_APVL2.raytrace.meta' = '8a193295bb9fb03eec35b38fb3236f95fa8759720aeb6b30581fa9b9daf96aaa'
    'Runtime/RenderPipeline/Raytracing/Shaders/IndirectDiffuse/RayTracingIndirectDiffuse_APVOff.raytrace' = 'c1f41087ffe3412c296b8c1f086befb4f1869710be190093578bf43cea8de68c'
    'Runtime/RenderPipeline/Raytracing/Shaders/IndirectDiffuse/RayTracingIndirectDiffuse_APVOff.raytrace.meta' = '71ef9bbad238e4bb62a64d535b988af48e4b4de01c7a26581e1b1819e3ca935b'
    'Runtime/RenderPipeline/Raytracing/Shaders/Denoising/ReBlur/ReBlur_TemporalAccumulation.compute.meta' = '220880c8d1f45d382f1afeac93eb268b6b8498b889488c895e210f427f2f200a'
    'Runtime/RenderPipeline/Raytracing/Shaders/Denoising/ReBlur/ReBlur_TemporalStabilization.compute.meta' = 'bdd7f7095c71ee5614c3457e6199c226c9614d6409adca2222f4a68f1eaf0bdd'
    'Editor/VFXGraph/Shaders/Templates/PlanarPrimitive/DXR/Unlit/RayTracingInputStructure.template.meta' = '11faf51123f4fc78bf42fa156b34e0855defd3f874a0bdf65e148fc7d20124cd'
    'Runtime/RenderPipelineResources/ShaderGraph/AutodeskInteractiveTransparent.ShaderGraph' = '92999c6fa2498c45012b81b9cc0ab1d4eed93a10fb98558c5c597467f4495f80'
}
$bad = @()
foreach ($item in $expected.GetEnumerator()) {
    $file = Join-Path $root $item.Key
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { $bad += "Missing: $($item.Key)"; continue }
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $item.Value) { $bad += "Changed: $($item.Key)" }
}
if ($bad.Count) { throw ("HDRP package is incomplete or modified. See README.md. " + ($bad -join '; ')) }
Write-Output ("HDRP 17.0.4: verified {0} key resources and import metadata." -f $expected.Count)
