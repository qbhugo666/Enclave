param(
    [Parameter(Mandatory=$true)][string]$Runtime,
    [string]$Source,
    [string]$PortableTools
)
# Run in an x64 MSVC developer shell with the Windows SDK, or supply the
# extracted VS 14.44 + SDK 26100 tool directories used by the offline build.
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$false
$root=Split-Path $PSScriptRoot -Parent
if(!$Source){$Source=Join-Path $root 'artifacts\ios-latest\upstream'}
$Source=(Resolve-Path -LiteralPath $Source).Path
$Runtime=(Resolve-Path -LiteralPath $Runtime).Path
if($PortableTools){$tools=(Resolve-Path -LiteralPath $PortableTools).Path}
$commit='36f804dac1d81536ccf0fda6ecaa559331cc651e'
if((& git -C $Source rev-parse HEAD) -ne $commit){throw 'Wrong iPhoneMirror revision'}
$id=[guid]::NewGuid().ToString('N').Substring(0,12)
$relative="artifacts/ios-core/$id"
$work=Join-Path $root $relative
$obj=Join-Path $work 'obj'
New-Item -ItemType Directory -Path $obj | Out-Null
$previous=@($env:Path,$env:INCLUDE,$env:LIB)
Push-Location $obj
try {
    # Never overlay a few changed .cpp/.h files on the upstream directory.
    # MSVC searches quoted includes relative to the including file first.
    $archive=Join-Path $work 'core.tar'
    & git -C $Source archive --format=tar --output=$archive $commit -- src/Core/src src/Core/include src/Core/resources src/Shared/Devices/AppleDisplayCatalog.generated.h 'src/WirelessHost/*.h' third_party/libusb/include third_party/libusb/lib/x64 third_party/libusb-win32/include third_party/libusb-win32/lib/x64
    if($LASTEXITCODE){throw 'Failed to export the pinned core'}
    & tar.exe -xf $archive -C $work
    if($LASTEXITCODE){throw 'Failed to unpack the pinned core'}
    Remove-Item -LiteralPath $archive
    Copy-Item -LiteralPath "$work\src\Core\src" -Destination "$work\baseline" -Recurse
    $patch=Join-Path $root 'integrations\iphone\usb-verified-handle.patch'
    & git -C $root apply --no-index --directory=$relative $patch
    if($LASTEXITCODE){throw 'Failed to apply USB transport patch'}
    $src="$work\src\Core\src"
    if(!(Select-String -Quiet -SimpleMatch 'preflight_context_' "$src\Capture\CaptureSession.h") -or
       !(Select-String -Quiet -SimpleMatch 'take_verified' "$src\Transport\QtUsbTransport.cpp")){
        throw 'USB patch was not applied to the build tree'
    }
    if($PortableTools){
        $vc="$tools\VC\Tools\MSVC\14.44.35207"
        $h="$tools\sdk\Include\10.0.26100.0"
        $env:Path="$vc\bin\Hostx64\x64;$tools\sdk\bin\10.0.26100.0\x64;$env:Path"
        $env:INCLUDE="$vc\include;$h\ucrt;$h\shared;$h\um;$h\winrt;$h\cppwinrt"
        $env:LIB="$vc\lib\x64;$tools\sdk\um\x64;$tools\sdk\ucrt\x64"
    }
    $compiler=(Get-Command cl.exe -CommandType Application | Select-Object -First 1).Source
    $linker=Join-Path (Split-Path $compiler -Parent) 'link.exe'
    $includes="$work\src\Core\include;$work\src\WirelessHost;$work\third_party\libusb\include;$work\third_party\libusb-win32\include;$env:INCLUDE"
    $env:INCLUDE="$src;$includes"
    $env:LIB="$work\third_party\libusb\lib\x64;$work\third_party\libusb-win32\lib\x64;$env:LIB"
    $flags='/nologo /std:c++20 /permissive- /EHsc /utf-8 /O2 /MT /W3 /DUNICODE /D_UNICODE /DWIN32_LEAN_AND_MEAN /DNOMINMAX /DIPHONEMIRROR_CORE_EXPORTS /DNDEBUG'.Split(' ')
    $libs='kernel32.lib user32.lib gdi32.lib winspool.lib comdlg32.lib advapi32.lib shell32.lib ole32.lib oleaut32.lib uuid.lib odbc32.lib odbccp32.lib ws2_32.lib bcrypt.lib setupapi.lib cfgmgr32.lib mfplat.lib mf.lib mfuuid.lib wmcodecdspuuid.lib d3d11.lib d3dcompiler.lib dcomp.lib dxgi.lib avrt.lib winhttp.lib delayimp.lib libusb-1.0.lib libusb0-dynamic.lib'.Split(' ')
    $cpp=@(Get-ChildItem -LiteralPath $src -File -Recurse -Filter '*.cpp' | Sort-Object FullName)
    if($cpp.Count -ne 21 -or ($cpp | Group-Object BaseName | Where-Object Count -gt 1)){throw 'Unexpected native source list'}
    $files=$cpp.FullName
    $objects=@($cpp | ForEach-Object {$_.BaseName+'.obj'})
    $version=(Get-Content -LiteralPath "$root\VERSION" -Raw).Trim()
    $rc=Get-Content -LiteralPath "$work\src\Core\resources\iPhoneMirror.Core.rc.in" -Raw
    $rc.Replace('@IPHONEMIRROR_FILE_VERSION@','1,8,5,0').Replace('@IPHONEMIRROR_VERSION@',"1.8.5-pre4+enclave.$version") | Set-Content -Encoding ascii -LiteralPath 'core.rc'
    & rc.exe /nologo /focore.res core.rc
    if($LASTEXITCODE){throw 'Native resource compilation failed'}
    & $compiler @flags /c /Z7 /MP5 /showIncludes @files *> .\compile.log
    if($LASTEXITCODE){
        Get-Content .\compile.log | Where-Object {$_ -match 'error |fatal |错误'} | Select-Object -First 10 | Out-Host
        throw "Native compilation failed in $obj"
    }
    $seen=@{}
    foreach($line in (Get-Content .\compile.log)){
        if($line -match '([A-Za-z]:[\\/].*?[\\/](CaptureSession|QtUsbTransport)\.h)\s*$'){
            $header=[IO.Path]::GetFullPath($Matches[1])
            if(!$header.StartsWith("$src\",[StringComparison]::OrdinalIgnoreCase)){throw "Foreign core header: $header"}
            $seen[$header]=$true
        }
    }
    if($seen.Count -ne 2){throw 'Could not verify the USB and capture headers'}
    $name='iPhoneMirror.Core.dll'
    & $linker /NOLOGO /DLL /MACHINE:X64 /INCREMENTAL:NO /OPT:REF /OPT:ICF /DYNAMICBASE /NXCOMPAT /Brepro /DEBUG:FULL /PDB:iPhoneMirror.Core.pdb '/PDBALTPATH:%_PDB%' /MAP:core.map "/OUT:$name" /DELAYLOAD:libusb0.dll @objects core.res @libs | Out-Host
    if($LASTEXITCODE){throw 'Native link failed'}
    function Get-CoreEntryPoints([string]$File){
        $rows=& $linker /dump /nologo /exports $File
        if($LASTEXITCODE){throw 'Could not read Core exports'}
        foreach($row in $rows){if($row -match '^\s*(\d+)\s+[0-9A-F]+\s+[0-9A-F]+\s+(\S+)'){"$($Matches[1]) $($Matches[2])"}}
    }
    $expected=@(Get-CoreEntryPoints "$Runtime\$name")
    $actual=@(Get-CoreEntryPoints "$obj\$name")
    if(!$expected.Count -or (Compare-Object $expected $actual)){throw 'Native entry points differ from the upstream runtime'}
    Write-Host "PASS: $($cpp.Count) translation units, one header tree, $($expected.Count) matching exports."
    foreach($file in @('libusb-1.0.dll','libusb0.dll')){Copy-Item -LiteralPath "$Runtime\$file" -Destination $obj}
    $layout="$src\ios-capture-layout-test.cpp"
    Copy-Item -LiteralPath "$PSScriptRoot\ios-capture-layout-test.cpp" -Destination $layout
    & $compiler @flags /Fetest-layout.exe $layout @objects /link /INCREMENTAL:NO /OPT:REF /DELAYLOAD:libusb0.dll @libs | Out-Host
    if($LASTEXITCODE){throw 'Capture boundary test compilation failed'}
    & .\test-layout.exe | Out-Host
    if($LASTEXITCODE){throw 'Capture allocation boundary test failed'}
    # Compile the same transport behavior test twice. Never link the old
    # transport to the modified CaptureSession implementation.
    $test=Join-Path $PSScriptRoot 'ios-usb-handle-test.cpp'
    foreach($variant in @('baseline','patched')){
        $tree=if($variant -eq 'baseline'){"$work\baseline"}else{$src}
        $env:INCLUDE="$tree;$includes"
        $testObj=New-Item -ItemType Directory -Path "$obj\$variant"
        & $compiler @flags /Gy "/Fo$($testObj.FullName)\" "/Fetest-$variant.exe" $test "$tree\Transport\LibUsb0Transport.cpp" "$tree\Logging.cpp" /link /INCREMENTAL:NO /OPT:REF @libs | Out-Host
        if($LASTEXITCODE){throw "Transport fixture compilation failed ($variant)"}
        $result=& ".\test-$variant.exe"
        $exit=$LASTEXITCODE
        Write-Host "$variant ($exit) $result"
        if($variant -eq 'baseline'){
            if($exit -ne 3 -or $result -notmatch 'Apple USB device not found by serial or physical port'){throw 'Original failure was not reproduced'}
        } elseif($exit -ne 0){throw 'USB regression test failed'}
    }
    Write-Output "$obj\$name"
} finally {
    Pop-Location
    $env:Path,$env:INCLUDE,$env:LIB=$previous
}
