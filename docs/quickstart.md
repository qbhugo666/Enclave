[飞地首页](../README.md) · [English](quickstart.en.md)

# 第一次把安卓手机连到 Windows

## 1　安装飞地

[下载 Windows x64 安装包](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe)。双击安装，在开始菜单打开 **飞地 Enclave**，选择 **Android**。无需编译。安装包暂未签名，可先核对[校验值](https://github.com/qbhugo666/Enclave/releases/tag/v0.16.2)。连接 iPhone 请看[首次导入](iphone.md)。

<details>
<summary>开发者可选 · 用 PowerShell 7 从源码构建 Android 桌面程序</summary>

[下载源码](https://github.com/qbhugo666/Enclave/archive/refs/heads/main.zip)并解压。在能看到 `build.ps1` 的目录里打开 PowerShell，运行

```powershell
.\scripts\prepare-android.ps1
```

脚本从官方站点下载 [scrcpy Windows x64 压缩包](https://github.com/Genymobile/scrcpy/releases/tag/v5.0.1)和 [MiSans 字体包](https://hyperos.mi.com/font/zh/download/)，共约 239 MB。只提取需要的字体。脚本校验 scrcpy 压缩包和字体文件的 SHA-256，编译 Windows 应用。它不会安装系统字体、手机应用或 Apple 组件。

打开 `artifacts\build\飞地Enclave.exe`。如果要移动程序，请连同旁边的 `scrcpy-win64-v5.0.1` 目录一起移动。源码预览中的 iPhone 入口需要另外的组件，先选 **Android**。

</details>

## 2　选一种连接方式

![连接入口和菜单](media/gallery.png)

| 你手边有 | 在手机上 | 在飞地里 |
| --- | --- | --- |
| USB 数据线 | 打开开发者选项中的「USB 调试」，插线并在手机上核对电脑指纹、确认授权 | 选择「有线连接」 |
| 支持无线调试的 Android 11+ 手机 | 连入与电脑互通的可信局域网，打开「开发者选项 → 无线调试 → 使用配对码配对设备」，保持弹窗打开 | 选择「无线连接」，首次配对时输入六位码。没找到时按提示填写配对窗口里的地址和端口 |
| 想用线设置无线 | 插线，开启 USB 调试并授权，电脑和手机连接同一可信网络 | 选择「无线连接」，如果出现配对页，点「用数据线设置」。等无线画面出现后再拔线 |

不同品牌的设置位置有差异，可从右上角「… → 使用教程」选择品牌。配对码属于调试授权信息，请勿发到 Issues。详见 [Android 官方调试指南](https://developer.android.com/tools/adb?hl=zh-cn)。

勾选「下次自动连接」即可记住选择。若要删除电脑端的记录，在 Android 页打开「… → 更多设置 → 忘记无线设备」。手机端撤销授权需在手机设置中单独完成。**用线设置无线**会在手机上启用 ADB TCP 端口 5555。只在可信网络使用，结束后可对已选设备执行 `adb -s <设备地址:5555> usb` 恢复 USB 模式。仅删除连接记录不会关闭端口。

## 3　试试输入和文件

- 点进手机输入框，使用电脑输入法。部分安全输入框可能限制粘贴。电脑和手机之间自动同步新复制的文字需要在「… → 同步剪贴板」手动打开。共享设备上请保持关闭，避免带出验证码等敏感内容。
- 将电脑文件拖到投屏里。相册暂未刷新时，在文件管理器查看 `DCIM/Enclave`。其他文件在 `Download/Enclave`。
- 能看到画面却点不动时，先检查手机是否仍允许调试。部分小米设备还需打开「USB 调试（安全设置）」，详见 [scrcpy 的设备要求](https://github.com/Genymobile/scrcpy/tree/v5.0.1#prerequisites)。

<a id="share"></a>

## 可选　从相册分享一张图片到电脑

安卓 8.0 及以上可[直接下载飞地 APK](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk)，也可把安装目录里的飞地.apk 传到手机。核对来源后，在手机上按系统提示安装。

<details>
<summary>开发者可选 · 自行编译 APK</summary>

手机端要求 Android 8.0 及以上。装好 JDK 17、Android SDK Platform 35 和 Build Tools 35.0.0，设置 `JAVA_HOME` 及 `ANDROID_SDK_ROOT`，在项目根目录运行

```powershell
.\scripts\build-android.ps1
```

构建出的 `artifacts\android\飞地.apk` 使用本机生成的开发密钥签名。将它复制到自己的手机并按系统提示安装。密钥存放在 `%LOCALAPPDATA%\EnclaveBuild\android`，请妥善保管，不要提交到 Git。

</details>

保持电脑端连接，按下面三步操作。如果来源只提供了压缩图，飞地拿到的也会是压缩图。需要原文件时，先在来源应用中选「原图」。只有来源支持 Android 跨应用拖放时才适合用「更多设置 → 从手机拖图」。

![选一张，分享给飞地，保存到桌面](media/share.png)

## 构建问题

- **离线构建**　提前准备两个官方 ZIP，把示例路径换成你的路径。`.\scripts\prepare-android.ps1 -FontZip .\MiSans.zip -ScrcpyZip .\scrcpy-win64-v5.0.1.zip`
- **文件校验失败**　核对 [scrcpy 官方摘要](https://github.com/Genymobile/scrcpy/blob/v5.0.1/doc/windows.md) 和[字体版本记录](../assets/fonts/MiSans-SOURCE.md)。若上游已换包，请提交问题并保留校验。不要直接忽略失败。
- **无法运行脚本**　如果系统限制脚本，先检查下载来源和脚本内容，遵循本机脚本运行策略。公司电脑请联系管理员。
- **找不到投屏组件**　核对程序旁的目录层级，确保 `scrcpy-win64-v5.0.1\scrcpy.exe` 可用。若程序已在运行，更新前请先正常退出。

[反馈问题](https://github.com/qbhugo666/Enclave/issues/new/choose) · [测试说明](source-map.md)
