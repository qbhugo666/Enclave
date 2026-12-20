<p align="center"><strong>简体中文</strong>　·　<a href="README.en.md">English</a></p>

<h1 align="center"><img src="docs/media/duet.png" width="100%" alt="飞地 Enclave · 在 Windows 上投屏和操作 Android 与 iPhone"></h1>

<p align="center">
  <a href="https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe"><img src="docs/media/download.svg" width="362" alt="下载飞地 Windows x64 安装包"></a><br>
  <strong>免费使用　·　无需注册　·　无需激活码</strong><br>
  <sub>Windows 10 / 11 x64 · 0.16.2 预览版 · 119.8 MiB</sub>
</p>

<p align="center">
  <a href="docs/quickstart.md">连接 Android</a> ·
  <a href="docs/iphone.md">连接 iPhone</a> ·
  <a href="https://github.com/qbhugo666/Enclave/releases/tag/v0.16.2">版本说明</a> ·
  <a href="docs/source-map.md">源码</a>
</p>

**飞地 Enclave** 让手机应用和电脑文档并排显示。把投屏窗口拖到手边，点一下是轻触，按住拖动就是滑动。想换一部手机，点右上角的「… → 返回主页」，在同一个窗口里切换 Android 和 iPhone。

**Android** 可以直接用电脑输入法打字、双向复制文字、拖入文件。**iPhone** 可以选择有线采集或无线镜像，另有精准触控和蓝牙鼠标两种操作方式。iPhone 首次使用需导入组件，本版尚待真机验证。

<sub>Windows 安装包尚未签名。可在版本说明里核对 SHA-256。封面为示例桌面。</sub>

## 第一次打开，先选手机，再选连接方式

安装后从开始菜单打开 **飞地 Enclave**。选择 **Android** 或 **iPhone / iPad**，下一页都有 **有线连接** 和 **无线连接**。如果常用同一台手机，勾上「下次自动连接」，以后启动时飞地会尝试沿用上次的选择。

![飞地实际连接页，从系统选择进入 Android 浅色或 iPhone 深色连接页面](docs/media/connect.png)

| 手边的手机 | 插上数据线 | 通过 Wi-Fi |
| --- | --- | --- |
| **[Android](docs/quickstart.md)** | 打开「USB 调试」，在手机上确认授权，选择「有线连接」 | 支持无线调试的 Android 11 及以上设备可以用六位码配对，也可以先用数据线设置无线 |
| **[iPhone](docs/iphone.md)** | 在「Apple 设备」里确认手机已被识别，在 iPhone 上点「信任」。USB 采集可能还需驱动 | 导入组件后选「无线连接」，在 iPhone 控制中心打开「屏幕镜像」，选择 **Enclave iOS** |

### Android　第一次无线连接，也可以不插线

在手机的「开发者选项 → 无线调试」里点 **使用配对码配对设备**。保持弹窗打开，在飞地输入六位码。没找到手机时，按提示补填地址和端口。

习惯用数据线？插线授权后选「无线连接」，看到配对页时点 **用数据线设置**。等无线画面出现，就能拔线。两种无线方式都需要手机和电脑在同一可信局域网内互通。手机重启或换网后，可能要重新打开无线调试或再插一次线。

<details>
<summary>找不到开发者选项，或者想换一台手机？</summary>

打开「… → 使用教程」，按品牌查看步骤。部分小米机型能显示画面却点不动，还需打开「USB 调试（安全设置）」。在「… → 更多设置」里可以立即重新连接或忘记无线设备。

用线设置无线会打开手机的 ADB 网络端口。忘记设备只清除电脑保存的记录。需要关闭端口或撤销调试授权时，参见[安卓连接指南](docs/quickstart.md)。

</details>

### iPhone　先把画面接过来，再选怎样操作

首次选择连接方式后，点「打开原作者发布页」，确认组件使用条件，下载 [iPhoneMirror v1.8.5-pre4](https://github.com/RayrenSX/iPhoneMirror/releases/tag/v1.8.5-pre4) 的 `iPhoneMirror-v1.8.5-pre4-win-x64.zip`。保留原始压缩包，回到飞地点 **选择 ZIP 并导入**。同一安装目录只需导入一次。

![iPhone 连接示意，屏幕镜像或 USB 采集把画面送到电脑，精准触控或蓝牙把鼠标操作送回手机](docs/media/iphone.svg)

**只想看画面**，用控制中心的屏幕镜像即可。**想让鼠标点到哪，手机就响应到哪**，优先试精准触控。飞地按画面比例把点击位置换算成手机坐标，拖动时连续发送手指移动的位置。

| 操作方式 | 首次怎么设置 |
| --- | --- |
| **精准触控** | 先用数据线连接并信任电脑，打开开发者模式。要无线控制，还需在「Apple 设备」启用 Wi-Fi 同步。先保留数据线，确认画面和点按都正常 |
| **蓝牙鼠标** | 在可用的镜像页面选「… → 更多设置 → 蓝牙辅助控制」，到 iPhone「辅助触控 → 设备」里配对电脑。指针快慢受手机设置影响 |

<sub>0.16.2 已完成 Windows 端组件导入、USB 引擎加载、接收器及触控程序自检。这一版的 iPhone 真机画面、点按、拖动与延迟仍待验证。自动连接会记住入口，使用屏幕镜像时还需在手机上选择接收器。<a href="docs/iphone.md">查看分步设置与故障排查</a></sub>

## 鼠标靠近，控制栏从两端展开

鼠标移到画面顶部或底部，上下控制栏一起展开。移开鼠标，它们就收回去。**手机画面始终留在原位**，正在看的那一行字、正准备点的按钮，都不会跟着工具栏上下挪。

![操作动图，鼠标靠近上边缘，两端一起伸出控制栏，画面位置和大小保持不变](docs/media/edges.svg)

- **边看边写**　点顶部图钉，让手机留在文档上方。换到另一台显示器，点「适合当前屏幕」，飞地会按可用空间放大，并给上下控制栏留出位置。
- **单手导航**　底部依次是返回、主页、最近任务。iPhone 在控制连接就绪后显示导航键，返回需要精准触控，适用于支持从左边缘右滑的页面。
- **只留画面**　打开「夜间模式」，或在「更多设置」隐藏导航栏。安卓息屏后，点一下「已锁屏」区域就能请求亮屏，解锁仍由手机完成。

## Android 上，接着用电脑的输入法

点进投屏里的输入框，像在电脑上一样打拼音、翻候选词、按空格选字。候选词留在电脑上，确认后的文字才送到手机。临时粘贴一段文字，按 <kbd>Ctrl</kbd> + <kbd>V</kbd> 即可。

**在电脑上复制一个地点，拿起手机就能长按粘贴。** 打开「… → 同步剪贴板」，手机复制的文字也可以直接粘贴到电脑。

![操作动图，从 Windows 行程笔记复制地点，在 Android 地图搜索框长按粘贴](docs/media/copy.svg)

<sub>同步默认关闭，只传连接期间新复制的文字。验证码等敏感内容也可能同步，共享电脑上建议保持关闭。部分应用会限制向密码框粘贴。</sub>

## 文件拖进手机，照片发回桌面

**电脑 → Android**　从资源管理器把照片、视频或文档拖进手机窗口。也可以打开「… → 更多设置 → 传文件…」。照片和视频保存在 `DCIM/Enclave/`，其他文件在 `Download/Enclave/`。相册还没刷新时，打开文件管理器就能找到。

![操作示意，电脑图片拖入 Android 的 DCIM/Enclave 目录，手机照片可经分享发回 Windows 桌面](docs/media/transfer.svg)

**Android → 电脑**　在相册选一张照片，点 **分享 → 飞地 → 保存到电脑桌面**。飞地只接收你分享的这一个文件，无需读取整本相册。需要原图时，在相册里选「原图」，来源应用若交出压缩图，电脑收到的也是压缩图。

日常投屏和控制只需 Windows 版。要从手机传回照片，在 Android 8.0 及以上安装随附的 `飞地.apk`，也可[单独下载手机端](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk)。

<details>
<summary>哪些图片能直接拖出来？文件会被覆盖吗？</summary>

打开「… → 更多设置 → 从手机拖图」。支持 Android 跨应用拖放的页面可以尝试把图片拖到电脑桌面。如果长按只进入多选，请用系统分享。飞地不会扫描最近照片来猜测原图，也不会用截图代替文件。

手机传回的图片每次一张，最大 **96 MiB**。保存前会检查文件头和 SHA-256 摘要，同名文件另存。电脑传入手机的文件会加上唯一后缀，整个文件夹请先压缩，APK 传入后需手动安装。

</details>

## 看小字，开「清晰」。无线卡顿，试「流畅」

Android 的三档画质都使用 H.264。**从默认切到流畅，目标码率降低约 33%**，适合带宽吃紧的 Wi-Fi。选清晰时，飞地不再额外限制画面长边，适合放大查看表格和照片。

| 画质 | 视频长边上限 | 目标码率 | 适合 |
| --- | ---: | ---: | --- |
| 默认 | 1,920 像素 | 12 Mbps | 聊天、刷网页、看视频 |
| 流畅 | 1,280 像素 | 8 Mbps | 无线带宽有限或电脑解码吃力 |
| 清晰 | 不额外限制 | 16 Mbps | 阅读小字、查看细节 |

「更多设置 → 显示帧率」会在左上角显示电脑每秒实际画出的帧数。页面静止时数字会下降。三档都没有额外锁帧，实际表现取决于手机、连接和解码能力。码率降幅不能直接换算成延迟降幅。

想用电脑的耳机听手机声音，在「更多设置」打开 **手机声音**。音频转发需要 Android 11 及以上，Android 11 启动时需解锁。切换声音或画质会重新连接。

## 首页初始化，实测中位数 350 毫秒

首页等待选择时，两套投屏引擎都不启动。选 Android 才启动 scrcpy，选 iPhone 才加载对应组件。换手机时，飞地等上一套引擎退出，再接手下一次连接。

![同机各测十二次，0.11.9 到 0.16.2，首页初始化中位数从 428.5 毫秒到 350 毫秒，私有内存从 53.71 MiB 到 35.41 MiB](docs/media/startup.svg)

同一台 Windows 11 电脑，两个版本各启动 **12 次**。与 0.11.9 相比，0.16.2 公开配置的首页初始化用时中位数缩短 **18.3%**，私有内存减少 **34.1%**。这组数据只覆盖首页，不包含连接手机和等待第一帧的时间。

<details>
<summary>这组数字怎么测的？展开查看 24 次读数和测试程序</summary>

Windows 11 x64（22621），AMD Ryzen 7 6800H。A 为留存的 0.11.9 前端，B 为使用公开源码和 `-PublicRelease` 编译的 0.16.2 前端。[测试程序](scripts/RuntimeProbe.cs)在独立进程里加载实际 WinForms 客户端，每次使用空配置。[脚本](scripts/test-runtime.ps1)参数为 `-Samples 3 -MeasureOnly`，按 A B B A · B A A B 的顺序交替，每组测 3 次。

| 中位数 | 0.11.9 | 0.16.2 | 降幅 |
| --- | ---: | ---: | ---: |
| 首页初始化 | 428.5 ms | 350 ms | 18.3% |
| 私有提交量 | 53.71 MiB | 35.41 MiB | 34.1% |
| 工作集 | 76.54 MiB | 60.74 MiB | 20.6% |

计时从测试程序初始化开始，到窗口显示后的首次界面回调结束。约 350 毫秒后采集进程内存，包含测试宿主。私有提交量和工作集口径不同，不能相加。降幅按未取整的中位数计算。电脑配置和后台负载会影响结果。本项不启动投屏，也没有与其他软件进行性能对测。

```text
Version   ShowMs   PrivateKiB   WorkingKiB
0.11.9       718        55004        78356
0.11.9       451        55004        78396
0.11.9       414        54972        78392
0.16.2       351        36252        62164
0.16.2       337        36344        62244
0.16.2       377        36332        62236
0.16.2       343        36228        62152
0.16.2       324        36248        62176
0.16.2       340        36252        62160
0.11.9       372        54960        78308
0.11.9       460        54988        78388
0.11.9       436        55004        78364
0.16.2       375        36264        62188
0.16.2       351        36304        62212
0.16.2       342        36308        62212
0.11.9       516        54996        78344
0.11.9       400        55008        78348
0.11.9       438        54960        78364
0.11.9       390        55012        78384
0.11.9       421        55024        78388
0.11.9       415        55008        78412
0.16.2       363        36180        62284
0.16.2       349        36256        62184
0.16.2       392        36284        62236
```

</details>

## 如果你用过其他投屏工具

| 你在意的事 | 飞地 | 其他选择 |
| --- | --- | --- |
| 在安卓应用里用电脑输入法 | 直接用现有的 Windows 输入法，免费使用，无需激活 | [虫洞官方 FAQ](https://er.run/faq) 将直接使用电脑输入法列为付费版功能，安卓基础功能免费 |
| 手机没有预装「连接至 Windows」 | 使用 Android 调试授权，可走 USB 或局域网，日常投屏无需安装手机端 | 微软的[手机屏幕功能](https://support.microsoft.com/en-US/Windows/Apps/PhoneLink/setting-up-and-using-phone-screen-in-the-phone-link)对支持的机型、市场及预装应用有要求 |
| 设置无线和画质 | 六位码、数据线设置、自动重连和画质预设都在窗口里 | [scrcpy](https://github.com/Genymobile/scrcpy/blob/v5.0.1/doc/connection.md) 支持用命令行配置连接，方便自己写脚本 |

## 技术细节与源码

<details>
<summary>窗口、投屏引擎与输入如何协作</summary>

**窗口层**　C# / WinForms 管理设备选择、会话和输入。上下控制栏预留独立空间，展开时改变的是可见区域。动画采用平滑加减速曲线，单程设计时长约 280 毫秒。见[控制栏](src/EdgeChromeHost.cs)和[屏幕适配](src/ScreenFit.cs)。

**Android**　[连接模块](src/Connection.cs)选择具体设备，[scrcpy 5.0.1](https://github.com/Genymobile/scrcpy/tree/v5.0.1) 独立进程负责视频、音频和控制。飞地通过[启动参数](src/MirrorArguments.cs)设置 H.264、码率和尺寸。视频额外缓冲设为 0，编码、传输和显示仍需要时间。[Windows 输入法](src/WindowsImeInput.cs)处理候选字，[剪贴板](src/ClipboardSync.cs)和[传图](src/AndroidImageLink.cs)跟随当前会话。

**iPhone**　[窗口适配](src/IosWorkspace.cs)把 AirPlay 接收器或 QuickTime USB 画面嵌入飞地。[引擎](integrations/iphone/EnclaveEngine.cs)核对设备后，用独立的 iUsbBridge 进程传递坐标，或通过 Bluetooth HID 发送鼠标位移。公开安装包使用上游原版接口。直连预览、辅助选择镜像等开发版功能未随包启用，详见[适配与扩展源码](integrations/iphone/README.md)。

</details>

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

## 反馈

遇到问题可从「… → 更多设置 → 导出诊断」保存本地报告。提交 [Issue](https://github.com/qbhugo666/Enclave/issues/new/choose) 时，请写明飞地版本、Windows 版本、手机型号、系统版本和连接方式，附上能复现问题的操作步骤。上传前请检查报告内容，隐去个人信息、配对码和设备标识。

[源码目录与测试方法](docs/source-map.md) · [参与贡献](CONTRIBUTING.md) · [Windows 自动化测试](https://github.com/qbhugo666/Enclave/actions/workflows/build.yml)

## 致谢与许可

- [Genymobile/scrcpy](https://github.com/Genymobile/scrcpy) 提供了 Android 画面、音频和控制能力。感谢 Romain Vimont（[rom1v](https://github.com/rom1v)）和所有 scrcpy 贡献者。
- 感谢 [RayrenSX](https://github.com/RayrenSX) 开发的 [iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror)。飞地在此基础上实现了窗口嵌入、设备绑定和 USB 采集改动。
- 基于 iUsbBridge，作者：RayrenSX。[原项目](https://github.com/RayrenSX/iUsbBridge)及[独立桥接扩展](integrations/iphone/README.md)适用[单独的非商业许可](integrations/iphone/iUsbBridge-LICENSE.txt)。
- 界面使用 [Lucide](https://lucide.dev/) 图标和小米 [MiSans](https://hyperos.mi.com/font/zh/) 字体。

飞地 Windows 客户端和 Android 应用采用 [GNU GPL v3.0 only](LICENSE)。第三方作品保留各自的许可，详见[第三方声明](THIRD_PARTY_NOTICES.md)。

<sub>图中手机桌面和操作均为示意，使用公开的 [QQ](https://apps.apple.com/cn/app/qq/id444934666)、[微信](https://apps.apple.com/cn/app/微信/id414478124) 和系统应用图标。壁纸与传图示例取自安塞尔·亚当斯的[《大提顿山与蛇河》](https://commons.wikimedia.org/wiki/File:Adams_The_Tetons_and_the_Snake_River.jpg)。应用名称与图标归各自权利人所有，演示未使用私人数据。</sub>
