param([switch]$Extract,[string]$Game,[switch]$ExportElite)
. "$PSScriptRoot\Common.ps1"
. "$PSScriptRoot\Toolchain.ps1"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tools="$Root\.local\tools"
Assert-PlainPath $tools
$ai='BF1BOT-AI-Patch-v0.5.21-win-x64'
if($Extract){
    foreach($name in $ai,'FrostyEditor','FrostyModManager'){
        $to="$tools\$name"
        if(Test-Path -LiteralPath $to){throw "Already exists: $to. Do not merge installations."}
        Expand-Input "$name.zip" $to
        "Extracted $to"
    }
}
if($ExportElite){
    if(!$Game){throw 'Specify -Game'}
    $gamePath=(Resolve-Path -LiteralPath $Game).Path
    Assert-Game $gamePath
    Assert-PlainPath $Cache
    $destination="$Cache\BF1-Player-Elite-Menu.fbmod"
    if(Test-Path -LiteralPath $destination){ Get-InputFile 'BF1-Player-Elite-Menu.fbmod'; return }
    # Invoke a freshly verified copy of the upstream resource exporter only.
    $run="$Root\.local\elite-$([guid]::NewGuid().ToString('N'))"
    Expand-Input "$ai.zip" "$run\ai"
    Expand-Input 'FrostyEditor.zip' "$run\editor"
    $helpers=@(Get-ChildItem -LiteralPath "$run\ai" -Recurse -Filter BF1ElitePrepare.exe -File)
    if($helpers.Count -ne 1){throw 'Unexpected AI package layout'}
    & $helpers[0].FullName --frosty "$run\editor\FrostyEditor" --game $gamePath --output "$run\output" *> "$run\export.log"
    if($LASTEXITCODE){Get-Content -LiteralPath "$run\export.log" -Tail 10;throw "Elite export failed: $run"}
    $name='BF1-Player-Elite-Menu.fbmod'
    Assert-Hash "$run\output\$name" ($Files|Where-Object file -eq $name).sha256
    [IO.File]::Copy("$run\output\$name",$destination,$false)
    "Verified $destination"
}
if(!$Extract -and !$ExportElite){'Choose -Extract (no install) or -ExportElite -Game <offline copy>.'}
