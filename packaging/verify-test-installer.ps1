param(
    [Parameter(Mandatory=$true)][string]$Installer,
    [Parameter(Mandatory=$true)][string]$Inputs,
    [Parameter(Mandatory=$true)][string]$TestRoot,
    [string]$Frontend,
    [string]$IosBuild,
    [switch]$IsolatedSmoke,
    [string]$PublicRuntimeZip
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if(!$Frontend){
    $record=Get-Content -LiteralPath (Join-Path $root 'artifacts\installed.json') -Raw | ConvertFrom-Json
    $Frontend=if($record.targetPath){$record.targetPath}else{Join-Path $root '飞地Enclave.exe'}
}
$Installer=[IO.Path]::GetFullPath($Installer)
$Inputs=[IO.Path]::GetFullPath($Inputs)
$TestRoot=[IO.Path]::GetFullPath($TestRoot)
$tempBase=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
if(!$TestRoot.StartsWith($tempBase,[StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $TestRoot)){throw 'Test root must be a new folder inside the temporary directory.'}
if($PublicRuntimeZip -and ($IsolatedSmoke -or $IosBuild -or !$Frontend)){throw 'Specify only a tested public candidate and local input.'}
if((Split-Path $TestRoot -Leaf) -notlike 'EnclaveInstallerVerify-*'){throw 'Unexpected temporary directory name.'}
$appName=if($PublicRuntimeZip){'FeiDiEnclave.Public'}elseif($IsolatedSmoke){'FeiDiEnclave.InstallerSmoke'}else{'FeiDiEnclave'}
$groupName=if($PublicRuntimeZip){'飞地 Enclave 预览版'}elseif($IsolatedSmoke){'飞地 Enclave Installer Smoke'}else{'飞地 Enclave'}
$uninstallKey="HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$appName"
$appKey="HKCU:\Software\$appName"
$menuRoot=Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$group=Join-Path $menuRoot $groupName
if((Test-Path -LiteralPath $uninstallKey) -or (Test-Path -LiteralPath $appKey) -or (Test-Path -LiteralPath $group)){throw 'Existing installation or Start menu group detected; refusing to replace it for a smoke test.'}
if($IsolatedSmoke -and ($Installer -notlike '*InstallerSmoke.exe' -or $Frontend -eq (Join-Path $root '飞地Enclave.exe'))){throw 'Provide the explicitly named isolated smoke installer and staged frontend.'}
$entriesBefore=@(Get-ChildItem -LiteralPath $menuRoot -Recurse -File -Filter '*.lnk' | ForEach-Object FullName)
$uninstallRoot=Split-Path $uninstallKey -Parent
$keysBefore=@(Get-ChildItem -LiteralPath $uninstallRoot -ErrorAction SilentlyContinue | ForEach-Object PSChildName)
New-Item -ItemType Directory -Path $TestRoot | Out-Null
$target=Join-Path $TestRoot 'installed'
New-Item -ItemType Directory -Path $target | Out-Null
$sentinel=Join-Path $target 'preserve-user-file.txt'
[IO.File]::WriteAllText($sentinel,'retain me')
$didInstall=$false
try {
    $process=Start-Process -FilePath $Installer -ArgumentList @('/S',"/D=$target") -WindowStyle Hidden -Wait -PassThru
    if($process.ExitCode -ne 0){throw "Installer failed: $($process.ExitCode)"}
    $didInstall=$true
    $installedFrontend=Join-Path $target '飞地Enclave.exe'
    if((Get-FileHash -LiteralPath $installedFrontend).Hash -ne (Get-FileHash -LiteralPath $Frontend).Hash){throw 'Installed frontend differs from the tested frontend.'}
    $record=Get-ItemProperty -LiteralPath $uninstallKey
    if($record.InstallLocation -ne $target -or $record.UninstallString -ne ('"'+(Join-Path $target '卸载飞地.exe')+'"')){throw 'Uninstall registration is incorrect.'}
    $shortcut=Join-Path $group '飞地 Enclave.lnk'
    $shell=New-Object -ComObject WScript.Shell
    $link=$shell.CreateShortcut($shortcut)
    if($link.TargetPath -ne $installedFrontend -or $link.WorkingDirectory -ne $target){throw 'Start menu shortcut points to the wrong application or working directory.'}
    $newLinks=@(Get-ChildItem -LiteralPath $menuRoot -Recurse -File -Filter '*.lnk' | Where-Object FullName -NotIn $entriesBefore | ForEach-Object FullName)
    $newKeys=@(Get-ChildItem -LiteralPath $uninstallRoot | Where-Object PSChildName -NotIn $keysBefore | ForEach-Object PSChildName)
    if($newLinks.Count -ne 1 -or $newLinks[0] -ne $shortcut -or $newKeys.Count -ne 1 -or $newKeys[0] -ne $appName){throw 'Installer registered an unexpected application or shortcut.'}
    $unexpected=@(Get-ChildItem -LiteralPath $target -Recurse -File | Where-Object {$_.Name -match '^(settings\.xml|.*\.log|.*\.inspect\.ndjson)$'})
    if($unexpected.Count){throw 'Package unexpectedly contains local configuration or logs.'}

    if($IosBuild){
        $expectedIos=Join-Path (Resolve-Path -LiteralPath $IosBuild).Path 'components\ios'
        $installedIos=Join-Path $target 'components\ios'
        $expectedFiles=@(Get-ChildItem -LiteralPath $expectedIos -Recurse -File)
        $actualFiles=@(Get-ChildItem -LiteralPath $installedIos -Recurse -File)
        if(!$expectedFiles.Count -or $expectedFiles.Count -ne $actualFiles.Count){throw 'iPhone component inventory mismatch.'}
        if(!(Test-Path -LiteralPath (Join-Path $installedIos 'Enclave.AppleSupportSetup.exe') -PathType Leaf)){throw 'Apple support installer helper is missing.'}
        $storeCheck=@(& (Join-Path $installedIos 'Enclave.AppleSupportSetup.exe') --check-installed)
        if(!($storeCheck -match '^APPLE_DEVICES=(registered|missing)$')){throw 'The installed helper lacks Apple Devices provisioning.'}
        Write-Output 'PASS: Installed helper can inspect the official Apple Devices package without installing anything.'
        if(!(Test-Path -LiteralPath (Join-Path $installedIos 'iPhoneMirror.Driver.exe') -PathType Leaf)){throw 'USB capture driver setup is missing.'}
        $installedEngine=Join-Path $installedIos 'Enclave.iOS.Engine.exe'
        & $installedEngine --check-wired-driver
        if($LASTEXITCODE -ne 0){throw 'Installed USB capture driver setup did not pass its read-only check.'}
        $probe=Join-Path $TestRoot 'capture-payload-check'
        New-Item -ItemType Directory -Path $probe | Out-Null
        Copy-Item -LiteralPath $installedEngine -Destination $probe
        $probeEngine=Join-Path $probe 'Enclave.iOS.Engine.exe'
        & $probeEngine --verify-wired-driver-payload
        if($LASTEXITCODE -ne 20){throw 'Missing capture driver was not detected.'}
        [IO.File]::WriteAllBytes((Join-Path $probe 'iPhoneMirror.Driver.exe'),[byte[]](0,1,2,3))
        & $probeEngine --verify-wired-driver-payload
        if($LASTEXITCODE -ne 20){throw 'Corrupt capture driver was not rejected.'}
        'PASS: installed USB capture setup starts headlessly and rejects missing or corrupt payload.'
        if(@(Get-ChildItem -LiteralPath $installedIos -Recurse -File -Include 'iTunes*.exe','AppleMobileDeviceSupport*.msi','AppleUsb*.cab','appleusb.inf','appleusb.cat').Count){throw 'Apple proprietary package was redistributed in Enclave.'}
        foreach($file in $expectedFiles){
            $relative=$file.FullName.Substring($expectedIos.Length).TrimStart('\')
            if((Get-FileHash -LiteralPath (Join-Path $installedIos $relative)).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw "Wrong iOS payload file: $relative"}
        }
        if(Test-Path -LiteralPath (Join-Path $target 'iPhoneMirror')){throw 'Installed an extra top-level iPhoneMirror directory.'}
        & (Join-Path $root 'scripts\test-ios-preview.ps1') -CandidateDirectory $target
        $runtime = & (Join-Path $installedIos 'tools\iUsbBridge.exe') --check-runtime | ConvertFrom-Json
        if($LASTEXITCODE -ne 0 -or $runtime.runtime -ne 'ready' -or 'enclave_wireless_display' -notin $runtime.modules){
            throw 'Installed iPhone runtime is missing a control or direct display dependency.'
        }
    }

    if($PublicRuntimeZip){
        $installedIos=Join-Path $target 'components\ios'
        $version=(Get-Content "$root\VERSION" -Raw).Trim()
        if($record.DisplayVersion -ne $version -or (Get-Item $installedFrontend).VersionInfo.FileVersion -ne "$version.0"){throw 'Wrong installed version'}
        if((Get-FileHash "$target\飞地.apk").Hash -ne (Get-FileHash "$root\artifacts\android\飞地.apk").Hash){throw 'Android APK differs from the release APK'}
        foreach($f in @('Enclave-GPL-3.0.txt','sources\Enclave-source.zip','sources\iPhoneMirror-GPL-source.zip','iUsbBridge-LICENSE.txt','Markdig-LICENSE.txt')){
            if(!(Test-Path -LiteralPath "$target\licenses\$f")){throw "Missing $f"}
        }
        $unwanted=@(Get-ChildItem -LiteralPath $target -Recurse -File | Where-Object { $_.Name -match '(\.(dmg|plist|p12|pfx|dpapi|trustcache|pem|key|keystore)$|^iUsbBridge.exe$|^iPhoneMirror.Driver.exe$|^Enclave.iOS.AirPlay.exe$)' })
        if($unwanted.Count){throw 'External component or private input in installer'}
        foreach($f in @('Enclave.AppleSupportSetup.exe','Enclave.iOS.Engine.exe','iPhoneMirror.Core.dll')){
            if((Get-FileHash "$installedIos\$f").Hash -ne (Get-FileHash "$root\artifacts\public-ios\adapter\$f").Hash){throw "Changed $f"}
        }
        Write-Output 'PASS: public APK, adapter and licenses verified. No external phone runtime before explicit import.'
    }
    $official=Join-Path $TestRoot 'official'
    Expand-Archive -LiteralPath (Join-Path $Inputs 'scrcpy.zip') -DestinationPath $official
    $officialCore=Join-Path $official 'scrcpy-win64-v5.0.1'
    foreach($file in Get-ChildItem -LiteralPath $officialCore -File){
        $installedFile=Join-Path $target "scrcpy-win64-v5.0.1\$($file.Name)"
        if(!(Test-Path -LiteralPath $installedFile) -or (Get-FileHash -LiteralPath $installedFile).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw "Installed upstream file mismatch: $($file.Name)"}
    }
    foreach($license in @('MiSans-LICENSE.pdf','Lucide-LICENSE.txt','Android-Platform-Tools-NOTICE.txt','FFmpeg-LGPL-2.1.txt','libusb-LGPL-2.1.txt','SDL-LICENSE.txt','dav1d-COPYING.txt','NSIS-COPYING.txt')){
        if(!(Test-Path -LiteralPath (Join-Path $target "licenses\$license"))){throw "Missing third-party notice: $license"}
    }
    foreach($archive in @('ffmpeg-9.0.2.tar.xz','libusb-1.0.30.tar.gz','SDL-3.4.18.tar.gz','dav1d-1.5.4.tar.xz')){
        if((Get-FileHash -LiteralPath (Join-Path $Inputs $archive)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $target "licenses\sources\$archive")).Hash){throw "Incorrect source archive: $archive"}
    }
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if($IosBuild){
        $appleTest=Join-Path $TestRoot 'EnclaveAppleSupportTests.exe'
        & $compiler /nologo /target:exe /platform:x64 /codepage:65001 /main:AppleSupportSetupTests /r:System.ServiceProcess.dll "/out:$appleTest" (Join-Path $PSScriptRoot 'AppleSupportSetup.cs') (Join-Path $PSScriptRoot 'AppleSupportSetupTests.cs')
        if($LASTEXITCODE -ne 0){throw 'Apple setup behavior test compilation failed.'}
        & $appleTest
        if($LASTEXITCODE -ne 0){throw 'Apple setup behavior test failed.'}
    }
    $smoke=Join-Path $target 'EnclavePayloadSmoke.exe'
    & $compiler /nologo /target:exe /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$smoke" (Join-Path $PSScriptRoot 'PayloadSmokeTest.cs')
    if($LASTEXITCODE -ne 0){throw 'Payload smoke test compilation failed.'}
    & $smoke
    if($LASTEXITCODE -ne 0){throw 'Payload smoke test failed.'}
    Remove-Item -LiteralPath $smoke
    & (Join-Path $target 'scrcpy-win64-v5.0.1\scrcpy.exe') --version | Select-Object -First 1
    if($LASTEXITCODE -ne 0){throw 'Packaged scrcpy cannot load its dependencies.'}

    if($PublicRuntimeZip){
        $importTest=Join-Path $target 'EnclaveImportTest.exe'
        & $compiler /nologo /target:exe /platform:x64 /codepage:65001 "/out:$importTest" "$PSScriptRoot\ImportSmoke.cs"
        if($LASTEXITCODE){throw 'Import test compile failed'}
        & $importTest $PublicRuntimeZip
        if($LASTEXITCODE){throw 'Import test failed'}
        Remove-Item -LiteralPath $importTest
        & "$installedIos\Enclave.iOS.Engine.exe" --verify-wired-driver-payload
        if($LASTEXITCODE){throw 'External driver check failed'}
        & "$installedIos\Enclave.AppleSupportSetup.exe" --check-installed
        if($LASTEXITCODE -notin @(0,1)){throw 'Apple status helper failed'}
        & "$root\scripts\test-ios-preview.ps1" -CandidateDirectory $target -UpstreamBridge
        $runtime=& "$installedIos\tools\iUsbBridge.exe" --check-runtime | ConvertFrom-Json
        if($LASTEXITCODE -ne 0 -or $runtime.runtime -ne 'ready'){throw 'Imported bridge is not ready'}
        Write-Output 'PASS: upstream bridge self-check and driver integrity, no driver installation.'
    }
    $uninstaller=Join-Path $target '卸载飞地.exe'
    $process=Start-Process -FilePath $uninstaller -ArgumentList '/S' -WindowStyle Hidden -Wait -PassThru
    if($process.ExitCode -ne 0){throw "Uninstaller failed: $($process.ExitCode)"}
    if(!(Test-Path -LiteralPath $sentinel) -or (Get-Content -LiteralPath $sentinel -Raw) -ne 'retain me'){throw 'Uninstall deleted or changed a user-created file.'}
    if((Test-Path -LiteralPath $installedFrontend) -or (Test-Path -LiteralPath $uninstallKey) -or (Test-Path -LiteralPath $appKey) -or (Test-Path -LiteralPath $group)){throw 'Uninstall left product files or registration behind.'}
    if(($IosBuild -or $PublicRuntimeZip) -and (Test-Path -LiteralPath $installedIos)){throw 'Uninstall left iOS runtime files behind.'}
    $didInstall=$false
    Write-Output 'PASS: per-user install, original payload hashes, notices, application load, shortcut, uninstall and unrelated-file preservation.'
} finally {
    if($didInstall){
        $record=Get-ItemProperty -LiteralPath $uninstallKey -ErrorAction SilentlyContinue
        $uninstaller=Join-Path $target '卸载飞地.exe'
        if($record.InstallLocation -eq $target -and (Test-Path -LiteralPath $uninstaller)){
            Start-Process -FilePath $uninstaller -ArgumentList '/S' -WindowStyle Hidden -Wait | Out-Null
        }
    }
    if(Test-Path -LiteralPath $TestRoot){
        $resolved=(Resolve-Path -LiteralPath $TestRoot).Path
        if(!$resolved.StartsWith($tempBase,[StringComparison]::OrdinalIgnoreCase) -or !(Split-Path $resolved -Leaf).StartsWith('EnclaveInstallerVerify-')){throw 'Refusing to clean an unexpected test path.'}
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
