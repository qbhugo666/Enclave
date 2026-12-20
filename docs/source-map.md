[首页](../README.md) · [English](../README.en.md)

# 源码地图 · Source map

**0.16.1** · Windows x64 · C# / WinForms · Java

从 [MainWindow](../src/Enclave.cs) 和 [连接主页](../src/ConnectionHome.cs) 开始。投屏程序独立运行。前端管理窗口、会话和输入。安卓分享端仅在需要接收一张图片时使用。

Start with [MainWindow](../src/Enclave.cs) and the [connection picker](../src/ConnectionHome.cs). The frontend owns the window, session and input. The engine runs as a separate process. The Android share target is optional.

| 路径 · Path | 从哪里读 · Entry points |
| --- | --- |
| USB / Wi-Fi | [Device selection](../src/Connection.cs) · [Wireless pairing](../src/AndroidWirelessPairing.cs) · [Session binding](../src/UsbSessionBinding.cs) |
| 画面 · Video | [Launch arguments](../src/MirrorArguments.cs) · [Quality presets](../src/StreamPreset.cs) · [Window fit](../src/ScreenFit.cs) |
| 键鼠 · Input | [Mouse and gestures](../src/MirrorInputPanel.cs) · [Windows IME](../src/WindowsImeInput.cs) · [Control channel](../src/ScrcpyControlSession.cs) |
| 文字 · Text | [Clipboard sync](../src/ClipboardSync.cs) · [Lifecycle](../src/MainWindow.Interaction.cs) |
| 文件 · Files | [Send to phone](../src/FileTransfer.cs) · [Android share target](../integrations/android/feidi/) · [Receive on PC](../src/AndroidImageLink.cs) |
| 窗口 · UI | [Edge controls](../src/EdgeChromeHost.cs) · [Theme](../src/Theme.cs) · [Help](../src/ConnectionGuide.cs) |
| 诊断 · Diagnostics | [Report](../src/DiagnosticReport.cs) · [Local logs](../src/SessionLogStore.cs) |

## iOS

**可读源码，可运行模拟测试。** [适配层](../integrations/iphone/)包含引擎入口、连接与设备绑定、画面与控制协调、USB 采集改动。[电脑端组件准备逻辑](../packaging/AppleSupportSetup.cs)和[模拟测试](../packaging/AppleSupportSetupTests.cs)可单独查阅。Windows 主程序保留平台选择页。选择 iPhone 仍需完整运行组件，公开版没有提供这一套文件。

**Integration sources and simulated tests.** The [iOS adapters](../integrations/iphone/) cover process startup, device identity, display and input coordination, and USB capture changes. The Apple support helper and its test doubles are separate. The visible iPhone entry needs a runtime that the public build does not include. The [licensing notes](../THIRD_PARTY_NOTICES.md) explain the boundary.

## 测试 · Tests

先运行[构建步骤](quickstart.md)，再在 Windows 的项目根目录运行以下命令。手机与私人数据均不参与这组测试。

[Build the frontend](quickstart.en.md) first. Run in PowerShell from the repository root. These commands use synthetic input and hardware substitutes.

```powershell
$app = '.\artifacts\build\飞地Enclave.exe'
.\scripts\test.ps1
.\scripts\test-photo-grid.ps1 -Frontend $app
.\scripts\test-photo-grid.ps1 -Frontend $app -Desktop
.\scripts\test-runtime.ps1 -Frontend $app -Samples 1
```

iOS 测试另需 .NET 10 SDK。第一条测试命令运行模拟引擎。第二条还会在带有 OCR 语言的 Windows 上运行窗口集成测试，适合在空闲的独立桌面上运行。中途切换窗口可能触发保护性取消。

For iOS tests, install the .NET 10 SDK. The second test command adds host-window integration on Windows with OCR available. Run it in an idle desktop session. Focus changes can interrupt the simulated handoff.

```powershell
$dotnet = (Get-Command dotnet.exe).Source
.\scripts\test-ios-reconnect.ps1 -Dotnet $dotnet
.\scripts\test-ios-reconnect.ps1 -Dotnet $dotnet -Frontend $app
```

**验证范围 · Scope**　以上测试可以发现事件分发、文件内容、会话切换和状态回退错误。它们不能证明任何特定手机的授权、真实触控、出画、稳定性或延迟。The fixtures check routing, transferred bytes and session transitions. Physical-device compatibility, permissions, latency and touch behavior require separate hardware testing.
