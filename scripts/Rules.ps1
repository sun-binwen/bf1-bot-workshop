[CmdletBinding(DefaultParameterSetName='Preview')]
param([Parameter(Mandatory)][string]$Game,
      [Parameter(ParameterSetName='Set')][switch]$Apply,
      [Parameter(ParameterSetName='Undo')][switch]$Restore)
. "$PSScriptRoot\Common.ps1"
$gamePath=(Resolve-Path -LiteralPath $Game).Path
Assert-PlainPath $gamePath
$target="$gamePath\bf1bot_tweaks.ini"
$backup="$target.workshop-default.bak"
$stock='4D25F3C56E99FDA78031F3DD707FB231F35DAAA019C26FB9AEECF6C23E44E634'
$tuned='AEFA16CE64C22A4D484AD898AB79E3A7E7F73C2E020E816A9B00388312642402'
$weapons='ParabellumLMG,U_SmithWesson'
$gadgets='U_FlareGun,U_Incendiary,U_Incendiary_Hero,U_GasGrenade,U_FlareGun_Flash'
"AI-only additions: $weapons / $gadgets"
foreach($p in $target,$backup){
    if((Test-Path -LiteralPath $p) -and ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Linked file'}
}
$digest=(Get-FileHash -LiteralPath $target).Hash
if($digest -notin $stock,$tuned){throw 'Custom settings detected. Merge the listed IDs in the console manually.'}
if(!$Apply -and !$Restore){if($digest -eq $tuned){'Already tuned'}else{'Stock. No changes.'};return}
if(Get-Process -Name bf1,BF1OFFLINE -ErrorAction SilentlyContinue){throw 'Close game first'}
$temp="$target.$([guid]::NewGuid()).tmp"
try{
    if($Restore){
        Assert-Hash $target $tuned
        Assert-Hash $backup $stock
        [IO.File]::Copy($backup,$temp,$false)
        $expected=$stock
    }else{
        if($digest -eq $tuned){'Already tuned';return}
        if(!(Test-Path -LiteralPath $backup)){[IO.File]::Copy($target,$backup,$false)}
        Assert-Hash $backup $stock
        $content=[IO.File]::ReadAllText($backup)
        $content=$content.Replace('ChauchatSMG,MP18',"ChauchatSMG,MP18,$weapons").Replace('banned_gadgets=U_Mortar',"banned_gadgets=U_Mortar,$gadgets")
        [IO.File]::WriteAllText($temp,$content)
        $expected=$tuned
    }
    Assert-Hash $temp $expected
    Assert-Hash $target $digest
    [IO.File]::Replace($temp,$target,"$target.$([guid]::NewGuid()).bak")
    Assert-Hash $target $expected
    'Verified. Reopen the console to reload the game settings.'
}finally{if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp}}
