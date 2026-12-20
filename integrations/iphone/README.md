# iPhone 集成 · iPhone integration

[0.16.2 公开版使用说明与技术路线](../../docs/iphone.md) · [English](../../docs/iphone.md#english) · [Build](../../docs/packaging.md)

本目录包含两套分别授权的代码。默认的公开版本由 [build-ios-adapter.ps1](../../scripts/build-ios-adapter.ps1) 编译，定义 ENCLAVE_UPSTREAM_BRIDGE。它使用用户导入的原版触控程序，直接进入屏幕镜像接收流程。公开版不向原版触控程序发送飞地专用的首次连接命令，不尝试开启开发版直连预览。

### 桌面适配 · GPL-3.0-only

[RayrenSX/iPhoneMirror v1.8.5-pre4](https://github.com/RayrenSX/iPhoneMirror/tree/36f804dac1d81536ccf0fda6ecaa559331cc651e) 是上游基础。飞地项目 qbhugo666 新增 Enclave*.cs 入口和窗口、设备绑定、连接状态、控制、预览与驱动准备逻辑。usb-verified-handle.patch 修改原生采集句柄的持有和释放。2026-12-21 的公开版本增加原版桥接兼容路径。

### 独立进程扩展 · 非商业许可

**基于 iUsbBridge，作者：RayrenSX**。版权所有 (c) 2026 RayrenSX。[原项目](https://github.com/RayrenSX/iUsbBridge) · [完整许可](iUsbBridge-LICENSE.txt) · [上游构建来源](https://github.com/RayrenSX/iPhoneMirror/blob/36f804dac1d81536ccf0fda6ecaa559331cc651e/scripts/usb-bridge-recipe/SOURCE.md)。

修改者为飞地项目 qbhugo666。下列三个文件按 [iUsbBridge 非商业使用许可](iUsbBridge-LICENSE.txt) 单独提供，未包含原桥接器、其依赖或 Apple 镜像。它们不适用仓库根目录的 GPL，未经权利人许可不得用于商业用途。原作者未发布或背书本修改版。

| 文件 | 变化 |
|---|---|
| [prepare-usb.patch](prepare-usb.patch) | 在上游命令行和会话生命周期接入下列两个模块 |
| [enclave_usb_setup.py](enclave_usb_setup.py) | 用户确认后请求首次 USB 准备、核对设备、处理 Wi-Fi 同步 |
| [enclave_wireless_display.py](enclave_wireless_display.py) | 分段发现、已授权设备的本地预览管道及退出清理 |

The GPL adapter runs an independent bridge process. **Based on iUsbBridge by RayrenSX**, copyright (c) 2026 RayrenSX. [Original project](https://github.com/RayrenSX/iUsbBridge). The three files above were modified by qbhugo666 for Enclave. They implement command integration, first-time pairing and a local preview channel. Only these bridge extensions follow the separate [noncommercial license](iUsbBridge-LICENSE.txt). The public build runs the original external bridge without these extensions. Other dependencies retain their own terms.

---

## 开发版历史记录

以下说明描述本地扩展构建，不能用它判断当前公开安装包包含哪些文件。

## 0.16.1 首次安装与触控候选

Windows x64 安装时保留「Apple 设备与 iPhone 连接支持」，飞地会从 Microsoft Store 请求安装 Apple 官方应用，检查连接服务和 USB 驱动。应用在 Windows 中独立登记，卸载飞地不会删除它。仅使用安卓可取消勾选。商店被禁用或不可用时，安装器会明确提示，完成安装后可在飞地重试。首次信任和开发者模式仍需在 iPhone 上确认。

已经用屏幕镜像看到画面时，选择「用数据线设置」，确认正在投屏的这台手机。触控就绪后保留 USB 连接。USB 控制断开后尝试对同一台手机恢复无线触控。此流程与尚未投屏的无线直连、纯 USB 采集分别验收。出现错误时请保留锁屏密码，通过「导出诊断」查看失败阶段。候选仅完成模拟验证。

## 0.14.1 一键无线连接候选

主动点「无线连接」时，如果同一台已授权手机仍开放控制服务、明确处于锁定状态且本次开机后解过锁，飞地会尝试按一次主屏幕键唤醒。自动连接不会主动唤醒。飞地最长等 60 秒，明确解锁后再尝试镜像。没有单独的密码框，只有看清 iPhone 自己的密码界面后，才能使用原有键盘或鼠标操作。若没画面、系统拒绝连接或手机刚重启，请在手机上解锁。锁屏行为尚待真机验收。

1. 首次使用，在飞地选「iOS → 无线连接 → 用数据线设置」。接上数据线，解锁并选中本人的 iPhone，在手机上确认信任。若提示开启开发者模式，在「设置 → 隐私与安全性」中打开，重启后解锁确认。按提示完成后重新进入飞地，验证无线画面和触控再拔线。
2. 已经确认过一台 iPhone 时，手机解锁并与电脑同网，在飞地选「无线连接」即可尝试取画面和操作。勾选「下次自动连接」可省去下次选择。借用的手机应先取得机主同意，归还前可在「更多设置 → 忘记直连设备」清除默认目标。此操作不会撤销手机对电脑的系统信任或删除单独的镜像绑定。
3. 让手机保持竖屏，把「屏幕镜像」放在控制中心第一页。飞地会尝试从已解锁设备的预览中打开控制中心、选择屏幕镜像和本次的 Enclave 接收器。首次遇到新来源，请在电脑确认是同一台手机。切换后继续使用同一个触控连接。如果控制中心仍在屏幕上，用鼠标将它收起即可。
4. 点击、拖动或使用键盘可接手。找不到对应按钮、系统未报告解锁、缺少本机文字识别或网络延迟时，飞地保留已有预览，声音留在手机。需要手动操作时，在「屏幕镜像」选飞地提示的 Enclave 名称。名称中的数字仅用于区分设备，无需输入。可在「更多设置」暂停接收，或重新手动投屏。
5. 若直连未成功，可选「屏幕镜像」，在同网 iPhone 打开「屏幕镜像 → Enclave iOS」。单台 iPhone 发来画面时直接接入，飞地用此前的镜像绑定自动连接触控。

飞地项目在固定版 iUsbBridge 的构建中增加了分段发现、短时解锁状态检查和本机预览通道。只在已确认设备的无线精准触控会话就绪后尝试读取开发者服务的画面。预览通过限当前用户的 Windows 管道传递，文字识别在本机进行。自动接入会按需启动已有的 AirPlay 接收器。识别内容和截图不写入飞地日志。直连不自带高帧率或音频保证。尚待真实 iPhone 验收。

## 原有连接方式
- 首次无线投屏时，Windows 可能询问是否允许 `Enclave.iOS.AirPlay.exe` 接收网络连接。它是飞地的投屏接收器。在可信的家用专用网络允许即可。更新到原安装目录可复用这项授权。
- 屏幕镜像首次连接触控时，选「用数据线设置」，接线并确认正在投屏的手机。按 iPhone 提示点「信任」，需要时开启开发者模式。连接暂不可用时可重试或保留投屏。
- 有线连接：用数据线连接、解锁 iPhone，再在飞地选择它。安装时已插入唯一 iPhone，可以一起准备有线画面驱动，否则在飞地首次选中手机时准备。按 iPhone 提示点「信任」，按 Windows 提示允许驱动配置。飞地提示重插时，重新插入数据线再连接。出画后飞地会尝试接上精准触控。
- x64 集成安装默认准备 Apple 设备与 USB 驱动。缺少时可在飞地选择「安装连接组件」。微软商店负责官方应用，缺失驱动的修复使用微软更新目录的签名包。Windows 可能请求管理员确认。
- 底部「主页」和「最近任务」调用 iOS 系统动作。「返回」在精准触控下模拟从左边缘向右滑，适用于支持该手势的页面。蓝牙辅助控制在更多设置中，可调相对指针速度。两条路径禁用滚轮。
- 精准触控目前提供单点与基础键盘。完整电脑中文输入法、iOS 文件传输和双向剪贴板仍待接入。

基于 iUsbBridge，作者：RayrenSX，项目 https://github.com/RayrenSX/iUsbBridge 。该独立组件采用非商业许可，本构建限本地非商业评估。iPhoneMirror 与飞地适配入口遵循 GPL-3.0-only。许可和来源见组件目录内的 LICENSE、licenses、THIRD_PARTY_NOTICES.md 和 upstream-manifest。Apple 连接支持通过官方渠道获取。适配由飞地项目完成。

有线画面使用 QuickTime USB 采集。随包的 `iPhoneMirror.Driver.exe` 是可按设备配置 `libusb0` 的后台组件。驱动及辅助程序原样来自固定版上游，`licenses/libusb-win32-1.2.6.0` 提供许可证和源码。参见 [固定版本的驱动清单](https://github.com/RayrenSX/iPhoneMirror/blob/v1.8.5-pre4/docs/DRIVER_DEPENDENCIES.md)。

官方运行库 ZIP SHA-256 为 `B527E7887C5374BB8BE2B5454B827EDF1863C50895A8BF1DC9E36B1900CCB114`，原清单在 upstream-manifest。引擎和桥接器从固定源码重编译。桥接器改动包含首次 USB 设置和已授权设备无线预览，`tools/iUsbBridge.runtime.json` 记录重编译运行时哈希。构建使用 .NET 10 SDK 和 Windows x64 Python 3.13，参见 [打包说明](../../packaging/README.md)。

本地测试覆盖驱动准备的目标选择、取消和重插提示，以及引擎启动与退出、嵌入、三键命令、坐标事件和模拟拔线重开。实际首次授权、USB 出画及真机三键和无线操作见对应版本验证记录。
