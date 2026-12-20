param([Parameter(Mandatory=$true)][string]$Frontend,[switch]$Desktop)
# Desktop mode uses a stand-in ADB and the repo icon in an isolated folder.
# Both scenarios run against synthetic inputs only.
$ErrorActionPreference='Stop'
$path=(Resolve-Path -LiteralPath $Frontend).Path
$tmp=Join-Path ([IO.Path]::GetTempPath()) ('EnclaveGrid-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp|Out-Null
try{
    if($Desktop){
        Copy-Item -LiteralPath "$PSScriptRoot\..\assets\brand\approved-icon.png" -Destination "$tmp\fixture.png"
        & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$tmp\adb.exe" "$PSScriptRoot\PhotoFixtureAdb.cs"
        if($LASTEXITCODE){throw 'Desktop fixture build failed'}
    }else{
        $fake='using System; class Grid { static void Main(){ System.IO.File.WriteAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"queried"),"query"); } }'
        [IO.File]::WriteAllText("$tmp\Grid.cs",$fake)
        & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$tmp\adb.exe" "$tmp\Grid.cs"
        if($LASTEXITCODE){throw 'Page fixture build failed'}
    }
    & {
        # Match the production .NET Framework WinForms dispatcher on pwsh as well.
        $file=Join-Path $tmp 'GridRunner.exe'
        & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /define:GRID_RUNNER /target:exe /platform:x64 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$file" "$PSScriptRoot\PhotoDragProbe.cs"
        if($LASTEXITCODE){throw 'Grid runner compile failed'}
        $mode=if($Desktop){'desktop'}else{'grid'}
        & $file $path $tmp $mode
        if($LASTEXITCODE){throw 'Grid runner failed'}
        Write-Output "Grid runner exited ($mode)."
    }
}finally{
    $actual=(Resolve-Path -LiteralPath $tmp).Path
    if($actual -ne $tmp -or (Split-Path $actual -Parent).TrimEnd('\') -ne [IO.Path]::GetTempPath().TrimEnd('\')){throw 'Unexpected probe path'}
    Remove-Item -LiteralPath $actual -Recurse -Force
    Write-Output 'Image fixture directory removed.'
}
