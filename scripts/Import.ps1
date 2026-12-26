param([Parameter(Mandatory)][string[]]$Path)
. "$PSScriptRoot\Common.ps1"
Assert-PlainPath $Cache
foreach($p in $Path){
    $item=Get-Item -LiteralPath $p -Force
    if($item.PSIsContainer -or $item.Extension -notin '.zip','.nupkg','.fbmod' -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Select an individual local ZIP, NuGet archive or fbmod'}
    $digest=(Get-FileHash -LiteralPath $item.FullName).Hash
    $rows=@($Files|Where-Object sha256 -eq $digest)
    if($rows.Count -ne 1){throw "No pinned match for $($item.Name)"}
    [IO.Directory]::CreateDirectory($Cache)|Out-Null
    $to=Join-Path $Cache $rows[0].file
    if(!(Test-Path -LiteralPath $to)){[IO.File]::Copy($item.FullName,$to,$false)}
    Assert-Hash $to $digest
    "Verified $($rows[0].file)"
}
