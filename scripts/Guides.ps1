param([string]$OriginalZip)
. "$PSScriptRoot\Common.ps1"
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$folder="$Root\.local\guides"
Assert-PlainPath $folder
[IO.Directory]::CreateDirectory($folder)|Out-Null
function Copy-Guide($Archive,[string]$Name,[string]$Output){
    $entries=@($Archive.Entries|Where-Object Name -eq $Name)
    if($entries.Count -ne 1 -or $entries[0].Length -gt 1MB){throw "Missing or ambiguous guide: $Name"}
    $source=$entries[0].Open()
    try{
        $memory=[IO.MemoryStream]::new()
        $source.CopyTo($memory)
        $path=Join-Path $folder $Output
        if(Test-Path -LiteralPath $path){
            $memory.Position=0
            Assert-Hash $path (Get-FileHash -InputStream $memory).Hash
        }else{
            $target=[IO.File]::Open($path,'CreateNew','Write','None')
            try{$memory.WriteTo($target)}finally{$target.Dispose()}
        }
        $path
    }finally{$source.Dispose()}
}
$msk='BF1BOT_3779779_Pre-Alpha_v0.3.zip'
if(!$OriginalZip){$OriginalZip=Join-Path $Cache $msk}
if(Test-Path -LiteralPath $OriginalZip){
    Assert-Hash $OriginalZip ($Files|Where-Object file -eq $msk).sha256
    $z=[IO.Compression.ZipFile]::Open((Resolve-Path -LiteralPath $OriginalZip).Path,[IO.Compression.ZipArchiveMode]::Read,[Text.Encoding]::GetEncoding(936))
    try{Copy-Guide $z ('_'+[char]0x8bf4+[char]0x660e+'.txt') 'MSK-v0.3.txt'}finally{$z.Dispose()}
}else{'MSK archive absent. See docs/upstream/README.md'}
$ai='BF1BOT-AI-Patch-v0.5.21-win-x64.zip'
if(Test-Path -LiteralPath "$Cache\$ai"){
    $z=[IO.Compression.ZipFile]::OpenRead((Get-InputFile $ai))
    try{
        Copy-Guide $z '新手请先看.txt' 'AI-quickstart.txt'
        Copy-Guide $z '安装与回退说明.txt' 'AI-install-rollback.txt'
    }finally{$z.Dispose()}
}else{'AI archive absent. See docs/upstream/README.md'}
