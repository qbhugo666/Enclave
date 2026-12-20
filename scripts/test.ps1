param([switch]$Preview,[switch]$PublicRelease)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$testExe = Join-Path ([IO.Path]::GetTempPath()) ('FeiDiKuai-tests-' + [Guid]::NewGuid().ToString('N') + '.exe')
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $sources = @(Get-ChildItem "$root\src\*.cs" | ForEach-Object FullName)
    $icons=Get-ChildItem -LiteralPath "$root\assets\icons\lucide" -Filter '*.png' | ForEach-Object {"/resource:$($_.FullName),Enclave.Icons.$($_.BaseName).png"}
    if($PublicRelease){$icons+=@('/define:ENCLAVE_PUBLIC','/r:System.IO.Compression.dll')}
    if($Preview){$icons+='/define:ENCLAVE_PREVIEW'}
    & $compiler /nologo /unsafe+ /target:exe /platform:x64 /main:LayoutTests /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /resource:"$root\assets\brand\approved-icon.png,Enclave.BrandMark.png" /resource:"$root\assets\fonts\MiSans-Regular.ttf,Enclave.MiSans.ttf" /out:$testExe $icons $sources
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
    $theme = Get-Content "$root\src\Theme.cs" -Raw
    $version = [regex]::Match($theme, 'Version = "([^"]+)"').Groups[1].Value
    if ((Get-Content "$root\VERSION" -Raw).Trim() -ne $version) {throw 'Version mismatch'}
    if ((Get-Content "$root\src\AssemblyInfo.cs" -Raw) -notmatch ([regex]::Escape($version + '.0'))) {throw 'Assembly version mismatch'}
    Write-Output 'PASS: version metadata matches.'
} finally {
    if (Test-Path -LiteralPath $testExe) {Remove-Item -LiteralPath $testExe}
}
