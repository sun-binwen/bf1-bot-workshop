function Set-BundlePort([string]$Directory){
    # Edits are applied backwards to the exact source archive pinned by SHA-256.
    $edits=Get-Content -LiteralPath "$Root\mods\common\bundle-edits.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach($group in ($edits | Group-Object file)){
        if($group.Name -notin 'Properties/AssemblyInfo.cs','BmCache.cs','Classes.cs','BundleManager.cs'){throw 'Unexpected target'}
        $path=Join-Path $Directory $group.Name
        $lines=[Collections.Generic.List[string]]::new()
        $lines.AddRange([IO.File]::ReadAllLines($path))
        foreach($edit in $group.Group){
            # Reuse unchanged prefixes and suffixes from the verified local source.
            if($edit.remove -gt 0){
                $old=$lines.GetRange($edit.start,$edit.remove) -join [char]10
                $replacement=$old.Substring(0,$edit.prefix)+($edit.insert -join [char]10)+$old.Substring($old.Length-$edit.suffix)
                $edit.insert=@($replacement -split [char]10)
            }
            $lines.RemoveRange($edit.start,$edit.remove)
            $lines.InsertRange($edit.start,[string[]]$edit.insert)
        }
        [IO.File]::WriteAllLines($path,$lines)
    }
}
