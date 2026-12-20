param(
    [Parameter(Mandatory=$true)][string]$Inputs,
    [Parameter(Mandatory=$true)][string]$OutputFile,
    [string]$Frontend,
    [string]$SourceCommit,
    [string]$IosBuild,
    [switch]$IsolatedSmoke,
    [switch]$PublicRelease
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$Inputs=[IO.Path]::GetFullPath($Inputs)
$OutputFile=[IO.Path]::GetFullPath($OutputFile)
$version=(Get-Content -LiteralPath (Join-Path $root 'VERSION') -Raw).Trim()
if($PublicRelease){
    if(!$Frontend -or !$SourceCommit -or $IosBuild -or $IsolatedSmoke){throw 'Public packaging requires a staged frontend and commit, without a private runtime.'}
    & git -C $root diff --quiet $SourceCommit -- src integrations packaging scripts build.ps1 VERSION LICENSE THIRD_PARTY_NOTICES.md docs/iphone.md docs/packaging.md
    if($LASTEXITCODE -ne 0){throw 'Public application or recipes differ from the specified commit.'}
}
if(!$Frontend){
    $installed=Get-Content -LiteralPath (Join-Path $root 'artifacts\installed.json') -Raw | ConvertFrom-Json
    $Frontend=if($installed.targetPath){$installed.targetPath}else{Join-Path $root '飞地Enclave.exe'}
    $SourceCommit=$installed.sourceCommit
    if($installed.version -ne $version -or (Get-FileHash -LiteralPath $Frontend).Hash -ne $installed.sha256){throw 'The installed frontend does not match the recorded version/hash.'}
}
if(!$SourceCommit -or (Get-Item -LiteralPath $Frontend).VersionInfo.FileVersion -ne ($version+'.0')){throw 'Frontend version and source commit are required.'}
& git -C $root diff --quiet $SourceCommit -- src integrations/android scripts/build-android.ps1 build.ps1
if ($LASTEXITCODE -ne 0) {throw 'Application source differs from the installed source commit.'}
if (Test-Path -LiteralPath $OutputFile) {throw 'Output already exists; select a new location.'}
if($IosBuild){
    $IosBuild=(Resolve-Path -LiteralPath $IosBuild).Path
    $iosRoot=Join-Path $IosBuild 'components\ios'
    if((Get-FileHash -LiteralPath (Join-Path $IosBuild '飞地Enclave.exe')).Hash -ne (Get-FileHash -LiteralPath $Frontend).Hash){throw 'iOS build and frontend do not match.'}
    $requiredIos=@('Enclave.iOS.Engine.exe','Enclave.AppleSupportSetup.exe','iPhoneMirror.Core.dll','iPhoneMirror.Driver.exe','Wireless\Enclave.iOS.AirPlay.exe','tools\iUsbBridge.exe','tools\iUsbBridge.runtime.json','licenses\iUsbBridge-NONCOMMERCIAL.txt','licenses\libusb-win32-1.2.6.0\COPYING_GPL.txt','licenses\libusb-win32-1.2.6.0\COPYING_LGPL.txt','licenses\libusb-win32-1.2.6.0\libusb-win32-src-1.2.6.0.zip','THIRD_PARTY_NOTICES.md')
    foreach($name in $requiredIos){
        if(!(Test-Path -LiteralPath (Join-Path $iosRoot $name) -PathType Leaf)){throw "Missing iOS component: $name"}
    }
    $captureBundle=Join-Path $iosRoot 'iPhoneMirror.Driver.exe'
    $storeCheck=@(& (Join-Path $iosRoot 'Enclave.AppleSupportSetup.exe') --check-installed)
    if(!($storeCheck -match '^APPLE_DEVICES=(registered|missing)$')){throw 'Rebuild the Apple Devices helper before packaging.'}
    if((Get-FileHash -LiteralPath $captureBundle).Hash -ne '9C57F1EE5AC673C4AC820DB10471B3ACA6D4F679E73B6F6380F5B6BCE6B19F31'){
        throw 'Invalid packaged iPhone USB capture driver.'
    }
    $core=Join-Path $iosRoot 'iPhoneMirror.Core.dll'
    if((Get-Item -LiteralPath $core).VersionInfo.ProductVersion -ne "1.8.5-pre4+enclave.$version"){
        throw 'Rebuild the tested USB core before packaging. Upstream binaries lack the Enclave wired fix.'
    }
    & git -C $root diff --quiet $SourceCommit -- integrations/iphone scripts/build-ios-preview.ps1 scripts/build-ios-core.ps1 scripts/ios-usb-handle-test.cpp scripts/ios-capture-layout-test.cpp packaging/AppleSupportSetup.cs packaging/installer.nsi
    if($LASTEXITCODE -ne 0){throw 'iOS adapter or build recipe differs from the recorded source.'}
}

$expected=@{
    'scrcpy.zip'='B12A2C4EE8BE317422451FC7DCF8EE20A71B5EA7EF9AD73DDD825A25316227A5'
    'nsis-3.12.zip'='56581F90DB321581C5381193D796FFFCF2D24B2F8FED2160A6C6A3BAA67F2C4F'
    'platform-tools.zip'='45F4D63113E895EBDE0C90F194099A4676B6AC653BD28D54314A9E022BBC1A99'
    'ffmpeg-9.0.2.tar.xz'='8C3850283EB25FA026482078A04051E0BE17347B09EF81A0849BEC15A96E002E'
    'libusb-1.0.30.tar.gz'='2AE28ADB0BB9558C86135C4E1C11B320B0805461E207A64A6E520A114094BF07'
    'SDL-3.4.18.tar.gz'='C4B08B950BD29D83CAAE0AB8D884298D27046A9D30700FB42841C50992665C90'
    'dav1d-1.5.4.tar.xz'='686616B7C69EB88D44459391AB25CAC13B6647A3B288835C5784E71C1514A5C5'
}
foreach($name in $expected.Keys){
    $file=Join-Path $Inputs $name
    if(!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected[$name]){throw "Missing or invalid input: $name"}
}
$recipeHashes=@{'ffmpeg.sh'='96339385eb83161b7962bfffcff7b8588143a0b4';'libusb.sh'='4acf78f6e53a269d5dc8717b576b7165205164ed';'zlib-LICENSE.txt'='ab8ee6f71428c3e4646b12b64ad387cde33462e5'}
foreach($name in $recipeHashes.Keys){
    $file=Join-Path $PSScriptRoot "upstream\$name"
    $actual=(& git hash-object $file).Trim()
    if($actual -ne $recipeHashes[$name]){throw "Unexpected upstream text: $name"}
}

$tempBase=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$work=Join-Path $tempBase ('EnclaveInstallerBuild-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    $payload=Join-Path $work 'payload'
    $licenses=Join-Path $payload 'licenses'
    $source=Join-Path $licenses 'sources'
    $recipes=Join-Path $licenses 'build-recipes'
    $extract=Join-Path $work 'license-extract'
    foreach($dir in @($payload,$licenses,$source,$recipes,$extract)){New-Item -ItemType Directory -Path $dir -Force | Out-Null}

    Expand-Archive -LiteralPath (Join-Path $Inputs 'scrcpy.zip') -DestinationPath $payload
    Expand-Archive -LiteralPath (Join-Path $Inputs 'platform-tools.zip') -DestinationPath (Join-Path $work 'platform')
    Expand-Archive -LiteralPath (Join-Path $Inputs 'nsis-3.12.zip') -DestinationPath (Join-Path $work 'nsis')
    $platform=Join-Path $work 'platform\platform-tools'
    $core=Join-Path $payload 'scrcpy-win64-v5.0.1'
    foreach($name in @('adb.exe','AdbWinApi.dll','AdbWinUsbApi.dll')){
        if((Get-FileHash -LiteralPath (Join-Path $platform $name)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $core $name)).Hash){throw "ADB component mismatch: $name"}
    }
    Copy-Item -LiteralPath $Frontend -Destination (Join-Path $payload '飞地Enclave.exe')
    Copy-Item -LiteralPath (Join-Path $root '飞地Enclave.ico') -Destination $payload
    if($PublicRelease){& "$PSScriptRoot\add-public-files.ps1" -Payload $payload -SourceCommit $SourceCommit}
    if($IosBuild){
        New-Item -ItemType Directory -Path (Join-Path $payload 'components') | Out-Null
        Copy-Item -LiteralPath $iosRoot -Destination (Join-Path $payload 'components') -Recurse
        Copy-Item -LiteralPath (Join-Path $root 'THIRD_PARTY_NOTICES.md') -Destination $licenses
        $adapter=Join-Path $source 'enclave-ios-adapter'
        New-Item -ItemType Directory -Path $adapter | Out-Null
        foreach($name in @('EnclaveEngine.cs','EnclaveLaunch.cs','EnclavePhoneBindings.cs','EnclaveUsbSetup.cs','EnclaveUsbCaptureSetup.cs','EnclaveDirectDisplay.cs','EnclaveOneTap.cs','enclave_usb_setup.py','enclave_wireless_display.py','prepare-usb.patch','usb-verified-handle.patch','README.md')){
            Copy-Item -LiteralPath (Join-Path $root "integrations\iphone\$name") -Destination $adapter
        }
        foreach($name in @('build-ios-preview.ps1','build-ios-core.ps1','ios-usb-handle-test.cpp','ios-capture-layout-test.cpp')){
            Copy-Item -LiteralPath (Join-Path $root "scripts\$name") -Destination $adapter
        }
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'AppleSupportSetup.cs') -Destination $adapter
        [IO.File]::WriteAllText((Join-Path $adapter 'Enclave-SourceCommit.txt'),$SourceCommit)
    }
    foreach($document in @(@('使用说明.txt',$payload),@('第三方组件说明.txt',$licenses))){
        $content=[IO.File]::ReadAllText((Join-Path $PSScriptRoot $document[0])).Replace('@VERSION@',$version)
        if($PublicRelease -and $document[0] -eq '使用说明.txt'){
            $content+="`r`n四、公开预览版`r`n`r`n安卓手机端的飞地.apk 位于安装目录。首次使用 iPhone 时选择有线或无线，在提示中打开原作者发布页，选 v1.8.5-pre4 原始 Windows x64 ZIP 并在本机导入。无线画面请用 iPhone 控制中心的屏幕镜像。有线及精准触控另需信任、驱动及相应的系统开发者设置。方法与限制见 licenses\iphone.md。`r`n"
        }
        if($IosBuild -and $document[0] -eq '使用说明.txt'){
            $content+="`r`n四、iPhone`r`n`r`n选择 iOS → 无线连接。首次可用数据线设置并确认设备，以后同网时尝试无线直连。直连画面刷新较慢，声音留在手机。需要流畅画面可在更多设置中开启流畅镜像，或使用原有屏幕镜像方式。详见 components/ios/Enclave-iOS.md。`r`n"
        }
        [IO.File]::WriteAllText((Join-Path $document[1] $document[0]),$content,[Text.UTF8Encoding]::new($false))
    }
    New-Item -ItemType Directory -Path (Join-Path $payload 'src') | Out-Null
    Copy-Item -LiteralPath (Join-Path $root 'integrations\android\feidi') -Destination (Join-Path $source 'feidi-android') -Recurse
    Copy-Item -LiteralPath (Join-Path $root 'scripts\build-android.ps1') -Destination $recipes
    $sourceFiles=@(& git -C $root ls-tree -r --name-only $SourceCommit -- src)
    if($LASTEXITCODE -ne 0 -or $sourceFiles.Count -eq 0){throw 'Could not identify application source files.'}
    foreach($file in $sourceFiles){
        if($file -notmatch '^src/[A-Za-z0-9_.-]+\.cs$'){throw "Unexpected application source path: $file"}
        Copy-Item -LiteralPath (Join-Path $root $file) -Destination (Join-Path $payload $file)
    }

    $archives=@('ffmpeg-9.0.2.tar.xz','libusb-1.0.30.tar.gz','SDL-3.4.18.tar.gz','dav1d-1.5.4.tar.xz')
    foreach($archive in $archives){Copy-Item -LiteralPath (Join-Path $Inputs $archive) -Destination $source}
    foreach($file in @('ffmpeg.sh','libusb.sh')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot "upstream\$file") -Destination $recipes}
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'upstream\zlib-LICENSE.txt') -Destination (Join-Path $licenses 'zlib-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $root 'assets\fonts\MiSans-LICENSE.pdf') -Destination $licenses
    Copy-Item -LiteralPath (Join-Path $root 'assets\icons\lucide\LICENSE') -Destination (Join-Path $licenses 'Lucide-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $platform 'NOTICE.txt') -Destination (Join-Path $licenses 'Android-Platform-Tools-NOTICE.txt')
    Copy-Item -LiteralPath (Join-Path $work 'nsis\nsis-3.12\COPYING') -Destination (Join-Path $licenses 'NSIS-COPYING.txt')

    & tar.exe -xf (Join-Path $Inputs 'ffmpeg-9.0.2.tar.xz') -C $extract 'ffmpeg-9.0.2/COPYING.LGPLv2.1'
    if($LASTEXITCODE -ne 0){throw 'Could not extract FFmpeg license.'}
    & tar.exe -xf (Join-Path $Inputs 'libusb-1.0.30.tar.gz') -C $extract 'libusb-1.0.30/COPYING'
    if($LASTEXITCODE -ne 0){throw 'Could not extract libusb license.'}
    & tar.exe -xf (Join-Path $Inputs 'SDL-3.4.18.tar.gz') -C $extract 'SDL-release-3.4.18/LICENSE.txt' 'SDL-release-3.4.18/src/hidapi/LICENSE-bsd.txt' 'SDL-release-3.4.18/src/hidapi/LICENSE-orig.txt'
    if($LASTEXITCODE -ne 0){throw 'Could not extract SDL licenses.'}
    & tar.exe -xf (Join-Path $Inputs 'dav1d-1.5.4.tar.xz') -C $extract 'dav1d-1.5.4/COPYING'
    if($LASTEXITCODE -ne 0){throw 'Could not extract dav1d license.'}
    Copy-Item -LiteralPath (Join-Path $extract 'ffmpeg-9.0.2\COPYING.LGPLv2.1') -Destination (Join-Path $licenses 'FFmpeg-LGPL-2.1.txt')
    Copy-Item -LiteralPath (Join-Path $extract 'libusb-1.0.30\COPYING') -Destination (Join-Path $licenses 'libusb-LGPL-2.1.txt')
    Copy-Item -LiteralPath (Join-Path $extract 'SDL-release-3.4.18\LICENSE.txt') -Destination (Join-Path $licenses 'SDL-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $extract 'SDL-release-3.4.18\src\hidapi\LICENSE-bsd.txt') -Destination (Join-Path $licenses 'SDL-hidapi-BSD.txt')
    Copy-Item -LiteralPath (Join-Path $extract 'SDL-release-3.4.18\src\hidapi\LICENSE-orig.txt') -Destination (Join-Path $licenses 'SDL-hidapi-original.txt')
    Copy-Item -LiteralPath (Join-Path $extract 'dav1d-1.5.4\COPYING') -Destination (Join-Path $licenses 'dav1d-COPYING.txt')

    # Generate explicit deletions: uninstall never recursively deletes an install directory.
    $lines=New-Object 'System.Collections.Generic.List[string]'
    foreach($file in Get-ChildItem -LiteralPath $payload -File -Recurse){
        $relative=$file.FullName.Substring($payload.Length).TrimStart('\')
        if($relative -match '[\r\n"$]'){throw 'Unexpected character in payload path.'}
        $lines.Add('  Delete "$INSTDIR\'+$relative+'"')
    }
    if($PublicRelease){
        $importDirs=New-Object 'System.Collections.Generic.HashSet[string]'
        $lines.Add('  IfFileExists "$INSTDIR\components\ios\import-pre4.complete" 0 skip_local_import')
        foreach($name in (Get-Content -LiteralPath "$payload\components\ios\import-pre4.txt")){
            $relative='components\ios\'+$name.Replace('/','\').Replace('Wireless\iPhoneMirror.WirelessHost.exe','Wireless\Enclave.iOS.AirPlay.exe')
            $lines.Add('  Delete "$INSTDIR\'+$relative+'"')
            $dir=Split-Path $relative -Parent
            while($dir -and $dir -ne 'components\ios'){[void]$importDirs.Add($dir);$dir=Split-Path $dir -Parent}
        }
        foreach($dir in ($importDirs|Sort-Object Length -Descending)){$lines.Add('  RMDir "$INSTDIR\'+$dir+'"')}
        $lines.Add('  Delete "$INSTDIR\components\ios\import-pre4.complete"')
        $lines.Add('  skip_local_import:')
    }
    foreach($dir in Get-ChildItem -LiteralPath $payload -Directory -Recurse | Sort-Object { $_.FullName.Length } -Descending){
        $relative=$dir.FullName.Substring($payload.Length).TrimStart('\')
        if($relative -match '[\r\n"$]'){throw 'Unexpected character in payload directory.'}
        $lines.Add('  RMDir "$INSTDIR\'+$relative+'"')
    }
    $uninstall=Join-Path $work 'uninstall-files.nsh'
    [IO.File]::WriteAllLines($uninstall,$lines,[Text.UTF8Encoding]::new($true))
    $art=Join-Path $work 'wizard-art.bmp'
    & (Join-Path $PSScriptRoot 'draw-installer-art.ps1') -OutputFile $art
    $candidate=Join-Path $work 'Enclave-Setup.exe'
    $compiler=Join-Path $work 'nsis\nsis-3.12\makensis.exe'
    $defines=@("/DPAYLOAD=$payload","/DOUTPUT_FILE=$candidate","/DUNINSTALL_MANIFEST=$uninstall","/DAPP_VERSION=$version","/DWIZARD_ART=$art")
    if($PublicRelease){$defines+='/DPUBLIC_RELEASE'}
    if($IsolatedSmoke){$defines+='/DISOLATED_SMOKE'}
    if($IosBuild){$defines+='/DWITH_IOS'}
    $compilerOutput=@(& $compiler $defines (Join-Path $PSScriptRoot 'installer.nsi') 2>&1)
    $compilerExit=$LASTEXITCODE
    $compilerOutput | Write-Output
    if($compilerExit -ne 0 -or !(Test-Path -LiteralPath $candidate) -or @($compilerOutput | Where-Object {"$_" -match '^warning\s+\d+:'}).Count -gt 0){throw 'Installer compilation failed or produced warnings.'}
    $outputParent=Split-Path $OutputFile -Parent
    New-Item -ItemType Directory -Path $outputParent -Force | Out-Null
    Move-Item -LiteralPath $candidate -Destination $OutputFile
    Get-FileHash -LiteralPath $OutputFile -Algorithm SHA256
} finally {
    if(Test-Path -LiteralPath $work){
        $resolved=(Resolve-Path -LiteralPath $work).Path
        if(!$resolved.StartsWith($tempBase,[StringComparison]::OrdinalIgnoreCase) -or !(Split-Path $resolved -Leaf).StartsWith('EnclaveInstallerBuild-')){throw 'Refusing to clean an unexpected temporary path.'}
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
