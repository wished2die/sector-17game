# CPU test of the actual production time conversion, no GPU or Unity player.
param([string]$UnityData)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$runtime=Join-Path $root 'Assets/Sector17/Runtime'
if(!$UnityData){
 $version=([regex]::Match((Get-Content -Raw (Join-Path $root 'ProjectSettings/ProjectVersion.txt')),'m_EditorVersion:\s*(\S+)')).Groups[1].Value
 $UnityData=Join-Path $env:LOCALAPPDATA ("Programs/Unity/Hub/Editor/"+$version+"/Editor/Data")
}
$dotnet=Join-Path $UnityData 'NetCoreRuntime/dotnet.exe'
$csc=Join-Path $UnityData 'DotNetSdkRoslyn/csc.dll'
$framework=Get-ChildItem (Join-Path $UnityData 'NetCoreRuntime/shared/Microsoft.NETCore.App') -Directory | Sort-Object Name -Descending | Select-Object -First 1
$qa=Join-Path ([IO.Path]::GetTempPath()) ('Sector17-world-clock-'+[guid]::NewGuid().ToString('N'))
New-Item $qa -ItemType Directory|Out-Null
$morning=Get-Content -Raw (Join-Path $runtime 'RustMorningLight.cs')
$dawn=([regex]::Match($morning,'Dawn\s*=\s*(\.[0-9]+f)')).Groups[1].Value
if(!$dawn -or $morning -notmatch 'SunriseFraction\s*=\s*Dawn'){throw 'Review changed sunrise definition before running'}
$stub=Join-Path $qa 'Sunrise.cs';[IO.File]::WriteAllText($stub,"namespace Sector17 { internal static class RustMorningLight { internal const float SunriseFraction=$dawn; } }")
$exe=Join-Path $qa 'Clock.dll'
$refs=@('System.Private.CoreLib.dll','System.Runtime.dll','System.Console.dll'|ForEach-Object {'-r:'+(Join-Path $framework.FullName $_)})
& $dotnet $csc '-nologo' '-nostdlib+' '-target:exe' ('-out:'+$exe) $refs (Join-Path $runtime 'WorldDayClock.cs') $stub (Join-Path $PSScriptRoot 'TestWorldDayClock.cs')
if($LASTEXITCODE -ne 0){throw 'C# compile failed'}
@{runtimeOptions=@{tfm='net6.0';framework=@{name='Microsoft.NETCore.App';version=$framework.Name}}}|ConvertTo-Json -Depth 4 | Set-Content (Join-Path $qa 'Clock.runtimeconfig.json') -Encoding utf8
& $dotnet $exe
if($LASTEXITCODE -ne 0){throw 'WorldDayClock test failed'}
$game=Get-Content -Raw (Join-Path $runtime 'SectorGame.cs')
$survival=Get-Content -Raw (Join-Path $runtime 'ContinuousSurvival.cs')
$lan=Get-Content -Raw (Join-Path $runtime 'LanMultiplayer.cs')
$console=Get-Content -Raw (Join-Path $runtime 'TestConsole.cs')
foreach($condition in @(
 ($game -match 'ShiftLength\s*=\s*WorldDayClock.LegacyUnits'),
 ($game -match 'clockDt=Time.unscaledDeltaTime\*Time.timeScale'),
 ($game -match 'if\(freezeSimulation\)return;'),
 ($game -match 'if\(!lanGuestWorld\)\s*\{\s*int crossed=worldDayClock.Advance'),
 ($game -match 'clock = state.hasSavedWorldClock\?Mathf.Repeat\(state.savedWorldClock,ShiftLength\):115'),
 ($survival -match 'state.savedWorldClock=Mathf.Repeat\(clock,ShiftLength\)'),
 ($lan -match 'clock=lan.World.Clock;state.shifts=lan.World.Shifts;'),
 ($console -match 'clock=ShiftLength\*\(minutes/1440f\);')
)){if(!$condition){throw 'Legacy save, authority, pause or real-time route contract changed'}}
'WORLD_DAY_CLOCK_INTEGRATION_SOURCE_PASS'
