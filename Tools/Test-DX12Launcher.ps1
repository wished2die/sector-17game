# Windows functional checks for the actual shipped launcher; no game settings or saves.
param([string]$Launcher=(Join-Path $PSScriptRoot '..\Build\Latest\Sector17-DX12.exe'))
$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ('Sector 17 DX12 '+[Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($root)
$launcherCopy=Join-Path $root 'Sector17-DX12.exe'
Copy-Item -LiteralPath $Launcher -Destination $launcherCopy
# Keep the fixture 7-bit on disk for both Windows PowerShell 5 and pwsh.
$utf8=New-Object Text.UTF8Encoding($false)
$source=Join-Path $root 'probe.cs'
$player=Join-Path $root 'Sector17.exe'
$report=Join-Path $root 'probe.txt'
$csc=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$cases=@('', 'A B', 'C:\end of path\', 'a"b', '\\\"', '&!%PATH% ^|<>', ([string][char]0x0417+'ona'), 'plain')
function Q([string]$s){return '"'+[regex]::Replace([regex]::Replace($s,'(\\*)"','$1$1\"'),'(\\+)$','$1$1')+'"'}
function Run([string[]]$a) {
 $info=New-Object Diagnostics.ProcessStartInfo
 $info.FileName=$launcherCopy;$info.UseShellExecute=$false;$info.WorkingDirectory=[IO.Path]::GetTempPath()
 $info.Arguments=($a|ForEach-Object {Q $_}) -join ' '
 $p=[Diagnostics.Process]::Start($info)
 try{if(!$p.WaitForExit(10000)){throw 'Launcher timed out'};return $p.ExitCode}finally{$p.Dispose()}
}
try {
 if((Run @('-batchmode')) -ne 2){throw 'Missing player exit code'}
 [IO.File]::WriteAllText($source,'using System;using System.IO;using System.Linq;using System.Text;class P{static int Main(string[] a){File.WriteAllLines("probe.txt",new[]{Environment.CurrentDirectory}.Concat(a).Select(x=>Convert.ToBase64String(Encoding.UTF8.GetBytes(x))).ToArray());return 37;}}',$utf8)
 & $csc /nologo /target:winexe ("/out:"+$player) $source
 if($LASTEXITCODE){throw 'Probe compiler failed'}
 if((Run (@('-batchmode')+$cases)) -ne 37){throw 'Child exit code was lost'}
 $actual=@([IO.File]::ReadAllLines($report)|ForEach-Object {[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($_))})
 $expected=@($root,'-force-d3d12','-batchmode')+$cases
 if($actual.Length -ne $expected.Length){throw 'Argument count mismatch'}
 for($i=0;$i -lt $expected.Length;$i++){if($actual[$i] -cne $expected[$i]){throw ("Argument or working-directory mismatch: "+$i)}}
 if((Run @('-batchmode','-force-d3d11')) -ne 2){throw 'Contradictory renderer switch was accepted'}
 'PASS: missing player, GUI launcher startup, different cwd, DX12 flag, 8 exact argv cases, child exit and renderer conflict.'
}finally{
 foreach($path in @($report,$player,$source,$launcherCopy)){if([IO.File]::Exists($path)){[IO.File]::Delete($path)}}
 [IO.Directory]::Delete($root,$false)
}
