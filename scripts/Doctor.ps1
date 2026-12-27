param([string]$Game,[string]$Profile='sentry-s1-ab',[string]$Pack,[switch]$Json,[switch]$RequireReady)
. "$PSScriptRoot\Common.ps1"
$recipe=Get-Recipe $Profile
$issues=[Collections.Generic.List[string]]::new()
$runtime=Get-Content -LiteralPath "$Root\manifests\runtime.json" -Raw -Encoding UTF8|ConvertFrom-Json
$found=@()
if(!$Game){
    $candidates=@("$env:ProgramFiles\EA Games\Battlefield 1","$([Environment]::GetFolderPath('ProgramFilesX86'))\Steam\steamapps\common\Battlefield 1")
    foreach($key in 'HKLM:\SOFTWARE\EA Games\Battlefield 1','HKLM:\SOFTWARE\WOW6432Node\EA Games\Battlefield 1','HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 1238840'){
        foreach($prop in 'Install Dir','InstallLocation'){
            try{$v=Get-ItemPropertyValue -LiteralPath $key -Name $prop -ErrorAction Stop}catch{continue}
            if($v){$candidates+=$v}
        }
    }
    $found=@($candidates|Where-Object{Test-Path -LiteralPath "$_\bf1.exe"}|Select-Object -Unique)
    $issues.Add('Choose a separate offline copy with -Game. Never patch the platform install.')
}
if(![Environment]::Is64BitProcess){$issues.Add('Use 64-bit PowerShell')}
try{$release=Get-ItemPropertyValue -LiteralPath 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release -ErrorAction Stop}catch{$release=0}
if($recipe.mods.Count -and (!$release -or $release -lt 528040)){$issues.Add('Need .NET Framework 4.8 or later')}
$resources=@()
foreach($name in $recipe.inputs){
    $state=if(Test-Path -LiteralPath "$Cache\$name"){
        try{$null=Get-InputFile $name;'verified'}catch{'mismatch'}
    }elseif(($Files|Where-Object file -eq $name).url){'download'}elseif($name -like '*.fbmod'){'export'}else{'manual'}
    $resources+=[pscustomobject]@{file=$name;state=$state}
}
if($Game){
    try{
        $directory=Get-Item -LiteralPath $Game -Force -ErrorAction Stop
        if($directory.PSProvider.Name -ne 'FileSystem' -or !$directory.PSIsContainer){
            $issues.Add("Game path is not a directory: $Game")
            $Game=$null
        }else{$Game=$directory.FullName}
    }catch{
        $issues.Add("Game path not found or inaccessible: $Game")
        $Game=$null
    }
}
if($Game){
    Assert-PlainPath $Game

    foreach($item in $runtime.PSObject.Properties){
        $file=$item.Name
        if($file -eq 'bf1bot.dll' -and $Profile -eq 'vanilla'){$file='dinput8.dll'}
        elseif($file -eq 'dinput8.dll' -and $Profile -eq 'vanilla'){continue}
        $target=Join-Path $Game $file
        try{
            if(!(Test-Path -LiteralPath $target -PathType Leaf -ErrorAction Stop)){
                $issues.Add("Missing file: $file")
            }elseif((Get-FileHash -LiteralPath $target -Algorithm SHA256 -ErrorAction Stop).Hash -ne $item.Value){
                $issues.Add("SHA256 mismatch: $file")
            }
        }catch{$issues.Add("Unreadable file: $file")}
    }
    if($Profile -ne 'vanilla'){
        foreach($name in 'bf1bot_patches.txt','bf1bot_spot.ini','bf1bot_tweaks.ini'){
            $local=Join-Path $Game $name
            if(!(Test-Path -LiteralPath $local -PathType Leaf) -or (Get-Item -LiteralPath $local).Length -eq 0){$issues.Add("Missing or empty AI file: $name")}
        }
        $version="$Game\bf1bot_patch_version.txt"
        if(!(Test-Path -LiteralPath $version) -or !(Select-String -LiteralPath $version -Pattern '^version=0\.5\.21\s*$' -Quiet)){$issues.Add('AI version mismatch')}
    }
    if($recipe.mods.Count){
        if(!$Pack){
            $Pack="BF1Workshop-$Profile"
            if($Profile -eq 'sentry-s1-ab'){
                $Pack='BF1Workshop-AB5'
                if(!(Test-Path -LiteralPath "$Game\ModData\$Pack") -and
                   (Test-Path -LiteralPath "$Game\ModData\BF1Bot-Verdun-S1-AB" -PathType Container)){
                    $Pack='BF1Bot-Verdun-S1-AB'
                }
            }
        }
        if($Pack -notmatch '^[a-z0-9_-]{1,128}$'){throw 'Invalid pack name'}
        $path="$Game\ModData\$Pack"
        Assert-PlainPath $path
        $checks=@('Data\layout.toc','Patch\layout.toc','Patch\mods.json')
        if(Test-Path -LiteralPath "$Game\Patch\initfs_win32"){$checks+='Patch\initfs_win32'}
        if((Test-Path -LiteralPath "$Game\Update" -PathType Container) -and !(Test-Path -LiteralPath "$path\Update" -PathType Container)){$issues.Add('Missing Update link')}
        foreach($relative in $checks){
            if(!(Test-Path -LiteralPath "$path\$relative" -PathType Leaf) -or (Get-Item -LiteralPath "$path\$relative").Length -eq 0){$issues.Add("Missing deployment file: $relative")}
        }
        if(Test-Path -LiteralPath "$path\Patch\layout.toc" -PathType Leaf){
            try{
                $bytes=[IO.File]::ReadAllBytes("$path\Patch\layout.toc")
                $hits=[regex]::Matches([Text.Encoding]::ASCII.GetString($bytes),"\x08head\x00")
                if($hits.Count -ne 1 -or $bytes.Length -lt ($hits[0].Index+10) -or [BitConverter]::ToInt32($bytes,$hits[0].Index+6) -ne 1386013){
                    $issues.Add('Unexpected deployed head')
                }
            }catch{$issues.Add('Unreadable deployed layout')}
        }
        if(Test-Path -LiteralPath "$path\Patch\mods.json"){
            try{
                $rows=Get-Content -LiteralPath "$path\Patch\mods.json" -Raw -Encoding UTF8|ConvertFrom-Json
                $rows=@($rows)
                if($rows.Count -ne $recipe.mods.Count){throw 'Count mismatch'}
                for($i=0;$i -lt $rows.Count;$i++){
                    if(!$rows[$i].name -or $rows[$i].file_name -ne $recipe.mods[$i].file_name -or $rows[$i].version -ne $recipe.mods[$i].version){throw 'Order or version mismatch'}
                }
            }catch{$issues.Add('Invalid mods.json, load order or versions')}
        }
    }
}
$result=[pscustomobject]@{profile=$Profile;pack=$Pack;detected=$found;runtimeFilesMatch=($issues.Count -eq 0);issues=$issues.ToArray();inputs=$resources;gameplay='untested'}
if($Json){$result|ConvertTo-Json -Depth 5}else{$result|Format-List profile,pack,detected,runtimeFilesMatch,gameplay;$issues;$resources|Format-Table -AutoSize}
if($RequireReady -and $issues.Count){throw ("Runtime checks failed: " + ($issues -join ", "))}
