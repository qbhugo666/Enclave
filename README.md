<p align="center"><strong>简体中文</strong>　·　<a href="README.en.md">English</a></p>

<h1 align="center">飞地 Enclave</h1>

<p align="center">Windows 上的手机投屏与控制工具，支持 USB 和局域网连接。</p>

<p align="center">
  <a href="https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe"><img src="docs/media/download.svg" width="362" alt="下载飞地 Windows x64 安装包"></a><br>
  <sub>Windows 10 / 11 x64　·　0.16.2 预览版　·　119.8 MiB　·　简体中文</sub>
</p>

<p align="center">
  <a href="docs/quickstart.md">Android 连接指南</a>　·　
  <a href="docs/iphone.md">iPhone 实验支持</a>　·　
  <a href="https://github.com/qbhugo666/Enclave/releases/tag/v0.16.2">版本说明与 SHA-256</a>　·　
  <a href="docs/source-map.md">源码与测试</a>
</p>

飞地基于 [scrcpy 5.0.1](https://github.com/Genymobile/scrcpy/tree/v5.0.1) 实现 Android 投屏。连接后，可以用鼠标操作手机应用，用 Windows 输入法编辑手机上的文字，或从资源管理器拖入文件。配对手机、切换有线和无线连接、调整画质，都可以在投屏窗口内完成。

**Android 投屏和控制只需安装 Windows 版。** 安装包已包含 scrcpy 和 ADB，无需运行命令。需要把手机里的图片传回电脑时，再安装随附的 [飞地 APK](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk)。

**iPhone 支持仍在实验阶段。** 首次连接需另行导入 iPhoneMirror 组件。投屏和触控需要分别设置，详见 [iPhone 使用说明](docs/iphone.md)。

<sub>飞地免费使用，无需注册或激活。Windows 安装包暂未签名，可在版本说明中核对 SHA-256。</sub>

![飞地的深色连接页与浅色投屏窗口，示例画面为音乐播放器](docs/media/cover.png)

## 连接 Android

安装后从开始菜单打开 **飞地 Enclave**，选择 **Android**。首次使用建议先用数据线连接。如果手机支持「无线调试」，也可以直接用六位码配对。

| 连接方式 | 手机上怎么做 | 飞地里怎么选 |
| --- | --- | --- |
| USB 有线 | 开启「USB 调试」，用数据线连接电脑，核对并确认授权 | 选「有线连接」 |
| Wi-Fi 配对 | 在支持无线调试的 Android 11 及以上设备上，打开「开发者选项 → 无线调试 → 使用配对码配对设备」 | 选「无线连接」，输入手机显示的六位码 |
| 先插线，再转无线 | 开启「USB 调试」，插线并授权。保持手机和电脑在同一局域网 | 选「无线连接 → 用数据线设置」，等无线画面出现后拔线 |

勾选 **下次自动连接** 后，飞地启动时会尝试沿用上次的连接方式。手机重启或更换网络后，如果无线连接没有恢复，先检查「无线调试」是否开启。用数据线设置的设备可能需要重新插线。

两种无线方式都要求手机和电脑在局域网内能互相访问。用数据线设置无线会开启手机的 ADB 网络端口，请只在可信网络使用。[查看配对、重连和关闭网络调试的方法](docs/quickstart.md)

![从左至右依次为系统选择、Android 连接方式、六位码配对和窗口菜单](docs/media/gallery.png)

## 在电脑上操作手机

### 窗口和导航

按住鼠标主键拖动可以滑动页面。将指针移到窗口顶部或底部，上下控制栏会同时展开，移开后收起。

| 操作 | 位置 |
| --- | --- |
| 返回、主页、最近任务 | 底部三个导航键 |
| 保持窗口置顶 | 顶部图钉 |
| 按当前显示器的可用空间调整窗口，并给控制栏留出位置 | 「… → 适合当前屏幕」 |
| 切换深色界面或隐藏底部按键 | 「… → 夜间模式」或「… → 更多设置 → 隐藏导航栏」 |
| 切换有线与无线，或返回设备选择页 | 「… → 连接方式」或「… → 返回主页」 |

### 中文输入与剪贴板

点击手机应用里的输入框，直接使用 Windows 输入法打字。拼音和候选词留在电脑端，选词确认后，飞地把文字送到手机。部分应用会限制向密码框等控件粘贴文字。

临时粘贴一段文字时，点进投屏里的输入框，按 <kbd>Ctrl</kbd> + <kbd>V</kbd> 即可。

**同步剪贴板默认关闭。** 在「… → 同步剪贴板」开启后，连接期间新复制的文字会双向同步。例如，电脑上复制的地址可以在手机上长按粘贴，手机上复制的文字也可以直接粘贴到电脑。验证码等敏感文字也可能同步，使用共享电脑时请留意。

![文字同步示意，复制 Windows 笔记中的文字，在手机应用中粘贴](docs/media/text.gif)

### 从电脑传文件到手机

把文件从资源管理器拖进投屏窗口，或使用「… → 更多设置 → 传文件…」。飞地按文件类型选择目录，并在文件名末尾增加唯一后缀，避免覆盖同名文件。

| 文件 | 手机内部存储位置 |
| --- | --- |
| 照片、截图和视频 | `DCIM/Enclave/` |
| PDF、压缩包、APK 等其他文件 | `Download/Enclave/` |

相册还没刷新时，可以直接在文件管理器里打开对应目录。APK 传到手机后需手动安装。传整个文件夹前请先压缩。

![文件传输示意，从 Windows 资源管理器拖入图片，手机将它保存到 DCIM/Enclave](docs/media/files.gif)

### 从手机传图片到电脑

在 Android 8.0 及以上的手机上安装 [飞地 APK](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk)。Windows 安装目录里也有同一份 `飞地.apk`。保持投屏连接，在相册选中一张图片，点 **分享 → 飞地 → 保存到电脑桌面**。

![手机端单图分享的三个步骤，选择图片、分享给飞地、保存到 Windows 桌面](docs/media/share.png)

飞地接收的是来源应用交出的文件，每次一张，最大 **96 MiB**。保存前会校验文件头和 SHA-256 摘要。需要原图时，请在来源应用里选择「原图」。如果应用只分享压缩图，电脑收到的也会是压缩图。

支持 Android 跨应用拖放的页面，还可以试用「… → 更多设置 → 从手机拖图」。如果长按后只进入多选，改用上面的分享方式。飞地不会扫描最近的照片来猜测你要传哪一张。

## Android 画质与帧率

在「… → 画质」中选择预设。三档都使用 H.264，区别在于视频长边上限和目标码率。

| 预设 | 视频长边上限 | 目标码率 | 适用场景 |
| --- | ---: | ---: | --- |
| 默认 | 1,920 像素 | 12 Mbps | 日常操作、聊天和网页浏览 |
| 流畅 | 1,280 像素 | 8 Mbps | 无线带宽有限，或电脑解码负担较重 |
| 清晰 | 不额外限制 | 16 Mbps | 放大窗口阅读小字、查看照片细节 |

飞地没有为三个档位单独设置帧率上限。如果卡顿来自网络带宽不足，选「流畅」可以减少传输量。如果手机上的应用本身帧率就较低，降低画质未必有帮助。

「更多设置 → 显示帧率」每秒更新一次，统计电脑实际显示的投屏帧数。手机屏幕即使设为 120 Hz，静止页面的读数也可能很低。切换画质或「手机声音」时，飞地会重新连接。

<sub>封面和动图使用飞地窗口控件与示例内容。动图演示操作顺序，不用于衡量延迟或传输速度。</sub>

## iPhone 实验支持

飞地的 iPhone 适配程序基于 [iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror)。首次连接时，选择 **iPhone / iPad** 和连接方式，再按提示从[原作者发布页](https://github.com/RayrenSX/iPhoneMirror/releases/tag/v1.8.5-pre4)获取 `iPhoneMirror-v1.8.5-pre4-win-x64.zip`，将原始 ZIP 导入飞地。只使用 Android 可以跳过这一步。

| 功能 | 实现方式与使用条件 |
| --- | --- |
| 无线画面 | 通过 AirPlay 接收。在 iPhone 控制中心打开「屏幕镜像」，选择飞地显示的接收器 |
| 有线画面 | 通过 QuickTime USB 采集。先在「Apple 设备」中确认信任，部分设备还需要配置采集驱动 |
| 精准触控 | 由独立的 iUsbBridge 进程发送坐标。需在手机上完成信任和开发者模式设置，无线触控还需准备 Wi-Fi 同步 |
| 蓝牙鼠标 | 使用 Bluetooth HID 和 iPhone 辅助触控，指针速度受手机设置影响 |

**iPhone 测试进度**　0.16.2 已在 Windows 上完成组件导入测试、USB 引擎加载测试，以及镜像接收器和触控程序的自检。仍需用真实 iPhone 验证画面、点按、拖动和延迟。开发版的直连预览和辅助选择镜像功能未随公开安装包提供。

[首次连接与故障排查](docs/iphone.md) · [适配代码与开发版扩展](integrations/iphone/README.md) · [第三方组件说明](THIRD_PARTY_NOTICES.md)

## 开发与反馈

Windows 客户端使用 C# 和 WinForms。Android 投屏由独立的 scrcpy 进程处理，手机端分享应用使用 Java。iPhone 适配程序只在选择对应平台后启动。

<details>
<summary>从源码运行 Windows 客户端和 Android 投屏</summary>

在 Windows x64 上安装 [Git](https://git-scm.com/downloads/win) 和 [PowerShell 7](https://learn.microsoft.com/zh-cn/powershell/scripting/install/install-powershell-on-windows)。也可以[下载源码 ZIP](https://github.com/qbhugo666/Enclave/archive/refs/heads/main.zip)，解压后在项目目录执行最后两行。

```powershell
git clone https://github.com/qbhugo666/Enclave.git
Set-Location Enclave
.\scripts\prepare-android.ps1
& '.\artifacts\build\飞地Enclave.exe'
```

脚本从官方站点获取 scrcpy 和 MiSans，校验文件后在本机编译。构建手机端 APK、iPhone 适配程序和完整 Windows 安装包需要额外工具，详见[构建说明](docs/packaging.md)。

</details>

遇到问题可从「… → 更多设置 → 导出诊断」保存本地报告。提交 [Issue](https://github.com/qbhugo666/Enclave/issues/new/choose) 时，请写明飞地版本、Windows 版本、手机型号、系统版本和连接方式，附上能复现问题的操作步骤。上传前请检查报告内容，隐去个人信息、配对码和设备标识。

[源码目录与测试方法](docs/source-map.md) · [参与贡献](CONTRIBUTING.md) · [Windows 自动化测试](https://github.com/qbhugo666/Enclave/actions/workflows/build.yml)

## 致谢与许可

- [Genymobile/scrcpy](https://github.com/Genymobile/scrcpy) 提供了 Android 画面、音频和控制能力。感谢 Romain Vimont（[rom1v](https://github.com/rom1v)）和所有 scrcpy 贡献者。
- 感谢 [RayrenSX](https://github.com/RayrenSX) 开发的 [iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror)。飞地在此基础上实现了窗口嵌入、设备绑定和 USB 采集改动。
- 基于 iUsbBridge，作者：RayrenSX。[原项目](https://github.com/RayrenSX/iUsbBridge)及[独立桥接扩展](integrations/iphone/README.md)适用[单独的非商业许可](integrations/iphone/iUsbBridge-LICENSE.txt)。
- 界面使用 [Lucide](https://lucide.dev/) 图标和小米 [MiSans](https://hyperos.mi.com/font/zh/) 字体。

飞地 Windows 客户端和 Android 应用采用 [GNU GPL v3.0 only](LICENSE)。第三方作品保留各自的许可，详见[第三方声明](THIRD_PARTY_NOTICES.md)。
