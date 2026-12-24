# Tests a fresh install and an upgrade in a uniquely named temporary profile folder.
param([string]$Build=(Join-Path $PSScriptRoot '..\Build\Latest'),[switch]$Smoke)
$ErrorActionPreference='Stop'
$buildDir=(Resolve-Path -LiteralPath $Build).Path
$setup=Join-Path $buildDir 'Sector17-Setup.exe'
$zip=Join-Path $buildDir 'Sector17-Windows-x64.zip'
if(!(Test-Path -LiteralPath $setup) -or !(Test-Path -LiteralPath $zip)){throw 'Build an installer and ZIP first.'}
$id=[Guid]::NewGuid().ToString('N');$temp=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
$parent=Join-Path $temp ('Sector17-SetupTest-'+$id);$target=Join-Path $parent 'Game'
if(Test-Path -LiteralPath $parent){throw 'Fixture already exists.'}
function StartSetup {
    $p=Start-Process -FilePath $setup -ArgumentList @('--verify-install',$id) -WindowStyle Hidden -PassThru
    try{if(!$p.WaitForExit(90000)){if(!$p.HasExited -and $p.Path -eq $setup){$p.Kill();$p.WaitForExit()};throw 'Setup timed out'};return $p.ExitCode}finally{$p.Dispose()}
}
try{
    if((StartSetup) -ne 0){throw 'Fixture setup failed.'}
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive=[IO.Compression.ZipFile]::OpenRead($zip);$n=0
    try{
        foreach($e in $archive.Entries){
            $rel=$e.FullName.Replace('/','\');$actual=Get-FileHash -LiteralPath (Join-Path $target $rel) -Algorithm SHA256
            $buildHash=Get-FileHash -LiteralPath (Join-Path $buildDir $rel) -Algorithm SHA256
            $alg=[Security.Cryptography.SHA256]::Create();$stream=$e.Open()
            try{$zipHash=[BitConverter]::ToString($alg.ComputeHash($stream)).Replace('-','')}finally{$stream.Dispose();$alg.Dispose()}
            if($actual.Hash -cne $buildHash.Hash -or $actual.Hash -cne $zipHash){throw ('File mismatch: '+$e.FullName)};$n++
        }
    }finally{$archive.Dispose()}
    if(@(Get-ChildItem -LiteralPath $target -Force -File -Recurse).Count -ne $n+1){throw 'Unexpected files in installed tree.'}
    if($Smoke){
        foreach($mode in @('DX11','DX12')){
            $entry=if($mode -eq 'DX11'){'Sector17.exe'}else{'Sector17-DX12.exe'}
            $flag=if($mode -eq 'DX11'){'-sector17-mainland-only'}else{'-sector17-dxr-only'}
            $log=Join-Path $parent ($mode+'.log');$executable=Join-Path $target $entry
            $argsForGame=@('-batchmode','-sector17-check',$flag,'-screen-fullscreen','0','-screen-width','640','-screen-height','360','-logFile',('"'+$log+'"'))
            if($mode -eq 'DX11'){ $argsForGame=@('-force-d3d11')+$argsForGame }else{ $argsForGame=@($argsForGame|Where-Object { $_ -ne '-batchmode' }) }
            $p=Start-Process -FilePath $executable -WorkingDirectory $target -ArgumentList $argsForGame -WindowStyle Hidden -PassThru
            try{
                if(!$p.WaitForExit(90000)){if(!$p.HasExited -and $p.Path -eq $executable){$p.Kill();$p.WaitForExit()};throw ($mode+' timed out')}
                if($p.ExitCode -ne 0 -or !(Select-String -Quiet -LiteralPath $log -Pattern 'check complete\. Errors: 0')){throw ($mode+' installed player check failed')}
            }finally{$p.Dispose()}
            Select-String -LiteralPath $log -Pattern 'Version:.*Direct3D|Renderer:|inline DXR|check complete\. Errors:'|ForEach-Object {$_.Line}
        }
    }
    $extra=Join-Path $target 'personal-fixture.txt';[IO.File]::WriteAllText($extra,'owned-by-fixture')
    if((StartSetup) -ne 0){throw 'Upgrade failed'}
    $old=@(Get-ChildItem -LiteralPath $parent -Directory|Where-Object {$_.Name -like 'Game.previous-*'})
    if($old.Count -ne 1 -or [IO.File]::ReadAllText((Join-Path $old[0].FullName 'personal-fixture.txt')) -cne 'owned-by-fixture' -or (Test-Path -LiteralPath $extra)){throw 'Upgrade did not preserve the previous installation'}
    $marker=Join-Path $target '.sector17-installation';[IO.File]::Delete($marker)
    if((StartSetup) -eq 0 -or !(Test-Path -LiteralPath (Join-Path $target 'Sector17.exe'))){throw 'Setup accepted or damaged an unrecognized target'}
    "PASS: $n installed files match game and ZIP SHA-256; upgrade retained previous installation; unknown target refused."
}finally{
    if(Test-Path -LiteralPath $parent){
        $resolved=(Resolve-Path -LiteralPath $parent).Path
        if($resolved -ne (Join-Path $temp ('Sector17-SetupTest-'+$id)) -or (Split-Path -Parent $resolved) -ne $temp){throw 'Unsafe fixture cleanup path'}
        $items=@(Get-Item -LiteralPath $resolved -Force)+@(Get-ChildItem -LiteralPath $resolved -Force -Recurse)
        if(@($items|Where-Object {($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0}).Count){throw 'Refuse cleanup with reparse points'}
        Remove-Item -LiteralPath $resolved -Force -Recurse
    }
}
