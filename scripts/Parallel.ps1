function Save-ReleaseParts($Row,[string]$Destination,[string]$Curl) {
    # Save only bounded, pinned release assets. Retry failed pieces on the next run.
    $folder=Join-Path $Cache ($Row.sha256+'.parts')
    Assert-PlainPath $folder
    [IO.Directory]::CreateDirectory($folder)|Out-Null
    $lock=[IO.File]::Open("$folder\active.lock",'OpenOrCreate','ReadWrite','None')
    try{
        $chunks=@(for($start=0;$start -lt $Row.bytes;$start+=1MB){
            $last=[math]::Min([long]($Row.bytes-1),[long]($start+1MB-1))
            [pscustomobject]@{path="$folder\$start.bin";range="$start-$last";length=$last-$start+1}
        })
        $pending=@(foreach($chunk in $chunks){
            if(Test-Path -LiteralPath $chunk.path){
                $existing=Get-Item -LiteralPath $chunk.path -Force
                if($existing.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Linked part'}
                if($existing.Length -eq $chunk.length){continue}
            }
            $chunk
        })
        for($i=0;$i -lt $pending.Count;$i+=6){
            $limit=[math]::Min($pending.Count,$i+6)
            "GET     $($Row.file) parts $($i+1)-$limit / $($pending.Count) remaining at start"
            $options=@('-q','--parallel','--parallel-max','4')
            for($j=$i;$j -lt $limit;$j++){
                $piece=$pending[$j]
                if($j -gt $i){$options+='--next'}
                $options+=@('--fail','--silent','--show-error','--location','--proto','=https','--proto-redir','=https','--retry','2','--connect-timeout','15','--max-time','80','--max-filesize',"$($piece.length)",'--range',$piece.range,'--output',$piece.path,$Row.url)
            }
            & $Curl @options
            if($LASTEXITCODE){throw "Failed segment. Run Fetch again to resume, or import $($Row.file) from its official release."}
        }
        $out=[IO.File]::Open($Destination,'CreateNew','Write','None')
        try{
            foreach($chunk in $chunks){
                $source=[IO.File]::OpenRead($chunk.path)
                try{
                    if($source.Length -ne $chunk.length){throw 'Wrong segment size. Re-run Fetch.'}
                    $source.CopyTo($out)
                }finally{$source.Dispose()}
            }
        }finally{$out.Dispose()}
        try{Assert-Hash $Destination $Row.sha256}finally{
            foreach($chunk in $chunks){Remove-Item -LiteralPath $chunk.path}
        }
    }finally{$lock.Dispose()}
}
