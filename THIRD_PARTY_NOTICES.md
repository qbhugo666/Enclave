# 第三方声明 · Third-party notices

飞地 Enclave 桌面程序和安卓端的原创代码由 qbhugo666 和项目贡献者按 [GPL-3.0-only](LICENSE) 提供。第三方作品适用各自的许可。仓库包含用于构建的品牌图形，不表示上游作者或厂商为本项目背书。

Original Enclave desktop and Android code by qbhugo666 and contributors is licensed under [GPL-3.0-only](LICENSE). Each third-party work retains its own terms. The use of project names and assets does not imply endorsement.

## Android · scrcpy

- [Genymobile/scrcpy 5.0.1](https://github.com/Genymobile/scrcpy/tree/v5.0.1) · [Apache-2.0](https://github.com/Genymobile/scrcpy/blob/v5.0.1/LICENSE) · [Windows download and digest](https://github.com/Genymobile/scrcpy/blob/v5.0.1/doc/windows.md)
- 飞地启动单独的 scrcpy 进程并使用 ADB。源码仓不附这些二进制文件。ADB、SDL、FFmpeg、libusb 等依赖各有许可，重打包时请分别核对对应版本的分发义务。
- The preparation script fetches the upstream Windows package. Enclave runs scrcpy as a separate process. The package is absent from this repository. Review the separate terms for ADB, SDL, FFmpeg, libusb and other bundled dependencies before redistributing a build.

## iPhone · 公开适配与单独组件

- 感谢 [RayrenSX/iPhoneMirror v1.8.5-pre4](https://github.com/RayrenSX/iPhoneMirror/tree/36f804dac1d81536ccf0fda6ecaa559331cc651e) · [GNU GPL v3 only](https://github.com/RayrenSX/iPhoneMirror/blob/36f804dac1d81536ccf0fda6ecaa559331cc651e/LICENSE)。飞地项目 qbhugo666 修改了引擎入口、窗口嵌入、连接流程、设备绑定、控制与采集句柄管理。公开版提供重编译的适配程序、USB 核心和本项目的 Apple 设备准备工具，安装目录附对应源码和许可。参见 [技术路线](docs/iphone.md) 和 [构建脚本](scripts/build-ios-adapter.ps1)。
- **基于 iUsbBridge，作者：RayrenSX**。版权所有 (c) 2026 RayrenSX。[项目](https://github.com/RayrenSX/iUsbBridge) · [完整非商业许可](integrations/iphone/iUsbBridge-LICENSE.txt) · [三份单独许可的扩展与修改记录](integrations/iphone/README.md)。许可允许按条款进行非商业修改与再发布。商业使用、通过广告或赞助等获利须先取得作者书面许可。上游只能授权其拥有权利的部分。独立桥接程序未打包进飞地。
- 固定版[第三方说明](https://github.com/RayrenSX/iPhoneMirror/blob/36f804dac1d81536ccf0fda6ecaa559331cc651e/THIRD_PARTY_NOTICES.md)对 USBMux 相关的 usb.py、usbmux_usb.py 和 usbmuxd_server.py 记载了许可资料缺口。[新版说明](https://github.com/RayrenSX/iPhoneMirror/blob/main/docs/USB_TOUCH_THIRD_PARTY_LICENSES.md)将新版实现标为 RayrenSX 自主开发。两个版本不能混用。上游的文件清单和哈希也不证明 Apple Personalized 和 Cryptex DDI 取得再分发授权。本项目未另行托管这些文件，未声称上游禁止所有分发。
- 公开安装程序不含 Apple 设备、Apple 磁盘映像、完整上游 ZIP、镜像接收器、驱动安装包或触控程序。用户仅可导入其有权使用的组件。Apple 设备通过 [Microsoft Store](https://apps.microsoft.com/detail/9np83lwlpz9k) 提供。上述名称归各权利人所有。
- The GPL adapter is built from iPhoneMirror plus Enclave's UI, device selection and capture changes. The separately licensed bridge extensions are credited to [iUsbBridge by RayrenSX](https://github.com/RayrenSX/iUsbBridge) and modified by qbhugo666. The [noncommercial terms](integrations/iphone/iUsbBridge-LICENSE.txt) do not relicense third-party code. The pinned and current upstream notes differ on the three USBMux sources. The public installer omits the external bridge, driver, receiver and Apple developer disk images. Checksums establish identity only. See the [English integration notes](docs/iphone.md#english).
- Managed adapter dependencies include [.NET](https://github.com/dotnet/runtime), [WPF UI 4.3.0](https://github.com/lepoco/wpfui), Microsoft Fluent System Icons and [Markdig 1.3.2](https://github.com/xoofx/markdig/tree/fc705234fa211d179ee1d5e7656b51ab99f70ca9) ([BSD-2-Clause](packaging/upstream/Markdig-LICENSE.txt)). The installer includes their notices and the upstream iPhoneMirror license and third-party notices.

## Lucide

[Lucide](https://github.com/lucide-icons/lucide) · [ISC / MIT notices](assets/icons/lucide/LICENSE) · [SVG provenance and modifications](assets/icons/lucide/SOURCE.md)

连接和菜单图标来自 Lucide。Wi-Fi 图标经过简化。运行时使用 SVG 的 PNG 渲染版，Windows 程序内嵌许可文本。

Connection and menu icons use PNG renders of the included SVGs. The Wi-Fi icon is a simplified derivative. The Windows frontend embeds the license text.

## Xiaomi MiSans

[MiSans by Xiaomi](https://hyperos.mi.com/font/zh/) · [完整许可 / License](assets/fonts/MiSans-LICENSE.pdf) · [版本与校验 / Checksums](assets/fonts/MiSans-SOURCE.md)

桌面程序嵌入小米 MiSans Regular 原始字体。公开源码不提供单独的字体文件。构建时从官方压缩包提取原始字重，保留名称和版权，关于页面注明来源。分发软件时请保留字体许可。

The public repository omits the standalone TTF. The preparation script extracts the original MiSans Regular from Xiaomi's archive and verifies it for embedding. Preserve the attribution and the complete font license with distributed builds.
