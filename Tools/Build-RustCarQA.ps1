[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$UnityEditor
)
# The driving range uses only the vehicle, the project HDRP settings and Unity packages.
# Build separately so Unity does not include unrelated Expedition Resources.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$editor = (Resolve-Path -LiteralPath $UnityEditor).Path
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$stage = Join-Path $root "Build/.rustcar-$stamp"
$latest = Join-Path $root 'Build/Latest/RustCar'
$archive = Join-Path $root "Build/Archive/RustCar-$stamp"
$log = Join-Path $root "Logs/RustCar-$stamp.log"
New-Item -ItemType Directory -Path $stage | Out-Null
foreach ($dir in 'Logs','Build/Latest','Build/Archive') {
    New-Item -ItemType Directory -Force -Path (Join-Path $root $dir) | Out-Null
}
foreach ($dir in 'Assets','Assets/Materials','Assets/Scenes','Assets/Models','Assets/Prefabs','Assets/Scripts','Library','Player') {
    New-Item -ItemType Directory -Path (Join-Path $stage $dir) | Out-Null
}
foreach ($entry in 'ProjectSettings','Packages','Assets/Settings','Assets/Settings.meta','Assets/Materials/RustCar','Assets/Materials/RustCar.meta') {
    Copy-Item -LiteralPath (Join-Path $root $entry) -Destination (Join-Path $stage $entry) -Recurse
}
foreach ($entry in 'Models/RustCar.fbx','Prefabs/RustCar.prefab','Scripts/RustCarController.cs','Scenes/RustCarQA.unity') {
    foreach ($suffix in '','.meta') {
        $path = "Assets/$entry$suffix"
        Copy-Item -LiteralPath (Join-Path $root $path) -Destination (Join-Path $stage $path)
    }
}
foreach ($cache in 'Library/ShaderCache','Library/PackageCache') {
    if (Test-Path -LiteralPath (Join-Path $root $cache)) {
        Copy-Item -LiteralPath (Join-Path $root $cache) -Destination (Join-Path $stage $cache) -Recurse
    }
}
$scene = 'Assets/Scenes/RustCarQA.unity'
$guid = (Select-String -Path (Join-Path $stage "$scene.meta") -Pattern '^guid: (\w+)$').Matches.Groups[1].Value
if (!$guid) { throw 'Missing RustCarQA scene GUID' }
@"
%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1045 &1
EditorBuildSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Scenes:
  - enabled: 1
    path: $scene
    guid: $guid
  m_configObjects: {}
"@ | Set-Content -Encoding ascii -LiteralPath (Join-Path $stage 'ProjectSettings/EditorBuildSettings.asset')
$exe = Join-Path $stage 'Player/RustCar.exe'
Write-Host "Building $scene. Log $log"
$argsList = "-batchmode -quit -projectPath `"$stage`" -buildTarget Win64 -buildWindows64Player `"$exe`" -logFile `"$log`""
$proc = Start-Process -FilePath $editor -ArgumentList $argsList -WindowStyle Hidden -Wait -PassThru
if ($proc.ExitCode -ne 0 -or !(Test-Path -LiteralPath $exe) -or !(Test-Path -LiteralPath (Join-Path $stage 'Player/RustCar_Data/level0'))) {
    throw "Unity build failed. Inspect $log"
}
if (Test-Path -LiteralPath $latest) {
    if ((Resolve-Path -LiteralPath $latest).Path -ne $latest -or (Get-Item -LiteralPath $latest).LinkType) {
        throw 'Unexpected RustCar build directory'
    }
    Move-Item -LiteralPath $latest -Destination $archive
}
Move-Item -LiteralPath (Join-Path $stage 'Player') -Destination $latest
Write-Host "Ready $latest/RustCar.exe"
