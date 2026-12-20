param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'artifacts\build'),
    [switch]$Preview,
    [switch]$PublicRelease
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem "$PSScriptRoot\src\*.cs" | Where-Object Name -NotLike '*Tests.cs' | ForEach-Object FullName)
$icons=Get-ChildItem -LiteralPath "$PSScriptRoot\assets\icons\lucide" -Filter '*.png' | ForEach-Object {"/resource:$($_.FullName),Enclave.Icons.$($_.BaseName).png"}
$profile=@()
if($PublicRelease -and $Preview){throw 'Choose one application profile.'}
if($PublicRelease){$profile+=@('/define:ENCLAVE_PUBLIC','/r:System.IO.Compression.dll')}
if($Preview){$profile+='/define:ENCLAVE_PREVIEW'}
& $compiler /nologo /unsafe+ /target:winexe /platform:x64 /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /resource:"$PSScriptRoot\assets\brand\approved-icon.png,Enclave.BrandMark.png" /resource:"$PSScriptRoot\assets\fonts\MiSans-Regular.ttf,Enclave.MiSans.ttf" /resource:"$PSScriptRoot\assets\icons\lucide\LICENSE,Enclave.Lucide.LICENSE" /out:"$OutputDirectory\飞地Enclave.exe" /win32icon:"$PSScriptRoot\飞地Enclave.ico" $profile $icons $sources
if ($LASTEXITCODE -ne 0) { throw '编译失败' }
Get-FileHash -LiteralPath "$OutputDirectory\飞地Enclave.exe" -Algorithm SHA256
