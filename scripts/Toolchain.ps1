function Expand-Input([string]$Name,[string]$Destination) {
    $source=Get-InputFile $Name
    if(Test-Path -LiteralPath $Destination){throw "Occupied: $Destination"}
    [IO.Compression.ZipFile]::ExtractToDirectory($source,$Destination)
}
function Initialize-Compiler([string]$Run,[bool]$Bundle) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $msbuild="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
    $legacy="$Run\legacy"
    $editor="$Run\editor"
    Expand-Input 'FrostyEditor.zip' "$Run\editor-archive"
    [IO.Directory]::Move("$Run\editor-archive\FrostyEditor",$editor)
    [IO.File]::WriteAllText("$editor\export-config.json",'{}')
    Assert-Hash "$editor\FrostyModSupport.dll" '81C350FD7FC35919457F27818CC73D9C410F214C77EF64E1DDB83149EDBDF672'
    Expand-Input 'Roslyn.zip' "$legacy\roslyn-4.12.0"
    Expand-Input 'Net48.zip' "$legacy\net48-refs"
    if($Bundle){
        Expand-Input 'BundleManager.zip' "$Run\bundle-archive"
        $src=Get-ChildItem -LiteralPath "$Run\bundle-archive" -Directory
        [IO.Directory]::Move($src.FullName,"$Run\Swbf2BundleManager")
        . "$PSScriptRoot\Bundle.ps1"
        Set-BundlePort "$Run\Swbf2BundleManager"
        Copy-Item -LiteralPath "$Root\mods\common\BundleManager.Local.csproj" -Destination $legacy
        & $msbuild "$legacy\BundleManager.Local.csproj" -nologo -v:minimal
        if($LASTEXITCODE){throw 'Bundle Manager build failed'}
        Copy-Item -LiteralPath "$legacy\bin\BundleManager.dll" -Destination "$editor\Plugins"
    }
}
function Build-Program([string]$Run,[string]$Name,[string]$Source,[switch]$Bundle) {
    $editor="$Run\editor"
    $refs="$Run\legacy\net48-refs\build\.NETFramework\v4.8"
    $libs=@('FrostyCore','FrostySdk','FrostyControls','FrostyModSupport','FrostyHash') | ForEach-Object { "/r:$editor\$_.dll" }
    $libs+=@('PresentationFramework','PresentationCore','WindowsBase','System.Xaml','Microsoft.CSharp') | ForEach-Object { "/r:$refs\$_.dll" }
    if($Bundle){$libs+="/r:$editor\Plugins\BundleManager.dll"}
    & "$Run\legacy\roslyn-4.12.0\tasks\net472\csc.exe" /nologo /platform:x64 "/out:$editor\$Name.exe" $libs $Source
    if ($LASTEXITCODE) { throw "Compilation failed: $Name" }
}
