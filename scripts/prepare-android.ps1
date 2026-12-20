# One-time setup for the public source build. Never writes to an installed copy.
[CmdletBinding()]
param([string]$FontZip, [string]$ScrcpyZip, [switch]$FontOnly)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$out=Join-Path $root 'artifacts\build'
$font=Join-Path $root 'assets\fonts\MiSans-Regular.ttf'
$core=Join-Path $out 'scrcpy-win64-v5.0.1'
$work=Join-Path $root ('artifacts\prepare-'+[guid]::NewGuid().ToString('N'))
$fontHash='9C120F0A849BC0AA5048DAAE2A3C0F6EECD828B5B33FCE682A9622833F5FEEA6'
$zipHash='B12A2C4EE8BE317422451FC7DCF8EE20A71B5EA7EF9AD73DDD825A25316227A5'
function Assert-FileDigest([string]$Path,[string]$Digest){
    if((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Digest){
        throw "SHA-256 mismatch. Check the upstream version before continuing. File: $Path"
    }
}
function Get-OfficialArchive([string]$Local,[string]$Url,[string]$Name){
    if($Local){return (Resolve-Path -LiteralPath $Local).Path}
    $path=Join-Path $work $Name
    Write-Host "Downloading $Name from $Url"
    $ProgressPreference='SilentlyContinue'
    Invoke-WebRequest -Uri $Url -UseBasicParsing -OutFile $path -TimeoutSec 240
    return $path
}
New-Item -ItemType Directory -Path $work | Out-Null
try{
    if(!(Test-Path -LiteralPath $font)){
        $bundle=Get-OfficialArchive $FontZip 'https://hyperos.mi.com/font-download/MiSans.zip' 'MiSans.zip'
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive=[IO.Compression.ZipFile]::OpenRead($bundle)
        $staged=Join-Path $work 'MiSans-Regular.ttf'
        try{
            $entry=$archive.GetEntry('MiSans/ttf/MiSans-Regular.ttf')
            if(!$entry -or $entry.Length -ne 8122324){throw 'Unexpected MiSans version. See assets/fonts/MiSans-SOURCE.md'}
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$staged)
        }finally{$archive.Dispose()}
        Assert-FileDigest $staged $fontHash
        Move-Item -LiteralPath $staged -Destination $font
    }
    Assert-FileDigest $font $fontHash
    if($FontOnly){return}
    $zip=Get-OfficialArchive $ScrcpyZip 'https://github.com/Genymobile/scrcpy/releases/download/v5.0.1/scrcpy-win64-v5.0.1.zip' 'scrcpy.zip'
    Assert-FileDigest $zip $zipHash
    $unpacked=Join-Path $work 'unpacked'
    Expand-Archive -LiteralPath $zip -DestinationPath $unpacked
    $engine=Join-Path $unpacked 'scrcpy-win64-v5.0.1'
    foreach($file in 'adb.exe','scrcpy.exe','scrcpy-server'){
        if(!(Test-Path -LiteralPath (Join-Path $engine $file) -PathType Leaf)){throw "Unexpected scrcpy layout. Missing $file"}
    }
    if(Test-Path -LiteralPath $core){
        # Refuse to mix DLLs or overwrite an existing installation.
        foreach($item in Get-ChildItem -LiteralPath $engine -File -Recurse){
            Assert-FileDigest (Join-Path $core $item.FullName.Substring($engine.Length+1)) (Get-FileHash -LiteralPath $item.FullName).Hash
        }
    }else{
        New-Item -ItemType Directory -Path $out -Force | Out-Null
        Move-Item -LiteralPath $engine -Destination $core
    }
    & (Join-Path $root 'build.ps1') -OutputDirectory $out
    Write-Host "Ready in $out"
}finally{
    if((Split-Path $work -Parent) -eq (Join-Path $root 'artifacts') -and (Split-Path $work -Leaf) -match '^prepare-[0-9a-f]{32}$' -and (Test-Path -LiteralPath $work)){
        Remove-Item -LiteralPath $work -Recurse -Force
    }
}
