$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$Root=Split-Path $PSScriptRoot -Parent
$Cache=Join-Path $Root '.local\downloads'
$Files=Get-Content -LiteralPath "$Root\manifests\files.json" -Raw -Encoding UTF8 | ConvertFrom-Json
function Assert-Hash([string]$Path,[string]$Digest) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing $Path" }
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Digest) { throw "SHA256 mismatch: $Path. Stop and verify the source." }
}
function Get-InputFile([string]$Name) {
    $row=@($Files | Where-Object file -eq $Name)
    if ($row.Count -ne 1 -or $Name -ne [IO.Path]::GetFileName($Name)) {throw "Unknown dependency: $Name"}
    $path=Join-Path $Cache $Name
    Assert-Hash $path $row[0].sha256
    return $path
}
function Assert-PlainPath([string]$Path) {
    for ($p=[IO.DirectoryInfo]::new([IO.Path]::GetFullPath($Path));$null -ne $p;$p=$p.Parent) {
        if ((Test-Path -LiteralPath $p.FullName) -and ((Get-Item -LiteralPath $p.FullName -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Linked location: $p" }
    }
}
function Get-Recipe([string]$Id) {
    if ($Id -notmatch '^[a-z0-9-]+$') {throw 'Invalid profile'}
    $m=Get-Content -LiteralPath "$Root\profiles\$Id\profile.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($m.id -ne $Id) {throw 'Profile mismatch'}
    return $m
}
function Assert-Game([string]$Path) {
    Assert-PlainPath $Path
    Assert-Hash "$Path\bf1.exe" '5FA39CF7C3191AF8A8858C364714441ED5B2B3D3590B72B179C82019C06E67BE'
    $runtime=Get-Content -LiteralPath "$Root\manifests\runtime.json" -Raw -Encoding UTF8|ConvertFrom-Json
    Assert-Hash "$Path\Data\layout.toc" $runtime.'Data/layout.toc'
    Assert-Hash "$Path\Patch\layout.toc" $runtime.'Patch/layout.toc'
    foreach($dir in 'Data','Patch'){if (!(Test-Path -LiteralPath "$Path\$dir" -PathType Container)){throw "Missing $dir"}}
}
