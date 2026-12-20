<p align="center"><a href="README.md">简体中文</a>　·　<strong>English</strong></p>

<h1 align="center">Enclave · 飞地</h1>

<p align="center">Mirror and control an Android phone on Windows over USB or Wi-Fi. Use your desktop keyboard, mouse and input method in mobile apps.</p>

<p align="center">
  <a href="https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe"><img src="docs/media/download.en.svg" width="362" alt="Download Enclave for Windows x64"></a><br>
  <sub>Windows 10 / 11 x64　·　0.16.2 Preview　·　119.8 MiB　·　Simplified Chinese UI</sub>
</p>

<p align="center">
  <a href="docs/quickstart.en.md">Android setup</a>　·　
  <a href="docs/iphone.md#english">Experimental iPhone support</a>　·　
  <a href="https://github.com/qbhugo666/Enclave/releases/tag/v0.16.2">Release notes &amp; SHA-256</a>　·　
  <a href="docs/source-map.md">Code &amp; tests</a>
</p>

Enclave is a free Windows client built on [scrcpy 5.0.1](https://github.com/Genymobile/scrcpy/tree/v5.0.1). It handles device discovery, pairing and reconnection, integrates with Windows input methods, and transfers text and files between devices.

**For Android mirroring and control, install the Windows app only.** The installer includes scrcpy and ADB. You can connect without opening a terminal or editing your PATH. The optional [Android APK](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk) lets you send images from your phone to the PC.

**iPhone support is experimental.** The first connection requires a separate iPhoneMirror download. Screen mirroring and pointer control have different setup requirements. See the [iPhone guide](docs/iphone.md#english).

<sub>No account or activation key is required. The Windows installer is unsigned. Check its SHA-256 against the release notes.</sub>

![Enclave with the Android connection picker in dark mode and a mirrored music player in light mode](docs/media/cover.en.png)

## Connect an Android phone

Launch **飞地 Enclave** from the Windows Start menu, then select **Android**. Choose one of the following methods. The labels in Chinese match the current interface.

| Method | On the phone | In Enclave |
| --- | --- | --- |
| USB | Enable USB debugging, connect a data cable and confirm the authorization prompt for this PC. | Select **有线连接** (USB). |
| Wi-Fi pairing | On supported Android 11+ devices, open Developer options → Wireless debugging → Pair device with pairing code. | Select **无线连接** (Wireless) and enter the six-digit code. |
| Set up Wi-Fi over USB | Enable USB debugging, connect the cable and authorize the PC. Keep both devices on the same local network. | Select **无线连接 → 用数据线设置** (Set up with a cable). Unplug once the wireless session displays the phone screen. |

Select **下次自动连接** to try the last connection method on launch. After a reboot or network change, check that wireless debugging is still enabled. If you used USB to set up Wi-Fi, you may need to reconnect the cable.

Both devices must be able to reach each other on the local network. Setting up Wi-Fi over USB opens an ADB network port on the phone. Use a trusted network. [Pairing, reconnection and turning off network debugging](docs/quickstart.en.md)

![Platform selection, Android connection options, six-digit pairing and the window menu](docs/media/gallery.png)

## Using Android apps on Windows

### Window controls and navigation

Click and drag to swipe. Move the pointer to the top or bottom of the mirrored window to reveal both toolbars. They retract when the pointer moves away.

| Action | Control |
| --- | --- |
| Back, Home and Recents | Three buttons on the bottom bar |
| Keep the window on top | Pin icon on the top bar |
| Fit the window to this display with room for both toolbars | **… → 适合当前屏幕** |
| Switch to dark mode or hide the navigation buttons | **… → 夜间模式** or **… → 更多设置 → 隐藏导航栏** |
| Switch between USB and Wi-Fi or return to device selection | **… → 连接方式** or **… → 返回主页** |

### Windows input methods and clipboard sync

Click a text field in the mirrored app and type with your Windows input method. When entering Chinese, compose in Pinyin and select a candidate on the PC. Enclave sends the committed text to the phone. Some apps restrict pasting into password fields and other protected controls.

To paste once, click a field in the mirrored app and press <kbd>Ctrl</kbd> + <kbd>V</kbd>.

**Clipboard sync is off by default.** Enable **… → 同步剪贴板** to sync newly copied text in both directions while connected. Copy an address on Windows, then long-press and paste on Android. Text copied on the phone is also available to paste in Windows. Codes and other sensitive text can reach the other device too, so take care on shared PCs.

![Illustration of copying text in a Windows note and pasting it in an Android app](docs/media/text.gif)

### Send files to Android

Drag files from File Explorer onto the mirrored screen or choose **… → 更多设置 → 传文件…**. Enclave adds a unique suffix to each name to preserve existing files.

| File type | Folder in Android internal storage |
| --- | --- |
| Photos, screenshots and videos | `DCIM/Enclave/` |
| PDFs, archives, APKs and other files | `Download/Enclave/` |

If an image has not appeared in the gallery yet, check the folder in your file manager. Transferring an APK leaves installation to you. Compress folders before sending them.

![Illustration of dropping a picture from File Explorer into Enclave and saving it to DCIM/Enclave](docs/media/files.gif)

### Save a phone image to the Windows desktop

On Android 8.0 or later, install the [Enclave APK](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk). The Windows installation folder includes the same file as `飞地.apk`. With the phone connected, select one image in the gallery, choose **Share → 飞地**, then tap **保存到电脑桌面** (Save to desktop).

![Select a photo, share it to Enclave and save it to the desktop](docs/media/share.en.png)

Enclave accepts one image at a time, up to **96 MiB**. It checks the file header and SHA-256 digest before saving. Choose the original when the app offers that option. If the app shares a compressed copy, that is the file you receive.

Apps that support Android cross-app drag and drop can also use **… → 更多设置 → 从手机拖图**. If holding a thumbnail starts multi-select, use Share instead. Enclave does not search your recent photos for a visual match.

## Android video quality and frame rate

Select **… → 画质**. All three presets use H.264. They change the maximum length of the longer edge and the target video bitrate.

| Preset | Long-edge limit | Target bitrate | Typical use |
| --- | ---: | ---: | --- |
| 默认 · Default | 1,920 px | 12 Mbps | Messaging, browsing and general use |
| 流畅 · Smooth | 1,280 px | 8 Mbps | Limited Wi-Fi bandwidth or a busy video decoder |
| 清晰 · Detail | No additional limit | 16 Mbps | Reading small text or viewing photos in a larger window |

Enclave sets no per-preset FPS cap. If Wi-Fi bandwidth is the bottleneck, try Smooth to reduce network traffic. Lowering the bitrate may have little effect when the app itself renders slowly.

**更多设置 → 显示帧率** updates once a second and counts frames displayed on the PC. Even on a 120 Hz phone, the count can drop when the screen is still. Changing video quality or phone audio (**手机声音**) reconnects the session.

<sub>The cover and animations use Enclave controls with sample content. Animation timing illustrates the steps and does not measure latency or transfer speed.</sub>

## Experimental iPhone support

The Windows installer includes Enclave’s adapter for [iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror). Choose **iPhone / iPad** and a connection method. On first use, follow the prompt to obtain `iPhoneMirror-v1.8.5-pre4-win-x64.zip` from the [upstream release](https://github.com/RayrenSX/iPhoneMirror/releases/tag/v1.8.5-pre4). Import the intact ZIP into Enclave. Android users can skip this step.

| Feature | How it works |
| --- | --- |
| Wireless video | AirPlay. Open Control Center → Screen Mirroring on the iPhone and select the receiver shown in Enclave. |
| Wired video | QuickTime USB capture. Establish trust through Apple Devices first. Some devices also require capture driver setup. |
| Coordinate input | A separate iUsbBridge process sends touch coordinates. This requires device trust and Developer Mode. Prepare Wi-Fi sync for wireless input. |
| Bluetooth mouse | Bluetooth HID with AssistiveTouch. The iPhone's pointer settings affect movement. |

**iPhone testing for 0.16.2** covers local component import, USB engine loading, and startup checks for the receiver and touch bridge on Windows. Video, taps, dragging and latency still need testing on a physical iPhone. The development extensions for direct preview and assisted mirroring are outside this installer.

[Setup and troubleshooting](docs/iphone.md#english) · [Adapter and development extensions](integrations/iphone/README.md) · [Third-party notices](THIRD_PARTY_NOTICES.md)

## Development and feedback

The desktop client uses C# and WinForms. Android mirroring runs in an independent scrcpy process. The Android share target is written in Java. The iPhone adapter starts only when an iPhone session is requested.

<details>
<summary>Run the Windows client and Android mirroring from source</summary>

Install [Git for Windows](https://git-scm.com/downloads/win) and [PowerShell 7](https://learn.microsoft.com/en-us/powershell/scripting/install/install-powershell-on-windows) on Windows x64. Alternatively, [download the source ZIP](https://github.com/qbhugo666/Enclave/archive/refs/heads/main.zip), extract it and run the last two lines in the project folder.

```powershell
git clone https://github.com/qbhugo666/Enclave.git
Set-Location Enclave
.\scripts\prepare-android.ps1
& '.\artifacts\build\飞地Enclave.exe'
```

The script downloads scrcpy and MiSans from their publishers, verifies the required files and compiles locally. The Android APK, iPhone adapter and Windows installer require additional tools. See the [packaging guide](docs/packaging.md).

</details>

To save a local report, select **… → 更多设置 → 导出诊断**. When [opening an issue](https://github.com/qbhugo666/Enclave/issues/new/choose), include your Enclave version, Windows version, phone model, mobile OS version, connection method and steps to reproduce. Review reports for private information, pairing codes and device identifiers before sharing.

[Source map and tests](docs/source-map.md) · [Contributing](CONTRIBUTING.md) · [Windows CI](https://github.com/qbhugo666/Enclave/actions/workflows/build.yml)

## Credits and licenses

- [Genymobile/scrcpy](https://github.com/Genymobile/scrcpy) provides Android video, audio and control. Thank you to Romain Vimont ([rom1v](https://github.com/rom1v)) and the scrcpy contributors.
- Thanks to [RayrenSX](https://github.com/RayrenSX) for [iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror). Enclave builds on it for window embedding, device binding and USB capture.
- Based on [iUsbBridge by RayrenSX](https://github.com/RayrenSX/iUsbBridge) (基于 iUsbBridge，作者：RayrenSX). The bridge and [its separate extensions](integrations/iphone/README.md) carry [noncommercial terms](integrations/iphone/iUsbBridge-LICENSE.txt).
- The interface uses [Lucide](https://lucide.dev/) icons and [Xiaomi MiSans](https://hyperos.mi.com/font/zh/).

The Windows client and Android app are licensed under [GNU GPL v3.0 only](LICENSE). Third-party works retain their own licenses. See [third-party notices](THIRD_PARTY_NOTICES.md).
