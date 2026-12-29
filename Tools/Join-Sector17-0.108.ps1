# Sector 17 0.108: reassemble the exact official portable ZIP and installer.
# No download, installation, execution, admin rights, or changes outside this folder.
# Every input and both generated outputs are verified against frozen SHA-256 hashes.
$ErrorActionPreference='Stop'
$dir=$PSScriptRoot
$manifest=ConvertFrom-Json '{"zip":{"sha":"A78EC15908664E97C76161DF4517C25F772C3856C0A9DD3161D550ECE9A517ED","name":"Sector17-Windows-x64.zip","bytes":1158962306},"version":"0.108","setup":{"sha":"E54C342666686ABB7AABF84FC6B8D81543D783CD44FD074A43F1B35666DEF942","name":"Sector17-Setup.exe","bytes":1158985216},"bootstrap":{"sha":"6FEAEE9E32C666805C82094FF3C2849E593640E7DF75A4267517E785CD46576A","name":"Sector17-Setup.bootstrap.bin","bytes":22910,"headerBytes":5060,"tailBytes":17850},"parts":[{"sha":"CF3C4427559BF9383B8CA5F5123F6322D70207A260362720F8BF04FBFA7BA8DC","name":"Sector17-0.108.zip.part01","bytes":400000000},{"sha":"7A04EF44DBE9DD53DE25AC8BF7B95DE9951DD41C2779C6B5F8EE72E1EDF22986","name":"Sector17-0.108.zip.part02","bytes":400000000},{"sha":"EC12CFBE8A4753D27C919D2E8DEB0BEBAC70251BF7E97EAFF561BDA4B1F4AFAC","name":"Sector17-0.108.zip.part03","bytes":358962306}]}'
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
