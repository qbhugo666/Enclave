[飞地](../README.md) · [English](#english) · [源码地图](source-map.md)

# iPhone 怎样连到飞地

**0.16.2 公开预览版 · Windows x64。** 这版提供 iPhone 适配程序。原作者的运行组件需单独取得，只在自己的电脑上导入一次。手机能出画、能响应鼠标是两件事。这一版尚无真实 iPhone 的出画、点按、拖动或延迟验收结果。

## 第一次使用

1. 在飞地选 **iOS → 无线连接** 或 **有线连接**。点击「打开原作者发布页」，找到 [iPhoneMirror v1.8.5-pre4](https://github.com/RayrenSX/iPhoneMirror/releases/tag/v1.8.5-pre4)。
2. 确认自己有权使用相关组件后，取名为 `iPhoneMirror-v1.8.5-pre4-win-x64.zip` 的文件。保留原样，不用运行另一套安装器。回到飞地点「选择 ZIP 并导入」。飞地校验整个文件，版本不一致会拒绝导入。GitHub 自动生成的 Source code 和 UxPlay ZIP 都不适用。
3. **无线看画面**　电脑和 iPhone 连入同一个可信局域网。在手机控制中心点「屏幕镜像」，选择飞地显示的接收器。Windows 询问网络访问时，仅按需允许当前可信网络。
4. **有线画面或精准触控**　先用数据线连接解锁的手机，在微软商店的 [Apple 设备](https://apps.microsoft.com/detail/9np83lwlpz9k) 中确认电脑已经认出手机，在 iPhone 上完成信任。USB 画面可能需要按设备准备采集驱动和重插。精准触控还需要设备允许开发者服务。若需要无线触控，在 Apple 设备中启用 Wi-Fi 同步，再在飞地中确认当前手机。保留数据线，先确认画面和点按均正常。
5. 如只需蓝牙鼠标，可在可用的镜像页面选蓝牙控制，在 iPhone 的辅助触控里配对。指针移动受手机的鼠标速度设置影响。遇到错误请导出诊断，分享前检查内容。不要公开配对码、序列号或密码。

原始 ZIP 的 SHA-256 为 `b527e7887c5374bb8be2b5454b827edf1863c50895a8bf1dc9e36b1900ccb114`。文件校验只判断是否为预期版本。安装飞地不会自动替你同意外部条款，也不会静默安装驱动或操作手机。只用安卓可完全跳过这一步。

## 从画面到一次点击

| 目标 | 飞地如何实现 | 对应代码 |
|---|---|---|
| 一个 Windows 窗口 | WinForms 负责交互。后台引擎将画面嵌入飞地，用户无需另开上游主界面 | [会话](../src/IosSession.cs) · [画面区域](../src/IosWorkspace.cs) |
| 无线画面 | iPhone 的屏幕镜像通过 AirPlay 到达本地接收器。飞地管理启动、画面和退出 | [引擎](../integrations/iphone/EnclaveEngine.cs) · [本地导入](../src/IosRuntimeImport.cs) |
| 有线画面 | 使用 iPhoneMirror 的 QuickTime USB 采集通路。飞地修改设备切换时已核验句柄的交接与释放 | [驱动准备](../integrations/iphone/EnclaveUsbCaptureSetup.cs) · [补丁](../integrations/iphone/usb-verified-handle.patch) |
| 精准触控 | 确认同一台设备，坐标交给独立的 iUsbBridge 进程，通过已授权的开发者服务执行 | [设备绑定](../integrations/iphone/EnclavePhoneBindings.cs) · [连接准备](../packaging/AppleSupportSetup.cs) |
| 蓝牙鼠标 | Bluetooth HID 将电脑模拟为外接鼠标，iPhone 辅助触控接收相对位移 | [控制方式](../integrations/iphone/EnclaveEngine.cs) |
| 开发版的额外功能 | 经修改的独立桥接进程支持首次 USB 设置和本地预览，飞地可在满足条件时辅助选择镜像 | [单独许可的桥接扩展](../integrations/iphone/README.md) · [预览](../integrations/iphone/EnclaveDirectDisplay.cs) · [辅助操作](../integrations/iphone/EnclaveOneTap.cs) |

## 公开范围和致谢

感谢 [RayrenSX 的 iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror/tree/36f804dac1d81536ccf0fda6ecaa559331cc651e)。飞地使用 v1.8.5-pre4 构建，适配程序及原生补丁按 GPL-3.0-only 发布。**基于 iUsbBridge，作者：RayrenSX**。[原项目](https://github.com/RayrenSX/iUsbBridge) · [非商业许可原文](../integrations/iphone/iUsbBridge-LICENSE.txt) · [第三方声明](../THIRD_PARTY_NOTICES.md)。

公开安装包采用原作者的独立触控程序接口。额外的无线预览、辅助选择镜像、自动准备信任和 Wi-Fi 同步只在开发分支的扩展桥接方案中提供。扩展改动可查阅并按其单独许可使用。飞地的 GPL 和免费发布不会改变外部组件的许可。Apple 的两套开发者磁盘映像、原版桥接器、驱动和镜像接收器均不由本项目重新托管。各方均未为本项目提供背书。软件按现状提供，兼容性取决于系统版本、授权和连接环境。

<a id="english"></a>

## English

**Windows x64 · 0.16.2 preview.** Select iOS and a transport. On the [original release page](https://github.com/RayrenSX/iPhoneMirror/releases/tag/v1.8.5-pre4), obtain `iPhoneMirror-v1.8.5-pre4-win-x64.zip` if you are entitled to use its contents. Choose the intact ZIP in Enclave. The local importer checks the exact digest above. Source archives and the UxPlay download are different files.

- **Wireless video** uses AirPlay. On a trusted LAN, choose the receiver displayed by Enclave under Control Center → Screen Mirroring.
- **USB video** uses the QuickTime USB capture path. Pair the unlocked phone with [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k), confirm trust on the phone and follow the per-device capture driver prompts.
- **Coordinate input** uses an independent iUsbBridge process and authorized developer services. For wireless control, prepare Wi-Fi sync in Apple Devices. Check touch before unplugging. Bluetooth HID with AssistiveTouch is a separate relative-pointer option.
- **Development extensions** for direct preview and assisted setup require the separately licensed modified bridge. The public adapter targets the original bridge. It does not request those extensions. This release has no new physical-device verification of video, taps, dragging or latency.

Based on [iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror) and [iUsbBridge by RayrenSX](https://github.com/RayrenSX/iUsbBridge). See [changes, source and license scope](../integrations/iphone/README.md). Third-party files retain their own terms. Neither a license to Enclave nor a checksum grants rights to third-party payloads. No affiliation or endorsement is implied.
