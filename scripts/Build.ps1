param([Parameter(Mandatory)][string]$Game,[string]$Profile='sentry-s1-ab')
. "$PSScriptRoot\Common.ps1"
. "$PSScriptRoot\Toolchain.ps1"
$recipe=Get-Recipe $Profile
if(!$recipe.mods.Count){throw 'Use docs/getting-started for MSK or AI. No Frosty build needed.'}
$gamePath=(Resolve-Path -LiteralPath $Game).Path
Assert-Game $gamePath
Assert-PlainPath $Cache
foreach($name in $recipe.inputs){
    if($name -notin 'BF1BOT_3779779_Pre-Alpha_v0.3.zip','BF1BOT-AI-Patch-v0.5.21-win-x64.zip','FrostyModManager.zip'){
        $null=Get-InputFile $name
    }
}
$run="$Root\.local\build-$([guid]::NewGuid().ToString('N'))"
$e="$run\editor"
$out="$run\output"
$names=@($recipe.mods | ForEach-Object file_name)
$oldGame=$env:BF1_WORKSHOP_GAME
$oldStage=$env:AB_STAGE
$oldWorkers=$env:COMPlus_ThreadPool_ForceMaxWorkerThreads
$step=0
function Invoke-Exporter([string]$Program,[string[]]$Arguments){
    $script:step++
    $log="$run\$step-$Program.log"
    "[$step] $Program -> $log"
    & "$e\$Program.exe" @Arguments > $log 2> "$log.err"
    if($LASTEXITCODE -ne 0){Get-Content -LiteralPath "$log.err" -Tail 10;throw "Failed: $log"}
}
function Compile-Mod([string]$Name,[string]$Folder='common') {
    Build-Program $run $Name "$Root\mods\$Folder\$Name.cs" -Bundle:($Name -like 'Export*')
}
"Build directory: $run"
[IO.Directory]::CreateDirectory($out)|Out-Null
if($Profile -eq 'elite'){
    Copy-Item -LiteralPath (Get-InputFile $names[0]) -Destination $out
    "Ready: $out"
    return
}
$env:BF1_WORKSHOP_GAME=$gamePath
$env:AB_STAGE='BF1Workshop-AB5'
$env:COMPlus_ThreadPool_ForceMaxWorkerThreads='4'
Push-Location -LiteralPath $Root
try{
    Initialize-Compiler $run $true
    Set-Location -LiteralPath $e
    Copy-Item -LiteralPath (Get-InputFile 'BF1-Player-Elite-Menu.fbmod') -Destination $e
    if($names -contains 'BF1-Deployable-Vickers.fbmod' -or $Profile -eq 'sentry-s1'){
        Compile-Mod ExportVickers
        Invoke-Exporter ExportVickers @($gamePath,$e)
    }
    if($names -contains 'BF1-Vickers-and-BL9.fbmod'){
        Compile-Mod ExportDeployables
        Invoke-Exporter ExportDeployables @($gamePath,$e,'both')
        if($Profile -eq 'sentry-s1'){ Invoke-Exporter ExportDeployables @($gamePath,$e,'bl9') }
    }
    if($names -contains 'BF1-Vickers-and-FK96.fbmod'){
        Compile-Mod ExportFk96
        Invoke-Exporter ExportFk96 @($gamePath,$e,'both')
    }
    if($names -contains 'BF1-Verdun-Frontline.fbmod'){
        Compile-Mod Verdun
        Invoke-Exporter Verdun @($gamePath,"$e\BF1-Verdun-Frontline.fbmod")
    }
    if($Profile -like 'sentry-*'){
        Expand-Input 'MG1417.zip' "$run\mg"
        $mg=@(Get-ChildItem -LiteralPath "$run\mg" -File -Recurse -Filter '*.fbmod')
        if($mg.Count -ne 1){throw 'Unexpected MG archive'}
        Compile-Mod Magazine
        Invoke-Exporter Magazine @($mg[0].FullName,"$e\MG1417-Sound.fbmod")
        $app='Sentry'
        if($Profile -eq 'sentry-s1-ab'){
            $app='SentryAB'
            Copy-Item -LiteralPath (Get-InputFile 'Salvo40.fbmod') -Destination $e
        }
        Compile-Mod $app $Profile
        Invoke-Exporter $app @($e,'export')
        Invoke-Exporter $app @($e,'verify')
    }
    if($Profile -eq 'infiltrator'){
        Compile-Mod Infiltrator infiltrator
        Invoke-Exporter Infiltrator @('export',$e,$out)
    }else{
        $vehicle=@{'sinai'='Sinai';'chateau'='Chateau';'conquest-2t'='Conquest'}[$Profile]
        if($vehicle){
            Compile-Mod $vehicle vehicles
            foreach($mode in 'export','export-health'){ Invoke-Exporter $vehicle @($e,$mode) }
            if($vehicle -eq 'Conquest'){ Invoke-Exporter $vehicle @($e,'variants') }
            Invoke-Exporter $vehicle @($e,'verify')
        }
        foreach($name in $names){
            if($name -notmatch '^[A-Za-z0-9.-]+\.fbmod$'){throw 'Unsafe name'}
            [IO.File]::Copy("$e\$name","$out\$name",$false)
        }
    }
    Compile-Mod Inventory
    $paths=@($names | ForEach-Object { "$out\$_" })
    $inventory=@(& "$e\Inventory.exe" @paths)
    if($LASTEXITCODE -or $inventory.Count -ne $names.Count){throw 'Cannot inventory packages'}
    $catalog=Get-Content -LiteralPath "$Root\manifests\inventory.txt"
    foreach($line in $inventory){if($line -cnotin $catalog){throw "Unexpected resource inventory: $line"}}
    $inventory|Set-Content -LiteralPath "$run\inventory.txt" -Encoding ascii
    if($Profile -eq 'sentry-s1-ab'){
        $expected=Get-Content -LiteralPath "$Root\manifests\ab5.txt"
        if(($expected -join '|') -cne ($inventory -join '|')){throw 'AB.5 resource mismatch. Do not deploy.'}
    }
    $Profile | Set-Content -LiteralPath "$run\profile.txt" -Encoding ascii
    "Ready: $out"
    $inventory
} finally {
    Pop-Location
    $env:BF1_WORKSHOP_GAME=$oldGame
    $env:AB_STAGE=$oldStage
    $env:COMPlus_ThreadPool_ForceMaxWorkerThreads=$oldWorkers
}
