# Invoked by build-test-installer.ps1 after verifying the release inputs.
param([Parameter(Mandatory)][string]$Payload,[Parameter(Mandatory)][string]$SourceCommit)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$adapter=Join-Path $root 'artifacts\public-ios\adapter'
$component=Join-Path $Payload 'components\ios'
$source=Join-Path $Payload 'licenses\sources'
$runtime=Join-Path $root 'artifacts\public-ios\upstream\iPhoneMirror-v1.8.5-pre4-win-x64'
$apk=Join-Path $root 'artifacts\android\飞地.apk'
New-Item -ItemType Directory -Path $component | Out-Null
$version=(Get-Content -LiteralPath "$root\VERSION" -Raw).Trim()
if((Get-Item "$adapter\iPhoneMirror.Core.dll").VersionInfo.ProductVersion -ne "1.8.5-pre4+enclave.$version"){throw 'Wrong iPhone adapter version.'}
if((Get-FileHash "$PSScriptRoot\upstream\Markdig-LICENSE.txt").Hash -ne 'AE543293657B6782E3D4A76257DC4157210CE88A352EF8392065D3F04DCD88D1'){throw 'Check Markdig notice.'}
foreach($name in @('Enclave.iOS.Engine.exe','iPhoneMirror.Core.dll','Enclave.AppleSupportSetup.exe')){
    Copy-Item -LiteralPath "$adapter\$name" -Destination $component
}
foreach($name in @('iPhoneMirror-LICENSE','iPhoneMirror-THIRD_PARTY_NOTICES.md','dotnet-LICENSE.txt','dotnet-ThirdPartyNotices.txt','WPF-UI-LICENSE.md','WPF-UI-ThirdPartyNotices.txt')){
    Copy-Item -LiteralPath "$adapter\$name" -Destination "$Payload\licenses"
}
Copy-Item -LiteralPath "$adapter\iPhoneMirror-GPL-source.zip" -Destination $source
Copy-Item -LiteralPath "$PSScriptRoot\upstream\Markdig-LICENSE.txt","$root\integrations\iphone\iUsbBridge-LICENSE.txt","$root\THIRD_PARTY_NOTICES.md","$root\docs\iphone.md" -Destination "$Payload\licenses"
Copy-Item -LiteralPath "$root\LICENSE" -Destination "$Payload\licenses\Enclave-GPL-3.0.txt"
Copy-Item -LiteralPath $apk -Destination $Payload
# Archive only the reviewed application and build inputs. Keep the optional
# noncommercial bridge changes out of the GPL application's source archive.
$paths=@('VERSION','LICENSE','THIRD_PARTY_NOTICES.md','build.ps1','src','integrations/android/feidi','integrations/iphone/Enclave*.cs','integrations/iphone/usb-verified-handle.patch','scripts/build-android.ps1','scripts/build-ios-adapter.ps1','scripts/build-ios-core.ps1','scripts/ios-usb-handle-test.cpp','scripts/ios-capture-layout-test.cpp','scripts/prepare-android.ps1','assets/brand/approved-icon.png','assets/icons/lucide','assets/fonts/MiSans-LICENSE.pdf','assets/fonts/MiSans-SOURCE.md','飞地Enclave.ico','packaging/*.ps1','packaging/*.cs','packaging/*.txt','packaging/installer.nsi','packaging/upstream','docs/iphone.md','docs/packaging.md','.gitattributes')
& git -C $root archive --format=zip "--output=$source\Enclave-source.zip" $SourceCommit -- $paths
if($LASTEXITCODE){throw 'Source archive failed.'}
[IO.File]::WriteAllText("$source\Enclave-SourceCommit.txt","https://github.com/qbhugo666/Enclave/tree/$SourceCommit")
# Only names are stored. No upstream binary in this list is copied.
$files=@('iPhoneMirror.UsbConfigurationSwitch.exe','iPhoneMirror.Driver.exe','libusb-1.0.dll','libusb0.dll','msvcp140.dll','vcruntime140.dll','vcruntime140_1.dll','LICENSE','THIRD_PARTY_NOTICES.md','DRIVER_DEPENDENCIES.md','tools/iUsbBridge.exe','tools/iUsbBridge.runtime.json')
foreach($relative in @('Wireless','licenses','tools/_internal','tools/ddi','_manifest')){
    $files+=@(Get-ChildItem -File -Recurse -LiteralPath "$runtime\$relative" | ForEach-Object {$_.FullName.Substring($runtime.Length+1).Replace('\','/')})
}
if($files.Count -lt 100 -or $files -notcontains 'Wireless/iPhoneMirror.WirelessHost.exe' -or $files -match '(\.\.|[:\\$\r\n"]|^/)'){throw 'Unexpected iPhone input layout'}
[IO.File]::WriteAllLines("$component\import-pre4.txt",[string[]]($files|Sort-Object),[Text.UTF8Encoding]::new($false))
