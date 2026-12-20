param(
    [Parameter(Mandatory=$true)][string]$Frontend,
    [ValidateRange(1,20)][int]$Samples=3,
    [switch]$MeasureOnly,
    [switch]$AndroidUsb,
    [switch]$SinglePlatform
)
$ErrorActionPreference='Stop'
$frontend=(Resolve-Path -LiteralPath $Frontend).Path
$temp=[IO.Path]::GetTempPath()
$stage=Join-Path $temp ('EnclaveRuntime-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $runner=Join-Path $stage 'RuntimeProbe.exe'
    & $compiler /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$runner" (Join-Path $PSScriptRoot 'RuntimeProbe.cs')
    if($LASTEXITCODE){throw 'Runtime probe failed to build'}
    $tests=@('idle')*$Samples
    if(!$MeasureOnly){$tests+=@('android','ios','cancel','auto','retry')}
    if($AndroidUsb){
        if(Get-Process -Name '飞地Enclave','scrcpy' -ErrorAction SilentlyContinue){throw 'A mirror is already in use.'}
        if(!(Get-NetTCPConnection -State Listen -LocalPort 5037 -ErrorAction SilentlyContinue)){throw 'An existing shared ADB server is required.'}
        $adb=Join-Path (Split-Path $frontend -Parent) 'scrcpy-win64-v5.0.1\adb.exe'
        if((& $adb -d get-state 2>$null) -ne 'device'){throw 'Connect one authorized Android USB device.'}
        $tests=if($SinglePlatform){@('usb')}else{@('device')}
    }
    $failed=@()
    foreach($test in $tests) {
        $path=Join-Path $stage ([Guid]::NewGuid().ToString('N'))
        if($AndroidUsb){
            $base=Split-Path $frontend -Parent
            New-Item -ItemType Directory -Path $path | Out-Null
            Copy-Item -LiteralPath $runner -Destination (Join-Path $path 'probe.exe')
            foreach($dir in @('scrcpy-win64-v5.0.1','components')){
                Copy-Item -LiteralPath (Join-Path $base $dir) -Destination $path -Recurse
            }
            & (Join-Path $path 'probe.exe') $frontend $test
            if($LASTEXITCODE){throw 'Android USB handoff failed'}
            continue
        }
        foreach($name in @('probe.exe','scrcpy-win64-v5.0.1\scrcpy.exe','components\ios\Enclave.iOS.Engine.exe')){
            $file=Join-Path $path $name
            New-Item -ItemType Directory -Path (Split-Path $file -Parent) -Force | Out-Null
            Copy-Item -LiteralPath $runner -Destination $file
        }
        & (Join-Path $path 'probe.exe') $frontend $test
        if($LASTEXITCODE){$failed+=$test;Start-Sleep -Milliseconds 950}
    }
    if($failed.Count){throw "Runtime failures: $($failed -join ', ')"}
} finally {
    $resolved=(Resolve-Path -LiteralPath $stage).Path
    if($resolved -ne $stage -or (Split-Path $resolved -Parent).TrimEnd('\') -ne $temp.TrimEnd('\')){throw 'Unexpected probe directory'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
