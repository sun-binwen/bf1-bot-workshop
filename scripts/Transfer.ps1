function Save-Archive($Row,[string]$Destination) {
    $curl="$env:WINDIR\System32\curl.exe"
    if(!(Test-Path -LiteralPath $curl)){
        $ProgressPreference='SilentlyContinue'
        Invoke-WebRequest -UseBasicParsing -Uri $Row.url -OutFile $Destination -TimeoutSec 300
        return
    }
    $flags=@('-q','--fail','--silent','--show-error','--location','--proto','=https','--proto-redir','=https','--retry','2','--connect-timeout','15','--max-time','120')
    if($Row.file -like 'Frosty*.zip' -and ((& $curl --version | Select-Object -First 1) -match '^curl (\d+)\.(\d+)' ) -and ([int]$Matches[1] -ge 8 -or ([int]$Matches[1] -eq 7 -and [int]$Matches[2] -ge 66))){
        . "$PSScriptRoot\Parallel.ps1"
        Save-ReleaseParts $Row $Destination $curl
        return
    }
    if($Row.bytes -lt 8MB){
        & $curl @flags --output $Destination $Row.url
        if($LASTEXITCODE){throw "Download failed: $($Row.file)"}
        return
    }
    # Some networks time out on full GitHub releases. Resume at chunk boundaries.
    $part=Join-Path $Cache ($Row.sha256+'.partial')
    if(Test-Path -LiteralPath $part){
        if((Get-Item -LiteralPath $part -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Linked partial download'}
    }
    $stream=[IO.File]::Open($part,'OpenOrCreate','ReadWrite','None')
    try{
        if($stream.Length -gt $Row.bytes){throw 'Unexpected partial length'}
        while($stream.Length -lt $Row.bytes){
            $offset=$stream.Length
            $end=[math]::Min([long]($offset+4MB-1),[long]($Row.bytes-1))
            "GET     $($Row.file) $offset-$end / $($Row.bytes)"
            $status=& $curl @flags --range "$offset-$end" --write-out '%{http_code}' --output $Destination $Row.url
            if($LASTEXITCODE){throw "Transfer interrupted. Run Fetch again to resume $($Row.file)."}
            $length=(Get-Item -LiteralPath $Destination).Length
            if($status -eq '200' -and $length -eq $Row.bytes){$stream.SetLength(0)}
            elseif($status -ne '206' -or $length -ne ($end-$offset+1)){throw 'Unexpected range response'}
            $stream.Position=$stream.Length
            $chunk=[IO.File]::OpenRead($Destination)
            try{$chunk.CopyTo($stream)}finally{$chunk.Dispose()}
            $stream.Flush()
        }
    }finally{$stream.Dispose()}
    if(Test-Path -LiteralPath $Destination){Remove-Item -LiteralPath $Destination}
    [IO.File]::Move($part,$Destination)
}
