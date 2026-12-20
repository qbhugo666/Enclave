# 第三方声明 · Third-party notices

飞地 Enclave 原创代码由 qbhugo666 和项目贡献者按 [GPL-3.0-only](LICENSE) 提供。第三方作品适用各自的许可。仓库包含用于构建的品牌图形，不表示上游作者或厂商为本项目背书。

Original Enclave code by qbhugo666 and contributors is licensed under [GPL-3.0-only](LICENSE). Each third-party work retains its own terms. The use of project names and assets does not imply endorsement.

## Android · scrcpy

- [Genymobile/scrcpy 5.0.1](https://github.com/Genymobile/scrcpy/tree/v5.0.1) · [Apache-2.0](https://github.com/Genymobile/scrcpy/blob/v5.0.1/LICENSE) · [Windows download and digest](https://github.com/Genymobile/scrcpy/blob/v5.0.1/doc/windows.md)
- 飞地启动单独的 scrcpy 进程并使用 ADB。源码仓不附这些二进制文件。ADB、SDL、FFmpeg、libusb 等依赖各有许可，重打包时请分别核对对应版本的分发义务。
- The preparation script fetches the upstream Windows package. Enclave runs scrcpy as a separate process. The package is absent from this repository. Review the separate terms for ADB, SDL, FFmpeg, libusb and other bundled dependencies before redistributing a build.

## iPhone · research integration

- [RayrenSX/iPhoneMirror, v1.8.5-pre4](https://github.com/RayrenSX/iPhoneMirror/tree/36f804dac1d81536ccf0fda6ecaa559331cc651e) · [GPL-3.0-only](https://github.com/RayrenSX/iPhoneMirror/blob/36f804dac1d81536ccf0fda6ecaa559331cc651e/LICENSE). [Enclave adapters and capture patch](integrations/iphone/) target this revision. The patch changes ownership and lifetime handling of the verified USB handle.
- 基于 iUsbBridge，作者：RayrenSX。项目链接 [iUsbBridge](https://github.com/RayrenSX/iUsbBridge)。开发版中的桥接运行时及对应改动受[单独的非商业许可](https://github.com/RayrenSX/iPhoneMirror/blob/36f804dac1d81536ccf0fda6ecaa559331cc651e/scripts/usb-bridge-recipe/LICENSE)约束，部分 USB 来源文件[许可资料不完整](https://github.com/RayrenSX/iPhoneMirror/blob/36f804dac1d81536ccf0fda6ecaa559331cc651e/docs/USB_TOUCH_THIRD_PARTY_LICENSES.md)。本次公开源码不带这套桥接程序、相关改动或含它的安装包。
- The development touch pipeline is based on iUsbBridge by RayrenSX. The bridge has separate noncommercial terms. Upstream also flags incomplete licensing records for three USB source files. This source preview excludes the bridge, its modifications, bundled runtimes and installers. Apple Devices and USB drivers are separate third-party software.

## Lucide

[Lucide](https://github.com/lucide-icons/lucide) · [ISC / MIT notices](assets/icons/lucide/LICENSE) · [SVG provenance and modifications](assets/icons/lucide/SOURCE.md)

连接和菜单图标来自 Lucide。Wi-Fi 图标经过简化。运行时使用 SVG 的 PNG 渲染版，Windows 程序内嵌许可文本。

Connection and menu icons use PNG renders of the included SVGs. The Wi-Fi icon is a simplified derivative. The Windows frontend embeds the license text.

## Xiaomi MiSans

[MiSans by Xiaomi](https://hyperos.mi.com/font/zh/) · [完整许可 / License](assets/fonts/MiSans-LICENSE.pdf) · [版本与校验 / Checksums](assets/fonts/MiSans-SOURCE.md)

桌面程序嵌入小米 MiSans Regular 原始字体。公开源码不提供单独的字体文件。构建时从官方压缩包提取原始字重，保留名称和版权，关于页面注明来源。分发软件时请保留字体许可。

The public repository omits the standalone TTF. The preparation script extracts the original MiSans Regular from Xiaomi's archive and verifies it for embedding. Preserve the attribution and the complete font license with distributed builds.
