# Sector 17 0.111: reassemble the exact official portable ZIP and installer.
# No download, installation, execution, admin rights, or changes outside this folder.
# Every input and both generated outputs are verified against frozen SHA-256 hashes.
$ErrorActionPreference='Stop'
$dir=$PSScriptRoot
$manifest=ConvertFrom-Json '{"zip":{"sha":"19AE9FC4D67293F2EF7A913B97907F8D9FAD9770114A3D50B8959D5841B3CBC9","name":"Sector17-Windows-x64.zip","bytes":1216104772},"version":"0.111","setup":{"sha":"D21B53132363359239F5DE3B78C1EBDFA6C0E70D24E4CE4659233443C09B49F9","name":"Sector17-Setup.exe","bytes":1216127488},"bootstrap":{"sha":"E42B1910CAE0783811DF382BF271F0647810EE73321AF12D121E63809FD603F3","name":"Sector17-Setup.bootstrap.bin","bytes":22716,"headerBytes":5060,"tailBytes":17656},"parts":[{"sha":"1CC044E8A4C052071B3DD4DB3AA4C198D0472A791469ED9165CA3B23DCB8D66A","name":"Sector17-0.111.zip.part01","bytes":400000000},{"sha":"09D46C9356392BFB9BD592851DCDF5270A4C49047203BF33C9A38693782E7F45","name":"Sector17-0.111.zip.part02","bytes":400000000},{"sha":"E19A8D08C3F8067FEE2A5EAAAAA7C9CC098F174C6C24056AE2AB3371CDE443C0","name":"Sector17-0.111.zip.part03","bytes":400000000},{"sha":"EB76B849162160729229027BDA6466C9C7099759486B117F953DC2A6B0DD89D4","name":"Sector17-0.111.zip.part04","bytes":16104772}]}'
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
