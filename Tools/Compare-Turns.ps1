<#
.SYNOPSIS
  Offline reports by default. Does not launch Unity or a player without explicit sampled-duty opt-in.
.DESCRIPTION
  An RTX GPU cannot be allocated a strict 30% hardware quota by this script.
  The opt-in mode can observe board utilization and stop its own player on excursions,
  but cannot prevent spikes between driver samples. Use -Logs for a strict no-renderer test.
  See TURN_BUDGET.md for limitations. Legacy -QuarterGPU is not a GPU hardware limit.
#>
[CmdletBinding()]
param(
    [string[]]$Logs,
    [string[]]$CompareDirectories,
    [string[]]$Players,
    [string]$Tag='ab',
    [ValidateRange(1,5)][int]$Passes=1,
    [switch]$Detail,
    [switch]$FullHD,
    [switch]$QuarterGPU,
    [switch]$AllowSampledDuty,
    [ValidateRange(640,8192)][int]$Width,
    [ValidateRange(360,8192)][int]$Height,
    [ValidateSet('dx11','dx12')][string]$Api,
    [ValidateRange(1,10)][int]$TestFps=5
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$resolve={param($name) if([IO.Path]::IsPathRooted($name)){(Resolve-Path -LiteralPath $name).Path}else{(Resolve-Path -LiteralPath (Join-Path $root $name)).Path}}
function Invoke-TraceTool([string]$Name,[string[]]$Arguments){
    & node (Join-Path $PSScriptRoot $Name) @Arguments
    if($LASTEXITCODE -ne 0){throw "$Name failed; no further runs will start"}
}
if(-not $AllowSampledDuty){
    if($Players -or $FullHD -or $QuarterGPU -or $Detail -or $PSBoundParameters.ContainsKey('Width') -or $PSBoundParameters.ContainsKey('Height') -or $PSBoundParameters.ContainsKey('Api') -or $PSBoundParameters.ContainsKey('TestFps')){
        throw 'Not launched: legacy player flags do not authorize a sampled-duty test. No hard 30% per-process GPU limit is available. See TURN_BUDGET.md.'
    }
    if($Logs -and $CompareDirectories){throw 'Use either -Logs or -CompareDirectories'}
    if($Logs){foreach($log in $Logs){Invoke-TraceTool 'TurnTraceReport.mjs' @((& $resolve $log))};return}
    if($CompareDirectories){
        if($CompareDirectories.Count -ne 2){throw 'Provide two completed sampled-duty result directories'}
        Invoke-TraceTool 'CompareTurnEvidence.mjs' @((& $resolve $CompareDirectories[0]),(& $resolve $CompareDirectories[1]));return
    }
    Write-Output 'Offline mode: no player or GPU monitor was launched. Pass -Logs <path/to/player.log> for an existing trace or -CompareDirectories <beforeDir>,<afterDir> for completed evidence. See Tools/TURN_BUDGET.md.'
    return
}

if($Logs -or $CompareDirectories){throw 'Offline arguments cannot be combined with -AllowSampledDuty'}
if($FullHD -or $QuarterGPU){throw 'Legacy -FullHD/-QuarterGPU flags retired: specify original -Width and -Height explicitly without reducing quality.'}
if(-not $Players -or -not $PSBoundParameters.ContainsKey('Width') -or -not $PSBoundParameters.ContainsKey('Height') -or -not $PSBoundParameters.ContainsKey('Api')){
    throw 'Explicit -Players, -Width, -Height and -Api are mandatory in sampled-duty mode.'
}
$executables=@()
foreach($p in $Players){
    $resolved=& $resolve $p
    if(Test-Path -LiteralPath $resolved -PathType Container){$resolved=Join-Path $resolved 'Sector17.exe'}
    $exe=(Resolve-Path -LiteralPath $resolved).Path
    if([IO.Path]::GetFileName($exe) -ine 'Sector17.exe'){throw 'Only Sector17.exe may be tested'}
    # Precheck every player before the first launch, not merely when its turn arrives.
    # WatchTurnBudget also checks canonical Build containment, process exclusivity and binary marker.
    $dll=Join-Path (Split-Path -Parent $exe) 'Sector17_Data/Managed/Assembly-CSharp.dll'
    $bytes=[IO.File]::ReadAllBytes($dll)
    $marker=[Text.Encoding]::Unicode.GetString($bytes)
    # ECMA metadata #US can place a UTF-16 literal at an odd byte offset.
    if(-not $marker.Contains('-sector17-test-fps=') -and -not [Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1).Contains('-sector17-test-fps=')){
        throw 'Unsupported pre-pacing build; nothing launched.'
    }
    $executables+=,$exe
}
Write-Warning 'Sampled board utilization only; NOT a hard 30% GPU cap or an emulation of slower hardware.'
for($pass=1;$pass -le $Passes;$pass++){
    for($i=0;$i -lt $executables.Count;$i++){
        $idx=if($pass%2){$i}else{$executables.Count-1-$i}
        Write-Output "$Tag pass=$pass player=$idx"
        Invoke-TraceTool 'WatchTurnBudget.mjs' @($executables[$idx],"$Width","$Height",$Api,"$TestFps",'--allow-sampled-duty')
    }
}
