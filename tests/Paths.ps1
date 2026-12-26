# Local-only fixture for a literal bracket path and a truncated Frosty layout.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. "$root\scripts\Common.ps1"
$base=Join-Path $root '.local'
Assert-PlainPath $base
$id=[guid]::NewGuid().ToString('N')
$fixture=Join-Path $base "test-$id"
$friend=Join-Path $fixture 'friend [BF1]'
$patch=Join-Path $friend 'Game\ModData\BF1Workshop-AB5\Patch'
if(Test-Path -LiteralPath $fixture){throw 'Occupied fixture'}
[IO.Directory]::CreateDirectory($patch)|Out-Null
try{
    foreach($name in 'scripts','profiles','manifests'){
        Copy-Item -LiteralPath "$root\$name" -Destination $friend -Recurse
    }
    [IO.File]::WriteAllBytes("$patch\layout.toc",[byte[]](8,104,101,97,100,0,1))
    [IO.File]::WriteAllText("$patch\mods.json",'[{"name":')
    $status=& "$friend\scripts\Doctor.ps1" -Game "$friend\Game" -Json|ConvertFrom-Json
    if($status.runtimeFilesMatch -or 'Unexpected deployed head' -notin $status.issues -or 'Invalid mods.json, load order or versions' -notin $status.issues){
        throw 'Expected structured failures for damaged deployment'
    }
    $plan=@(& "$friend\scripts\Fetch.ps1")
    if($plan.Count -ne 10 -or (Test-Path -LiteralPath "$friend\.local")){throw 'Plan failed or wrote files'}
    if(@($plan -match '^GENERATE ').Count -ne 1 -or @($plan -match '^MANUAL ').Count -ne 2 -or
       !($plan -match '^MANUAL +MG1417.zip https://mc1530\.lanzouv\.com/')){throw 'Wrong acquisition method'}
    $legacy="$friend\Game\ModData\BF1Bot-Verdun-S1-AB"
    [IO.Directory]::CreateDirectory($legacy)|Out-Null
    $both=& "$friend\scripts\Doctor.ps1" -Game "$friend\Game" -Json|ConvertFrom-Json
    if($both.pack -ne 'BF1Workshop-AB5'){throw 'New deployment must take precedence'}
    $old="$friend\OldGame"
    [IO.Directory]::CreateDirectory("$old\ModData\BF1Bot-Verdun-S1-AB")|Out-Null
    $auto=& "$friend\scripts\Doctor.ps1" -Game $old -Json|ConvertFrom-Json
    $explicit=& "$friend\scripts\Doctor.ps1" -Game $old -Pack BF1Workshop-AB5 -Json|ConvertFrom-Json
    if($auto.pack -ne 'BF1Bot-Verdun-S1-AB' -or $explicit.pack -ne 'BF1Workshop-AB5'){throw 'Legacy selection failed'}
    $empty=& "$friend\scripts\Find-Inputs.ps1" -Directory $friend -Json
    if($empty -ne '[]'){throw 'Unexpected input discovery'}
    [IO.File]::WriteAllText("$friend\MG1417.zip",'wrong file')
    $found=@(& "$friend\scripts\Find-Inputs.ps1" -Directory $friend -Json|ConvertFrom-Json)
    if($found.Count -ne 1 -or $found[0].state -ne 'mismatch' -or (Test-Path -LiteralPath "$friend\.local")){throw 'Input verification failed'}
    "PASS: literal paths, damaged layout, read-only discovery, acquisition plan and pack selection"
}finally{
    $resolved=(Resolve-Path -LiteralPath $fixture).Path
    if((Split-Path $resolved -Parent) -ne $base -or (Split-Path $resolved -Leaf) -ne "test-$id"){throw 'Unsafe fixture location'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
