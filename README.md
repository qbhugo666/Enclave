<p align="center">
  <strong>简体中文</strong> · <a href="README.en.md">English</a>
</p>

<p align="center">
  <a href="https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe"><img src="docs/media/download.svg" alt="下载飞地 Windows x64 安装包" width="362"></a><br>
  <strong>Windows 10 / 11 · 0.16.2 预览版</strong>　·　
  <a href="https://github.com/qbhugo666/Enclave/releases/tag/v0.16.2">更新与校验</a>　·　
  <a href="https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk">可选手机端 APK</a>　·　
  <a href="docs/iphone.md">iPhone 首次连接</a>
</p>

![飞地 Enclave · 在一个空间里，操控另一个世界。](docs/media/cover.png)

<h1 align="center">飞地 Enclave</h1>

<p align="center"><strong>把安卓手机放进 Windows 桌面。用手边的鼠标、键盘和输入法，接着做手上的事。</strong></p>

<p align="center">
  <a href="docs/quickstart.md"><strong>开始使用</strong></a>　·　
  <a href="https://github.com/qbhugo666/Enclave/archive/refs/heads/main.zip">下载源码 ZIP</a>　·　
  <a href="docs/source-map.md">读源码</a>　·　
  <a href="https://github.com/qbhugo666/Enclave/issues">反馈问题</a>
</p>

在电脑上写完一段话，想发到手机里。拍了一张照片，想放进手边的文档。为了这点小事，我们常常得先把文件发给自己。

飞地让手机成为桌面上的一个窗口。它把 [scrcpy](https://github.com/Genymobile/scrcpy) 的画面、鼠标操作和 Windows 输入法放到一起。**免费，无需注册、激活码或绑定电脑。** 手机只需授权调试，日常投屏和控制无需安装手机端。

**Android**　[运行 Windows 安装包](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe)，打开飞地，选择 Android。USB 和无线连接、键鼠控制、中文输入、剪贴板同步、文件传输都已打包。从手机分享图片到电脑时才需要随附的 APK。Windows 安装包暂未签名。

**iPhone · 实验功能**　内置飞地编译的 iPhoneMirror 适配程序。首次使用需在本机导入[原作者发布的 ZIP](docs/iphone.md)，无线画面从 iPhone 的「屏幕镜像」进入。触控组件有单独的非商业许可。[画面与触控的实现](docs/iphone.md) · [构建方法](docs/packaging.md)

## 两块屏幕，一副键鼠

**用平时的输入法打字。** 点一下投屏里的输入框，在电脑上打中文、选词。打开「同步剪贴板」，电脑复制的文字就能在手机上粘贴，手机复制的文字也能在电脑上用。什么时候粘贴，由你决定。

![模拟演示 · 在电脑上复制一行笔记，切到飞地窗口，在手机里粘贴](docs/media/text.gif)

**把文件拖进手机。** 从资源管理器拖到飞地窗口。照片和视频放进 `DCIM/Enclave`，其他文件放进 `Download/Enclave`。遇到同名文件会另存一份。

![模拟演示 · 从电脑拖入一张图片，手机把它保存在 DCIM 文件夹](docs/media/files.gif)

**把一张照片带回电脑。** 安装可选的 [安卓端「飞地」](docs/quickstart.md#share) 后，在相册里选中一张图，点「分享 → 飞地 → 保存到电脑桌面」。传输的是来源应用交给飞地的图片文件。支持系统跨应用拖放的应用，还可以试用「从手机拖图」。

![单图分享示意 · 在相册选一张，分享给飞地，保存到桌面](docs/media/share.png)

<sub>封面和动图使用飞地窗口控件与虚构的示例内容。分享流程为示意图。真实文件质量取决于来源应用提供的版本。动图节奏不代表传输速度。</sub>

## 鼠标移到边缘，工具才出现

上下控制栏一起展开，返回、主页和最近任务就在手边。把窗口置顶，开夜间模式，或者选「适合当前屏幕」，给上下控制栏留出空间。

![飞地真实控件 · 系统选择、有线和无线、夜间配对页、更多菜单](docs/media/gallery.png)

- **第一次连接**　可以插数据线，也可以在支持无线调试的 Android 11 及以上设备上输入六位配对码。
- **下一次连接**　勾选「下次自动连接」，飞地会尝试沿用上次的方式。换了网络、重启手机或撤销授权后，可能需要重新准备。
- **画质和帧率**　流畅、默认、清晰三个选项调整画面尺寸和码率。帧率读数显示电脑实际渲染的画面，静止时数值会下降。

## 从源码启动（开发者）

在 Windows x64 上安装 [Git](https://git-scm.com/downloads/win)，打开 [PowerShell 7](https://learn.microsoft.com/zh-cn/powershell/scripting/install/install-powershell-on-windows)。也可以直接[下载并解压源码](https://github.com/qbhugo666/Enclave/archive/refs/heads/main.zip)，在解压后的目录执行最后两行。

```powershell
git clone https://github.com/qbhugo666/Enclave.git
cd Enclave
.\scripts\prepare-android.ps1
& '.\artifacts\build\飞地Enclave.exe'
```

准备脚本从官方站点下载 scrcpy 5.0.1 和小米 MiSans 字体包，核验后在本机编译。以后直接双击生成的程序即可。首次授权、无线配对、离线构建和常见问题见 **[上手指南](docs/quickstart.md)**。

## 一起把它做得更顺手

最有用的反馈，往往是一个具体的瞬间。比如「插线可以，拔线后第一次点无线没反应」。请带上系统版本、连接方式和复现步骤，隐去个人信息。也欢迎提交翻译、兼容性修复和能复现问题的测试。

[提交问题](https://github.com/qbhugo666/Enclave/issues/new/choose) · [参与贡献](CONTRIBUTING.md) · [源码地图与测试](docs/source-map.md)

## 致谢与许可

飞地的起点是 [Genymobile 的 scrcpy](https://github.com/Genymobile/scrcpy)。感谢 Romain Vimont（[rom1v](https://github.com/rom1v)）和每位贡献者，把 Android 的画面和控制带进电脑。飞地建立在这份工作之上。

感谢 [RayrenSX 的 iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror) 为 iPhone 适配提供基础。基于 iUsbBridge，作者：RayrenSX。[原项目](https://github.com/RayrenSX/iUsbBridge) · [非商业许可与飞地改动](integrations/iphone/README.md)。感谢 [Lucide](https://lucide.dev/) 的图标设计和[小米 MiSans](https://hyperos.mi.com/font/zh/) 的中文字体。

飞地桌面程序与安卓端采用 [GNU GPL v3.0 only](LICENSE)。欢迎使用、研究和改进。分发受 GPL 约束的修改版时，请按许可提供相应源码。第三方作品各自保留原许可，详见[第三方声明](THIRD_PARTY_NOTICES.md)。
