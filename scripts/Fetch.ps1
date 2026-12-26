param([string]$Profile='sentry-s1-ab',[switch]$Download)
. "$PSScriptRoot\Common.ps1"
$recipe=Get-Recipe $Profile
Assert-PlainPath $Cache
if($Download){
    [IO.Directory]::CreateDirectory($Cache)|Out-Null
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
}
foreach($name in $recipe.inputs){
    $row=$Files | Where-Object file -eq $name
    if(!$row -or [IO.Path]::GetFileName($name) -ne $name){throw "Unknown file $name"}
    $path=Join-Path $Cache $name
    if(Test-Path -LiteralPath $path){Assert-Hash $path $row.sha256; "OK      $name";continue}
    if(!$row.url){
        if($name -eq 'BF1-Player-Elite-Menu.fbmod'){"GENERATE $name (Prepare.ps1 -ExportElite -Game <offline copy>)"}
        elseif($row.PSObject.Properties['page']){"MANUAL  $name $($row.page) (verify with Import.ps1)"}
        else{"MANUAL  $name (only for initial MSK setup, see docs/upstream/README.md)"}
        continue
    }
    if(!$Download){"PLAN    $name $($row.url)";continue}
    $uri=[uri]$row.url
    if($uri.Scheme -ne 'https' -or $uri.Host -notin 'github.com','raw.githubusercontent.com','api.nuget.org','codeload.github.com'){throw 'Untrusted URL'}
    $temp="$path.$([guid]::NewGuid()).part"
    try {
        . "$PSScriptRoot\Transfer.ps1"
        Save-Archive $row $temp
        Assert-Hash $temp $row.sha256
        [IO.File]::Move($temp,$path)
        "SAVED   $name"
    } finally {if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp}}
}
