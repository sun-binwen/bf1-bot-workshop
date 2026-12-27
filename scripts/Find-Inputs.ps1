param([Parameter(Mandatory)][string[]]$Directory,[switch]$Json)
. "$PSScriptRoot\Common.ps1"
# Probe exact relative names only. No enumeration, extraction, copying or downloads.
$seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$matchesFound=@(foreach($dir in $Directory){
    $base=Get-Item -LiteralPath $dir -Force
    if(!$base.PSIsContainer -or $base.PSProvider.Name -ne 'FileSystem'){throw 'Choose a local download directory'}
    Assert-PlainPath $base.FullName
    foreach($row in $Files){
        $names=@($row.file)
        if($row.PSObject.Properties['localNames']){$names+=@($row.localNames)}
        foreach($name in $names){
            if($name -match '[:/]|(^|\\)\.\.?($|\\)|^\\' -or $name -notmatch '\.(zip|fbmod|nupkg)$'){throw 'Invalid input name'}
            $candidate=Join-Path $base.FullName $name
            if(!$seen.Add($candidate)){continue}
            if(!(Test-Path -LiteralPath $candidate -PathType Leaf)){continue}
            Assert-PlainPath $candidate
            $item=Get-Item -LiteralPath $candidate -Force
            $state='mismatch'
            if((!$row.PSObject.Properties['bytes'] -or $item.Length -eq $row.bytes) -and
               (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash -eq $row.sha256){
                $state='verified'
            }
            [pscustomobject]@{file=$row.file;state=$state;path=$item.FullName}
        }
    }
})
if($Json){ConvertTo-Json -InputObject $matchesFound -Depth 3 -Compress}else{$matchesFound}
