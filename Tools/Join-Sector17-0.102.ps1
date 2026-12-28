# Sector 17 0.102: reassemble the exact official portable ZIP and installer.
# No download, installation, execution, admin rights, or changes outside this folder.
# Every input and both generated outputs are verified against frozen SHA-256 hashes.
$ErrorActionPreference='Stop'
$dir=$PSScriptRoot
$manifest=ConvertFrom-Json '{"zip":{"sha":"67E055DEFC4E0D6D25CDAE24851F279C2C500ABC71C8DD2CD5D7D39C7CC87C21","name":"Sector17-Windows-x64.zip","bytes":1140875495},"version":"0.102","setup":{"sha":"28EE8C0C8E73AEADBB9CDB396C3664614286DF95AB2B6099C139A10B97303A55","name":"Sector17-Setup.exe","bytes":1140898304},"bootstrap":{"sha":"289FA8E9E1FC29808DB6662534A17D3378D1D53B0D0E265B4CD5F5229F7D7672","name":"Sector17-Setup.bootstrap.bin","headerBytes":5060,"bytes":22809,"tailBytes":17749},"parts":[{"sha":"D12C921E282296233C00AB68256428A0C3489EF4701CA8E9510FD602231BF08B","name":"Sector17-0.102.zip.part01","bytes":400000000},{"sha":"F1EDDA9137E00F7AB8F2F70CF654F5435FF08035679390A2E8E62355449AE03B","name":"Sector17-0.102.zip.part02","bytes":400000000},{"sha":"3B281E670A7DFB20085691F5D255E87BF942BB8038597D087645488C515D41E8","name":"Sector17-0.102.zip.part03","bytes":340875495}]}'
function Assert-ExactFile($path,$entry){
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw ('Missing file: '+$entry.name)}
    if((Get-Item -LiteralPath $path).Length -ne $entry.bytes){throw ('Incorrect size: '+$entry.name)}
    if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -cne $entry.sha){throw ('Incorrect SHA-256: '+$entry.name)}
}
$zip=Join-Path $dir $manifest.zip.name
$setup=Join-Path $dir $manifest.setup.name
$zipTmp=$zip+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
$setupTmp=$setup+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
try{
    foreach($part in $manifest.parts){Assert-ExactFile (Join-Path $dir $part.name) $part}
    $boot=Join-Path $dir $manifest.bootstrap.name
    Assert-ExactFile $boot $manifest.bootstrap
    if(Test-Path -LiteralPath $zip){Assert-ExactFile $zip $manifest.zip}else{
        $writer=[IO.File]::Open($zipTmp,[IO.FileMode]::CreateNew)
        try{foreach($part in $manifest.parts){$reader=[IO.File]::OpenRead((Join-Path $dir $part.name));try{$reader.CopyTo($writer,1048576)}finally{$reader.Dispose()}}}finally{$writer.Dispose()}
        Assert-ExactFile $zipTmp $manifest.zip
        Move-Item -LiteralPath $zipTmp -Destination $zip
    }
    if(Test-Path -LiteralPath $setup){Assert-ExactFile $setup $manifest.setup}else{
        $bytes=[IO.File]::ReadAllBytes($boot)
        $writer=[IO.File]::Open($setupTmp,[IO.FileMode]::CreateNew)
        try{$writer.Write($bytes,0,$manifest.bootstrap.headerBytes);$reader=[IO.File]::OpenRead($zip);try{$reader.CopyTo($writer,1048576)}finally{$reader.Dispose()};$writer.Write($bytes,$manifest.bootstrap.headerBytes,$manifest.bootstrap.tailBytes)}finally{$writer.Dispose()}
        Assert-ExactFile $setupTmp $manifest.setup
        Move-Item -LiteralPath $setupTmp -Destination $setup
    }
    Write-Host 'PASS: Both original files verified by SHA-256. Nothing has been installed.'
    Write-Host $zip
    Write-Host $setup
}finally{
    foreach($tmp in @($zipTmp,$setupTmp)){if(Test-Path -LiteralPath $tmp -PathType Leaf){Remove-Item -LiteralPath $tmp -Force}}
}
