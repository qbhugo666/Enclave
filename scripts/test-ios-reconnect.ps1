param([Parameter(Mandatory=$true)][string]$Dotnet,[switch]$Baseline,[string]$CaptureBaseline,[string]$Frontend)
$ErrorActionPreference='Stop'
$temp=[IO.Path]::GetTempPath()
$work=Join-Path $temp ('EnclaveIosReconnect-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    $sdkRoot=Split-Path (Resolve-Path -LiteralPath $Dotnet).Path -Parent
    $project=Join-Path $PSScriptRoot 'ios-reconnect-test\IosReconnect.csproj'
    $bin=Join-Path $work 'bin'
    $obj=Join-Path $work 'obj\'
    $options=@()
    if($CaptureBaseline){
        if($CaptureBaseline -notmatch '^[0-9a-fA-F]{7,40}$'){throw 'Provide a commit ID for the capture baseline.'}
        $previousEngine=Join-Path $work 'EnclaveEngine.cs'
        $content=& git -C (Split-Path $PSScriptRoot -Parent) show "${CaptureBaseline}:integrations/iphone/EnclaveEngine.cs"
        if($LASTEXITCODE){throw 'Could not recover the baseline engine source.'}
        [IO.File]::WriteAllLines($previousEngine,$content)
        $options+="-p:EngineSource=$previousEngine"
    }
    & $Dotnet build $project -o $bin "-p:BaseIntermediateOutputPath=$obj" --nologo @options
    if($LASTEXITCODE){throw 'iPhone reconnect test compilation failed.'}
    $previousRuntime=$env:DOTNET_ROOT_X64
    try {
        $env:DOTNET_ROOT_X64=$sdkRoot
        $arguments=@(Join-Path $work 'profile')
        if($Baseline){$arguments=@('--baseline')+$arguments}
        if($CaptureBaseline){$arguments=@('--wired-only')+$arguments}
        & (Join-Path $bin 'IosReconnect.exe') $arguments
        if($LASTEXITCODE){throw 'iPhone reconnect behavior test failed.'}
        if($Frontend -and !$Baseline -and !$CaptureBaseline){
            & (Join-Path $bin 'IosReconnect.exe') --ocr-ready
            if($LASTEXITCODE -eq 3){Write-Output 'SKIP: no Windows OCR language for automated iPhone hand-off.'; return}
            if($LASTEXITCODE){throw 'OCR check failed.'}
            $profile=Join-Path $work 'fixture-user'
            $phone=Join-Path $profile 'Wireless\iOS'
            $fixture=Join-Path $work 'components\ios'
            New-Item -ItemType Directory -Path $phone,$fixture | Out-Null
            [IO.File]::WriteAllText((Join-Path $phone 'wireless-target.json'),'"12345678-0000000000000001"')
            Copy-Item -LiteralPath $Frontend -Destination (Join-Path $work '飞地Enclave.exe')
            Get-ChildItem -LiteralPath $bin -File | Copy-Item -Destination $fixture
            Rename-Item -LiteralPath (Join-Path $fixture 'IosReconnect.exe') -NewName 'Enclave.iOS.Engine.exe'
            $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
            $runner=Join-Path $work 'HostSmoke.exe'
            & $compiler /nologo /target:exe /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$runner" (Join-Path $PSScriptRoot 'IosHostSmoke.cs')
            if($LASTEXITCODE){throw 'iPhone host test compilation failed.'}
            & $runner $work $profile --direct-fixture
            if($LASTEXITCODE){throw 'Direct iPhone host integration failed.'}
        }
    } finally { $env:DOTNET_ROOT_X64=$previousRuntime }
} finally {
    $resolved=(Resolve-Path -LiteralPath $work).Path
    if($resolved -ne $work -or (Split-Path $resolved -Parent).TrimEnd('\') -ne $temp.TrimEnd('\')){throw 'Unexpected test path.'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
