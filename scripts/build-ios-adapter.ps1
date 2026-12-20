# Only the GPL adapter and its source go into the public installer.
param([Parameter(Mandatory)][string]$Source,[Parameter(Mandatory)][string]$RuntimeZip,
      [Parameter(Mandatory)][string]$Dotnet,[string]$PortableTools,[string]$TestedCore)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$pin='36f804dac1d81536ccf0fda6ecaa559331cc651e'
$Source=(Resolve-Path -LiteralPath $Source).Path
if((& git -C $Source rev-parse HEAD) -ne $pin){throw 'Expected iPhoneMirror v1.8.5-pre4'}
$RuntimeZip=(Resolve-Path -LiteralPath $RuntimeZip).Path
if((Get-FileHash -LiteralPath $RuntimeZip).Hash -ne 'B527E7887C5374BB8BE2B5454B827EDF1863C50895A8BF1DC9E36B1900CCB114'){throw 'Wrong upstream Windows ZIP.'}
$stage=Join-Path $root 'artifacts\public-ios'
$out=Join-Path $stage 'adapter'
$tree=Join-Path $stage 'src-tree'
$runtime=Join-Path $stage 'upstream\iPhoneMirror-v1.8.5-pre4-win-x64'
New-Item -ItemType Directory -Force -Path $out,$tree,(Split-Path $runtime -Parent) | Out-Null
& tar.exe -xf $RuntimeZip -C (Split-Path $runtime -Parent)
if($LASTEXITCODE){throw 'Cannot read the pinned upstream input.'}
if(!$TestedCore){$TestedCore=& "$PSScriptRoot\build-ios-core.ps1" -Source $Source -Runtime $runtime -PortableTools $PortableTools}
$version=(Get-Content -LiteralPath "$root\VERSION" -Raw).Trim()
if((Get-Item -LiteralPath $TestedCore).VersionInfo.ProductVersion -ne "1.8.5-pre4+enclave.$version"){throw 'Wrong or unpatched USB core.'}
$sourceZip="$out\iPhoneMirror-GPL-source.zip"
$paths=@('src/App','src/Shared','src/SharedUI','src/Core/src','src/Core/include','src/Core/resources','src/WirelessHost/*.h','config','CHANGELOG.md','CHANGELOG.zh-TW.md','LICENSE','THIRD_PARTY_NOTICES.md','docs/DRIVER_DEPENDENCIES.md','global.json','third_party/libusb/include','third_party/libusb-win32/include','third_party/libusb/COPYING','src/DriverInstaller/Assets/libusb-win32-1.2.6.0/COPYING_LGPL.txt')
& git -C $Source archive --format=zip "--output=$sourceZip" $pin -- $paths
if($LASTEXITCODE){throw 'GPL source archive failed'}
$entries=& tar.exe -tf $sourceZip
if($LASTEXITCODE -or ($entries -match '(?i)\.(exe|lib|dll|pdb|dmg|plist|pfx|pem|p12|zip|so|ttf|log)$|^tools/')){throw 'Review unexpected upstream input'}
& tar.exe -xf $sourceZip -C $tree
if($LASTEXITCODE){throw 'GPL source extraction failed'}
# The project copies separate runtime files during publish. They are never
# included in our distribution. Only the managed app host below is selected.
Copy-Item -LiteralPath "$Source\third_party\airplay-server" -Destination "$tree\third_party" -Recurse -Force
foreach($file in Get-ChildItem "$root\integrations\iphone\Enclave*.cs"){
    $text=[IO.File]::ReadAllText($file.FullName)
    if($file.Name -eq 'EnclaveEngine.cs'){$text="#define ENCLAVE_UPSTREAM_BRIDGE"+[char]10+$text}
    [IO.File]::WriteAllText("$tree\src\App\$($file.Name)",$text)
}
& $Dotnet publish "$tree\src\App\iPhoneMirror.App.csproj" -c Release -r win-x64 -p:StartupObject=IPhoneMirror.App.EnclaveEngine -p:OutputType=Exe '-p:Product=飞地 Enclave' '-p:Description=Enclave iOS adapter' "-p:UsbBridgeRoot=$runtime\tools" "-p:PathMap=$tree=/_/iphone" -o "$stage\publish"
if($LASTEXITCODE){throw 'Managed adapter publish failed'}
Copy-Item -LiteralPath "$stage\publish\iPhoneMirror.exe" -Destination "$out\Enclave.iOS.Engine.exe"
Copy-Item -LiteralPath $TestedCore -Destination "$out\iPhoneMirror.Core.dll"
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:exe /platform:x64 /optimize+ /r:System.ServiceProcess.dll "/out:$out\Enclave.AppleSupportSetup.exe" "$root\packaging\AppleSupportSetup.cs"
if($LASTEXITCODE){throw 'Apple support helper build failed'}
foreach($file in @('LICENSE','THIRD_PARTY_NOTICES.md')){Copy-Item -LiteralPath "$tree\$file" -Destination "$out\iPhoneMirror-$file"}
foreach($file in @('WPF-UI-LICENSE.md','WPF-UI-ThirdPartyNotices.txt')){Copy-Item -LiteralPath "$runtime\licenses\$file" -Destination $out}
foreach($file in @('LICENSE.txt','ThirdPartyNotices.txt')){Copy-Item -LiteralPath "$(Split-Path $Dotnet -Parent)\$file" -Destination "$out\dotnet-$file"}
Get-ChildItem $out -File | Get-FileHash
