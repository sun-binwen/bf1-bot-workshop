$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
function Check-Condition($Condition,[string]$Message){
    if(!$Condition){throw $Message}
}
function Expect-Rejection([scriptblock]$Call){
    $blocked=$false
    try{& $Call | Out-Null}catch{$blocked=$true}
    Check-Condition $blocked 'Unsafe input accepted'
}
Push-Location -LiteralPath $root
try{
    . "$root\scripts\Common.ps1"
    $dirs=@(Get-ChildItem -LiteralPath $root -Force | Where-Object Name -notin '.git','.local')
    $all=@(foreach($item in $dirs){
        if($item.PSIsContainer){Get-ChildItem -LiteralPath $item.FullName -Recurse -Force -File}else{$item}
    })
    foreach($file in $all){
        Check-Condition ($file.Extension -in '.md','.json','.ps1','.cs','.csproj','.txt','.yml','.gitignore','.gitattributes','' ) "Unexpected file: $file"
        Check-Condition ($file.Name -notmatch '^(config|license_cache)\.txt') 'Private files in release'
        $content=[IO.File]::ReadAllText($file.FullName)
        Check-Condition (!$content.Contains([char]0)) "Binary: $file"
        if($file.Extension -eq '.ps1'){
            $errors=$null
            $null=[Management.Automation.Language.Parser]::ParseFile($file.FullName,[ref]$null,[ref]$errors)
            Check-Condition (!$errors) "Syntax: $file $errors"
        }
        if($file.Extension -eq '.json'){ $null=ConvertFrom-Json -InputObject $content }
        if($file.Extension -eq '.md'){
            foreach($m in [regex]::Matches($content,'\]\(([^)\s]+)\)')){
                $path=$m.Groups[1].Value.Split('#')[0]
                if(!$path -or $path -match '^https://'){continue}
                $resolved=[IO.Path]::GetFullPath((Join-Path $file.DirectoryName $path))
                Check-Condition ($resolved.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $resolved)) "Broken link: $file -> $path"
            }
        }
    }
    Check-Condition ($Files.Count -eq 10) 'Dependency count'
    foreach($file in $Files){
        Check-Condition ($file.sha256 -cmatch '^[0-9A-F]{64}$' -and $file.file -match '^[a-z0-9_.-]+$') 'Bad dependency'
        if($file.url){Check-Condition ($file.url -match '^https://' -and $file.bytes -gt 0) 'Invalid URL or length'}
    }
    $catalog=Get-Content manifests\inventory.txt
    $names=@($catalog|ForEach-Object{Check-Condition ($_ -cmatch '^\S+\.fbmod \d+ [A-F0-9]{64}$') "Invalid inventory: $_";($_ -split ' ')[0]})
    $profiles=Get-ChildItem profiles -Directory
    Check-Condition ($profiles.Count -eq 13 -and $names.Count -eq 14) 'Catalog size'
    foreach($dir in $profiles){
        $p=Get-Recipe $dir.Name
        foreach($name in $p.inputs){Check-Condition ($name -in $Files.file) "Unknown input $name"}
        $ordered=@($p.mods | ForEach-Object file_name)
        foreach($name in $ordered){ Check-Condition ($name -in $names) "Unknown mod $name" }
        Check-Condition (@($ordered|Select-Object -Unique).Count -eq $ordered.Count) 'Duplicate output'
        if($p.id -eq 'sentry-s1-ab'){
            $ab=Get-Content manifests\ab5.txt
            Check-Condition ($ab.Count -eq 4) 'AB.5 package count'
            for($i=0;$i -lt 4;$i++){Check-Condition (($ab[$i] -split ' ')[0] -eq $ordered[$i] -and $ab[$i] -cin $catalog) 'AB.5 order'}
        }
    }
    $result=& .\scripts\Doctor.ps1 -Json|ConvertFrom-Json
    Check-Condition (!$result.runtimeFilesMatch -and $result.gameplay -eq 'untested') 'False success without game'
    Expect-Rejection {Get-Recipe '..\ai'}
    Expect-Rejection {Assert-Hash "$root\README.md" ('0'*64)}
    Expect-Rejection {& .\scripts\Build.ps1 -Game $root}
    Expect-Rejection {& .\scripts\Deploy-AB5.ps1 -Game $root -Build $root -Apply}
    Expect-Rejection {& .\scripts\Doctor.ps1 -Game $root -Pack '..\unsafe'}
    "PASS: $($all.Count) files, 13 profiles, 14 mods, 10 inputs, local links and negative checks."
}finally{Pop-Location}
