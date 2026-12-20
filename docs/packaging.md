# 构建 0.16.2 公开预览版 · Rebuilding the public preview

一般用户请直接使用 [Release](https://github.com/qbhugo666/Enclave/releases/tag/v0.16.2)。本页供开发者复查。Use the installer for daily use. These instructions reproduce the public build configuration, not the original signing key.

## 依赖 · Inputs

Windows x64，PowerShell 7，Git，.NET Framework 4.x，.NET 10 SDK，MSVC x64 C++20 与 Windows 11 SDK 26100。打开 x64 Developer PowerShell。手机分享端需要 JDK 17、Android Platform 35 与 Build Tools 35.0.0，设置 `JAVA_HOME` 和 `ANDROID_SDK_ROOT`。

Put the following checked inputs under `artifacts\packaging-inputs`. The packaging script checks every hash. Use a clean checkout. No signing key belongs in this directory.

| 文件 | 来源 | SHA-256 |
|---|---|---|
| `scrcpy.zip` | [scrcpy 5.0.1 官方 Win64 发布包](https://github.com/Genymobile/scrcpy/releases/tag/v5.0.1) | `b12a2c4ee8be317422451fc7dcf8ee20a71b5ea7ef9ad73ddd825a25316227a5` |
| `nsis-3.12.zip` | [NSIS 3.12](https://sourceforge.net/projects/nsis/files/NSIS%203/3.12/)，哈希取自 [NSIS 发布记录](https://github.com/NSIS-Dev/release-data) | `56581f90db321581c5381193d796fffcf2d24b2f8fed2160a6c6a3baa67f2c4f` |
| `platform-tools.zip` | [Google Platform-Tools 37.0.1](https://dl.google.com/android/repository/platform-tools_r37.0.1-win.zip) | `45f4d63113e895ebde0c90f194099a4676b6ac653bd28d54314a9e022bbc1a99` |
| `ffmpeg-9.0.2.tar.xz` | [FFmpeg 9.0.2](https://ffmpeg.org/releases/ffmpeg-9.0.2.tar.xz) | `8c3850283eb25fa026482078a04051e0be17347b09ef81a0849bec15a96e002e` |
| `libusb-1.0.30.tar.gz` | [libusb 1.0.30](https://github.com/libusb/libusb/archive/refs/tags/v1.0.30.tar.gz) | `2ae28adb0bb9558c86135c4e1c11b320b0805461e207a64a6e520a114094bf07` |
| `SDL-3.4.18.tar.gz` | [SDL 3.4.18](https://github.com/libsdl-org/SDL/archive/refs/tags/release-3.4.18.tar.gz) | `c4b08b950bd29d83caae0ab8d884298d27046a9d30700fb42841c50992665c90` |
| `dav1d-1.5.4.tar.xz` | [dav1d 1.5.4](https://downloads.videolan.org/pub/videolan/dav1d/1.5.4/dav1d-1.5.4.tar.xz) | `686616b7c69eb88d44459391ab25cac13b6647a3b288835c5784e71c1514a5c5` |

从[原作者发布页](https://github.com/RayrenSX/iPhoneMirror/releases/tag/v1.8.5-pre4)合法取得 `iPhoneMirror-v1.8.5-pre4-win-x64.zip`，放在同一输入目录，校验值见 [iPhone](iphone.md)。请勿将输入目录或本地生成的运行目录公开。The iPhone ZIP is a local build input. Its runtime files are excluded from the installer. The full pinned GPL code used to build the adapter and core is also archived in the installer. Sources for the imported external runtime remain with their respective authors.

## PowerShell

```powershell
$inputs = (Resolve-Path .\artifacts\packaging-inputs).Path
$zip = Join-Path $inputs 'iPhoneMirror-v1.8.5-pre4-win-x64.zip'
$net = (Get-Command dotnet.exe).Source
$up = Join-Path $PWD 'artifacts\upstream'
git clone --branch v1.8.5-pre4 --depth 1 https://github.com/RayrenSX/iPhoneMirror.git $up
.\scripts\prepare-android.ps1 -ScrcpyZip "$inputs\scrcpy.zip"
.\build.ps1 -PublicRelease
.\scripts\build-android.ps1 -PublicRelease
.\scripts\build-ios-adapter.ps1 -Source $up -RuntimeZip $zip -Dotnet $net
.\scripts\test.ps1 -PublicRelease
$exe = (Resolve-Path '.\artifacts\build\飞地Enclave.exe').Path
$out = Join-Path $PWD 'artifacts\Enclave-Public.exe'
.\packaging\build-test-installer.ps1 -PublicRelease -Inputs $inputs -OutputFile $out -Frontend $exe -SourceCommit (git rev-parse HEAD)
$test = Join-Path $env:TEMP ('EnclaveInstallerVerify-' + [guid]::NewGuid().ToString('N'))
.\packaging\verify-test-installer.ps1 -Installer $out -Inputs $inputs -TestRoot $test -Frontend $exe -PublicRuntimeZip $zip
```

验证只适用于没有安装公开预览版的独立测试账户。验证器在临时目录安装和卸载，核对菜单、依赖、文件和回退。它会从指定 ZIP 临时导入组件，检查运行环境，不安装驱动，不替代真机验收。APK 签名文件由构建者保管。自己签名的包与公开包无法互相覆盖。

Use a clean Windows test account for the install and uninstall test. It checks local import, startup and cleanup without installing drivers or testing physical devices. To review the separate development build, see [bridge changes and licensing](../integrations/iphone/README.md) and [local recipe](../scripts/build-ios-preview.ps1). This recipe also requires Windows x64 Python 3.13 and builds the noncommercial bridge. Never use its output as the public installer input.
