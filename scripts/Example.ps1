param([Parameter(Mandatory)][string]$Game)
. "$PSScriptRoot\Common.ps1"
. "$PSScriptRoot\Toolchain.ps1"
$gamePath=(Resolve-Path -LiteralPath $Game).Path
Assert-Game $gamePath
Assert-PlainPath $Cache
$run="$Root\.local\example-$([guid]::NewGuid().ToString('N'))"
$e="$run\editor"
$target="$run\example.fbmod"
Initialize-Compiler $run $false
Build-Program $run Example "$Root\examples\FirstMod.cs"
Push-Location -LiteralPath $e
try{
    & "$e\Example.exe" $gamePath $target > "$run\export.log" 2> "$run\export.err"
    if($LASTEXITCODE){throw "See $run\export.err"}
    if(!(Test-Path -LiteralPath $target)){throw 'Missing output'}
    Get-FileHash -LiteralPath $target
}finally{Pop-Location}
