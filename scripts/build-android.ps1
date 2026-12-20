param(
    [string]$Sdk=$env:ANDROID_SDK_ROOT,
    [string]$JavaHome=$env:JAVA_HOME,
    [switch]$PublicRelease
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if(!$Sdk){$Sdk=$env:ANDROID_HOME}
if(!$Sdk){$Sdk=Join-Path $env:LOCALAPPDATA 'Android\Sdk'}
if(!$JavaHome){$JavaHome=Split-Path (Split-Path (Get-Command javac.exe).Source)}
$android=Join-Path $Sdk 'platforms\android-35\android.jar'
$bt=Join-Path $Sdk 'build-tools\35.0.0'
$java=Join-Path $JavaHome 'bin\java.exe'
$src=Join-Path $root 'integrations\android\feidi'
$out=Join-Path $root 'artifacts\android'
$name='飞地.apk'
$tmp=Join-Path $out ([guid]::NewGuid().ToString('N'))
$version=(Get-Content "$root\VERSION" -Raw).Trim()
$v=[version]$version
$code=$v.Major*1000000+$v.Minor*1000+$v.Build
function Invoke-AndroidBuildTool([string]$Tool,[string[]]$Arguments){
    & $Tool @Arguments | Out-Host
    if($LASTEXITCODE){throw "Android build failed at $Tool"}
}
try{
    foreach($d in @('res\drawable-nodpi','gen','obj','dex')){New-Item -Path "$tmp\$d" -ItemType Directory -Force | Out-Null}
    Copy-Item -LiteralPath "$root\assets\brand\approved-icon.png" -Destination "$tmp\res\drawable-nodpi\brand.png"
    if(Test-Path "$src\res"){Copy-Item -Path "$src\res\*" -Destination "$tmp\res" -Recurse}
    Invoke-AndroidBuildTool "$bt\aapt2.exe" @('compile','--dir',"$tmp\res",'-o',"$tmp\resources.zip")
    Invoke-AndroidBuildTool "$bt\aapt2.exe" @('link','-o',"$tmp\raw.apk",'-I',$android,'--manifest',"$src\AndroidManifest.xml",'--java',"$tmp\gen",'--version-code',$code,'--version-name',$version,"$tmp\resources.zip")
    $sources=@(Get-ChildItem -Path $src,"$tmp\gen" -Filter '*.java' -Recurse | ForEach-Object FullName)
    Invoke-AndroidBuildTool "$JavaHome\bin\javac.exe" (@('--release','8','-encoding','UTF-8','-cp',$android,'-d',"$tmp\obj")+$sources)
    Invoke-AndroidBuildTool "$JavaHome\bin\jar.exe" @('cf',"$tmp\classes.jar",'-C',"$tmp\obj",'.')
    Invoke-AndroidBuildTool $java @('-cp',"$bt\lib\d8.jar",'com.android.tools.r8.D8','--release','--min-api','26','--lib',$android,'--output',"$tmp\dex","$tmp\classes.jar")
    Invoke-AndroidBuildTool "$JavaHome\bin\jar.exe" @('uf',"$tmp\raw.apk",'-C',"$tmp\dex",'classes.dex')
    Invoke-AndroidBuildTool "$bt\zipalign.exe" @('-f','4',"$tmp\raw.apk","$tmp\aligned.apk")
    # Keep the release signer separate from development keys and outside the tree.
    $keyDir=Join-Path $env:LOCALAPPDATA 'EnclaveBuild\android'
    $identity='CN=Feidi local development'
    if($PublicRelease){
        $keyDir=Join-Path $keyDir 'public'
        $identity='CN=Feidi Enclave Android'
    }
    New-Item -ItemType Directory -Path $keyDir -Force | Out-Null
    $key=Join-Path $keyDir 'local.p12'
    $pass=Join-Path $keyDir 'local.dpapi'
    if((Test-Path $pass) -and !(Test-Path $key)){throw 'Missing existing signing key. Restore the original key before updating.'}
    if(!(Test-Path $pass)){
        if(Test-Path $key){throw 'Missing local signing credential'}
        ConvertFrom-SecureString (ConvertTo-SecureString ([guid]::NewGuid().ToString('N')) -AsPlainText -Force) | Set-Content -Encoding ASCII -LiteralPath $pass
    }
    $env:FEIDI_LOCAL_SIGN_PASS=([pscredential]::new('local', (ConvertTo-SecureString (Get-Content $pass)))).GetNetworkCredential().Password
    if(!(Test-Path $key)){
        Invoke-AndroidBuildTool "$JavaHome\bin\keytool.exe" @('-genkeypair','-keystore',$key,'-storetype','PKCS12','-storepass:env','FEIDI_LOCAL_SIGN_PASS','-alias','feidi','-keyalg','RSA','-keysize','3072','-validity','9000','-dname',$identity)
    }
    Invoke-AndroidBuildTool $java @('-jar',"$bt\lib\apksigner.jar",'sign','--ks',$key,'--ks-pass','env:FEIDI_LOCAL_SIGN_PASS','--v4-signing-enabled','false','--out',"$tmp\checked.apk","$tmp\aligned.apk")
    Invoke-AndroidBuildTool $java @('-jar',"$bt\lib\apksigner.jar",'verify',"$tmp\checked.apk")
    Invoke-AndroidBuildTool "$bt\zipalign.exe" @('-c','4',"$tmp\checked.apk")
    Move-Item -LiteralPath "$tmp\checked.apk" -Destination "$out\$name" -Force
    Get-FileHash -LiteralPath "$out\$name"
}finally{
    Remove-Item Env:FEIDI_LOCAL_SIGN_PASS -ErrorAction SilentlyContinue
    if((Split-Path $tmp -Parent) -eq $out -and (Split-Path $tmp -Leaf) -match '^[0-9a-f]{32}$' -and (Test-Path -LiteralPath $tmp)){Remove-Item -LiteralPath $tmp -Recurse -Force}
}
