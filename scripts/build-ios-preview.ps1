param(
    [Parameter(Mandatory=$true)][string]$Dotnet,
    [Parameter(Mandatory=$true)][string]$RuntimeZip,
    [string]$Python = "python",
    [string]$BridgeEnvironment,
    [string]$ScrcpyZip,
    [string]$OutputDirectory,
    [string]$PortableTools,
    [switch]$ForInstaller
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$work=Join-Path $root 'artifacts\ios-latest'
$source=Join-Path $work 'upstream'
$tag='v1.8.5-pre4'
$commit='36f804dac1d81536ccf0fda6ecaa559331cc651e'
if(!$ScrcpyZip){$ScrcpyZip=Join-Path $root 'artifacts\packaging-inputs\scrcpy.zip'}
$version=(Get-Content -LiteralPath (Join-Path $root 'VERSION') -Raw).Trim()
if(!$OutputDirectory){$OutputDirectory=Join-Path $root ('artifacts\ios-'+($version -replace '\.','')+'\candidate')}
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
if(!$OutputDirectory.StartsWith((Join-Path $root 'artifacts')+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Candidate output must be inside artifacts.'}
if(Test-Path -LiteralPath $OutputDirectory){throw 'Choose a new candidate directory; live or old builds are never overwritten.'}
if((Get-FileHash -LiteralPath $RuntimeZip).Hash -ne 'B527E7887C5374BB8BE2B5454B827EDF1863C50895A8BF1DC9E36B1900CCB114'){throw 'Expected official iPhoneMirror v1.8.5-pre4 ZIP.'}
if((Get-FileHash -LiteralPath $ScrcpyZip).Hash -ne 'B12A2C4EE8BE317422451FC7DCF8EE20A71B5EA7EF9AD73DDD825A25316227A5'){throw 'Expected official scrcpy 5.0.1 ZIP.'}
New-Item -ItemType Directory -Force $work | Out-Null
if(!(Test-Path -LiteralPath $source)){
    & git clone --depth 1 --single-branch --branch $tag --filter=blob:none --sparse https://github.com/RayrenSX/iPhoneMirror.git $source
    if($LASTEXITCODE){throw 'Source clone failed'}
}
if((& git -C $source rev-parse HEAD) -ne $commit){throw 'Unexpected upstream source commit'}
if((& git -C $source diff --name-only HEAD)){throw 'Unexpected tracked changes in upstream source'}
& git -C $source sparse-checkout set src/App src/Shared src/SharedUI src/DriverInstaller src/Core src/WirelessHost config docs scripts tools third_party/airplay-server third_party/libusb third_party/libusb-win32
if($LASTEXITCODE){throw 'Source preparation failed'}
$runtime=Join-Path $work 'runtime'
New-Item -ItemType Directory -Force $runtime | Out-Null
& tar.exe -xf $RuntimeZip -C $runtime
if($LASTEXITCODE){throw 'Runtime extraction failed'}
$payload=Join-Path $runtime 'iPhoneMirror-v1.8.5-pre4-win-x64'
$nativeCore=& (Join-Path $root 'scripts\build-ios-core.ps1') -Source $source -Runtime $payload -PortableTools $PortableTools
foreach($file in @('EnclaveEngine.cs','EnclaveLaunch.cs','EnclavePhoneBindings.cs','EnclaveUsbSetup.cs','EnclaveUsbCaptureSetup.cs','EnclaveDirectDisplay.cs','EnclaveOneTap.cs')){Copy-Item -LiteralPath (Join-Path $root "integrations\iphone\$file") -Destination (Join-Path $source "src\App\$file") -Force}
$bridgeWork=Join-Path $work 'bridge-work'
if(!$BridgeEnvironment){$BridgeEnvironment=Join-Path $bridgeWork 'python313'}
& $Python -c 'import struct,sys; sys.exit(not(sys.version_info[:2]==(3,13) and struct.calcsize("P")==8))'
if($LASTEXITCODE){throw 'Supply a Windows x64 Python 3.13 executable with -Python.'}
. (Join-Path $source 'scripts\UsbBridgeBuildSource.ps1')
$stage=New-UsbBridgeBuildSource -RecipeRoot (Join-Path $source 'scripts\usb-bridge-recipe') -SourceRoot (Join-Path $source 'tools') -WorkRoot $bridgeWork
try {
Copy-Item -LiteralPath (Join-Path $root 'integrations\iphone\enclave_usb_setup.py') -Destination (Join-Path $stage 'src')
Copy-Item -LiteralPath (Join-Path $root 'integrations\iphone\enclave_wireless_display.py') -Destination (Join-Path $stage 'src')
$patch=Join-Path $root 'integrations\iphone\prepare-usb.patch'
$stageRelative=$stage.Substring($root.Length+1).Replace('\','/')
& git -C $root apply --no-index --directory=$stageRelative --recount $patch
if($LASTEXITCODE -or !(Select-String -Quiet -SimpleMatch 'from enclave_usb_setup import' (Join-Path $stage 'src\usb_touch_bridge.py'))){throw 'Could not apply the USB setup entry to the fixed bridge source.'}
& (Join-Path $stage 'build.ps1') -BridgeOnly -Python $Python -EnvironmentPath $BridgeEnvironment
$bridgePayload=Join-Path $stage 'dist\iUsbBridge'
$env:DOTNET_CLI_HOME=Join-Path $root 'artifacts\ios-0100'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:NUGET_PACKAGES=Join-Path $env:DOTNET_CLI_HOME 'nuget'
$published=Join-Path $work 'published'
& $Dotnet publish (Join-Path $source 'src\App\iPhoneMirror.App.csproj') -c Release -r win-x64 -p:StartupObject=IPhoneMirror.App.EnclaveEngine -p:OutputType=Exe '-p:Product=飞地 Enclave' '-p:Description=Enclave iOS engine' "-p:UsbBridgeRoot=$bridgePayload" -o $published
if($LASTEXITCODE){throw 'Engine build failed'}
& (Join-Path $root 'build.ps1') -Preview:(!$ForInstaller) -OutputDirectory $OutputDirectory
$component=Join-Path $OutputDirectory 'components\ios'
New-Item -ItemType Directory -Path (Join-Path $component 'tools') -Force | Out-Null
$runtimeFiles=@('iPhoneMirror.UsbConfigurationSwitch.exe','iPhoneMirror.Driver.exe','libusb-1.0.dll','libusb0.dll','msvcp140.dll','vcruntime140.dll','vcruntime140_1.dll','LICENSE','THIRD_PARTY_NOTICES.md','DRIVER_DEPENDENCIES.md','licenses','Wireless')
Copy-Item -LiteralPath $nativeCore -Destination $component
foreach($file in $runtimeFiles){Copy-Item -LiteralPath (Join-Path $payload $file) -Destination $component -Recurse}
foreach($file in @('iUsbBridge.exe','iUsbBridge.runtime.json','_internal')){
    Copy-Item -LiteralPath (Join-Path $bridgePayload $file) -Destination (Join-Path $component 'tools') -Recurse
}
Copy-Item -LiteralPath (Join-Path $payload 'tools\ddi') -Destination (Join-Path $component 'tools') -Recurse
Copy-Item -LiteralPath (Join-Path $payload '_manifest') -Destination (Join-Path $component 'upstream-manifest') -Recurse
Rename-Item -LiteralPath (Join-Path $component 'Wireless\iPhoneMirror.WirelessHost.exe') -NewName 'Enclave.iOS.AirPlay.exe'
Copy-Item -LiteralPath (Join-Path $published 'iPhoneMirror.exe') -Destination (Join-Path $component 'Enclave.iOS.Engine.exe')
$driverSource=Join-Path $source 'src\DriverInstaller\Assets\libusb-win32-1.2.6.0'
$driverNotices=Join-Path $component 'licenses\libusb-win32-1.2.6.0'
New-Item -ItemType Directory -Path $driverNotices | Out-Null
foreach($name in @('AUTHORS.txt','COPYING_GPL.txt','COPYING_LGPL.txt','README.txt','libusb-win32-src-1.2.6.0.zip')){
    Copy-Item -LiteralPath (Join-Path $driverSource $name) -Destination $driverNotices
}
& (Join-Path $component 'Enclave.iOS.Engine.exe') --verify-wired-driver-payload
if($LASTEXITCODE){throw 'Packaged iPhone USB capture driver failed verification'}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$supportHelper=Join-Path $component 'Enclave.AppleSupportSetup.exe'
& $compiler /nologo /target:exe /platform:x64 /optimize+ /r:System.ServiceProcess.dll "/out:$supportHelper" (Join-Path $root 'packaging\AppleSupportSetup.cs')
if($LASTEXITCODE){throw 'Apple support helper build failed'}
Copy-Item -LiteralPath (Join-Path $source 'scripts\usb-bridge-recipe\LICENSE') -Destination (Join-Path $component 'licenses\iUsbBridge-NONCOMMERCIAL.txt')
Copy-Item -LiteralPath (Join-Path $source 'scripts\usb-bridge-recipe\SOURCE.md') -Destination (Join-Path $component 'licenses\iUsbBridge-SOURCE.md')
Copy-Item -LiteralPath (Join-Path $root 'integrations\iphone\README.md') -Destination (Join-Path $component 'Enclave-iOS.md')
& tar.exe -xf $ScrcpyZip -C $OutputDirectory
if($LASTEXITCODE){throw 'scrcpy extraction failed'}
Copy-Item -LiteralPath (Join-Path $root 'integrations\iphone\README.md') -Destination (Join-Path $OutputDirectory '候选版使用说明.md')
Get-FileHash -LiteralPath (Join-Path $component 'Enclave.iOS.Engine.exe')
} finally { Remove-UsbBridgeBuildSource -Stage $stage -WorkRoot $bridgeWork }
