[CmdletBinding(DefaultParameterSetName='Plan')]
param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$Build,
      [Parameter(ParameterSetName='Install')][switch]$Apply,
      [Parameter(ParameterSetName='Verify')][switch]$VerifyOnly,
      [Parameter(ParameterSetName='Verify')][switch]$ExistingLegacy)
. "$PSScriptRoot\Common.ps1"
$gamePath=(Resolve-Path -LiteralPath $Game).Path
$run=(Resolve-Path -LiteralPath $Build).Path
Assert-PlainPath $run
if((Split-Path $run -Parent) -ne "$Root\.local" -or (Split-Path $run -Leaf) -notmatch '^build-[0-9a-f]{32}$'){throw 'Select a local build directory from Build.ps1'}
if((Get-Content -LiteralPath "$run\profile.txt" -Raw).Trim() -ne 'sentry-s1-ab'){throw 'Not an AB.5 build'}
if($ExistingLegacy -and !$VerifyOnly){throw 'Legacy path is read-only'}
$pack=if($ExistingLegacy){'BF1Bot-Verdun-S1-AB'}else{'BF1Workshop-AB5'}
$target="$gamePath\ModData\$pack"
Assert-PlainPath "$gamePath\ModData"
if($Apply -and (Test-Path -LiteralPath $target)){throw 'Pack exists. Never overwrite it.'}
if($Apply -and (Get-Process -Name 'bf1','BF1OFFLINE','FrostyModManager','FrostyEditor' -ErrorAction SilentlyContinue)){throw 'Close game and Frosty first'}
$null=& "$PSScriptRoot\Doctor.ps1" -Game $gamePath -Profile ai -Json -RequireReady
$e="$run\editor"
Assert-PlainPath $e
Assert-Hash "$e\FrostyModSupport.dll" '81C350FD7FC35919457F27818CC73D9C410F214C77EF64E1DDB83149EDBDF672'
$paths=@((Get-Recipe sentry-s1-ab).mods|ForEach-Object{"$e\$($_.file_name)"})
$expected=Get-Content -LiteralPath "$Root\manifests\ab5.txt"
$oldGame=$env:BF1_WORKSHOP_GAME
$oldStage=$env:AB_STAGE
$oldWorkers=$env:COMPlus_ThreadPool_ForceMaxWorkerThreads
Push-Location -LiteralPath $e
try{
    $env:BF1_WORKSHOP_GAME=$gamePath
    $env:AB_STAGE=$pack
    $env:COMPlus_ThreadPool_ForceMaxWorkerThreads='4'
    $actual=@(& "$e\Inventory.exe" @paths)
    if($LASTEXITCODE -or ($actual -join '|') -cne ($expected -join '|')){throw 'Inventory mismatch'}
    "Target: $target"
    if(!$Apply -and !$VerifyOnly){'Plan only. -Apply generates a new pack, -VerifyOnly checks deployed files.';return}
    if($Apply){
        & "$e\SentryAB.exe" $e generate
        if($LASTEXITCODE){throw 'Frosty generation failed. Leave the incomplete directory unselected.'}
    }
    $null=& "$PSScriptRoot\Doctor.ps1" -Game $gamePath -Pack $pack -RequireReady -Json
    & "$e\SentryAB.exe" $e verify-deployed
    if($LASTEXITCODE){throw 'Payload verification failed'}
    "Verified 92 payloads. Select $pack in the offline AI console."
}finally{
    Pop-Location
    $env:BF1_WORKSHOP_GAME=$oldGame
    $env:AB_STAGE=$oldStage
    $env:COMPlus_ThreadPool_ForceMaxWorkerThreads=$oldWorkers
}
