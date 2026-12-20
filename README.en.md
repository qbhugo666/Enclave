<p align="center"><a href="README.md">简体中文</a>　·　<strong>English</strong></p>

<h1 align="center"><img src="docs/media/duet.en.png" width="100%" alt="Enclave · Mirror and control Android and iPhone on Windows"></h1>

<p align="center">
  <a href="https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe"><img src="docs/media/download.en.svg" width="362" alt="Download Enclave for Windows x64"></a><br>
  <strong>Free to use　·　No account　·　No activation code</strong><br>
  <sub>Windows 10 / 11 x64 · 0.16.2 Preview · 119.8 MiB</sub>
</p>

<p align="center">
  <a href="docs/quickstart.en.md">Android</a> ·
  <a href="docs/iphone.md#english">iPhone</a> ·
  <a href="https://github.com/qbhugo666/Enclave/releases/tag/v0.16.2">Release notes</a> ·
  <a href="docs/source-map.md">Source</a>
</p>

**Enclave puts your phone beside your Windows apps.** Resize the window, pin it next to a document, click to tap and drag to scroll. Switching phones? Select **… → 返回主页** (Back to start) and choose another device in the same window.

On **Android**, type with your Windows input method, share clipboard text in both directions and drop in files. On **iPhone**, choose wired capture or wireless mirroring, then set up coordinate-based touch or a Bluetooth pointer. iPhone requires a one-time component import. Physical iPhone testing is pending for this build.

<sub>Simplified Chinese UI. The Windows installer is unsigned. The release notes include SHA-256 checksums. The cover shows a sample home screen.</sub>

## Choose a phone, then a connection

Install Enclave and open **飞地 Enclave** from the Start menu. Select **Android** or **iPhone / iPad**, then **有线连接** (USB) or **无线连接** (Wireless). Tick **下次自动连接** to have Enclave try your last choice the next time you open it.

![The device picker opens the Android or iPhone connection page, shown in light and dark modes](docs/media/connect.png)

| Phone | USB | Wi-Fi |
| --- | --- | --- |
| **[Android](docs/quickstart.en.md)** | Enable USB debugging, authorize your PC on the phone and choose USB | Pair with a six-digit code on supported Android 11+ devices, or set up wireless access over USB |
| **[iPhone](docs/iphone.md#english)** | Check that Apple Devices sees the phone and tap Trust on iPhone. USB capture may need a driver | Import the components, choose Wireless and select **Enclave iOS** in Control Center → Screen Mirroring |

### Android · Start without a cable

On the phone, go to Developer options → Wireless debugging → **Pair device with pairing code**. Leave the dialog open and enter its six digits in Enclave. If discovery fails, enter the address and port shown in the pairing dialog.

Prefer using a cable? Authorize USB debugging, select Wireless and choose **用数据线设置** if the pairing page appears. Unplug once the wireless picture arrives. Both methods need a trusted local network where the devices can reach each other. After a restart or a network change, you may need to re-enable wireless debugging or reconnect the cable.

<details>
<summary>Find Developer options, reconnect or forget a phone</summary>

Open **… → 使用教程** for instructions by brand. Some Xiaomi devices also need **USB debugging (Security settings)** for input. The **更多设置** menu lets you reconnect or forget a wireless device.

Cable-assisted setup enables an ADB network port on the phone. Forgetting the device clears only the PC record. See the [Android guide](docs/quickstart.en.md) to close the port or revoke authorization.

</details>

### iPhone · Get the picture, then choose how to point

The first time you choose a connection, select **打开原作者发布页**. Review the component terms and get `iPhoneMirror-v1.8.5-pre4-win-x64.zip` from [iPhoneMirror v1.8.5-pre4](https://github.com/RayrenSX/iPhoneMirror/releases/tag/v1.8.5-pre4). Leave the ZIP intact, then select **选择 ZIP 并导入** in Enclave. Import once per installation.

![Illustration of screen video traveling to the PC and mouse input traveling back to iPhone](docs/media/iphone.en.svg)

For viewing alone, use Screen Mirroring. For a click to land where you point, try **精准触控**. Enclave maps the pointer to the corresponding position on the phone and sends a sequence of coordinates as you drag.

| Input | First-time setup |
| --- | --- |
| **Coordinate-based touch** | Connect by USB, trust the PC and enable Developer Mode. For wireless control, enable Wi-Fi sync in Apple Devices. Keep the cable plugged in until you can both see the phone and tap a control |
| **Bluetooth pointer** | With mirroring active, open **… → 更多设置 → 蓝牙辅助控制**. Pair the PC in AssistiveTouch → Devices on iPhone. Pointer speed depends on the phone settings |

<sub>0.16.2 passed Windows checks for component import, USB engine loading, receiver startup self-test and touch helper self-test. Video, taps, drags and latency still need testing with a physical iPhone. Auto-connect remembers your choice. You still select the receiver on iPhone for Screen Mirroring. <a href="docs/iphone.md#english">Setup and troubleshooting</a></sub>

## Bring the controls to the pointer

Move to the top or bottom edge. Both toolbars slide out together and tuck away when you move back. **The phone image stays put.** The line you were reading and the button under your pointer keep their positions.

![Both bars open while the phone display stays the same size and in the same position](docs/media/edges.en.svg)

- **Keep the phone in view.** Click the pin to stay above other windows. On a different monitor, choose **适合当前屏幕** to fit the available space with room for both bars.
- **Navigate with one hand.** The bottom buttons are Back, Home and Recents. On iPhone they appear once control is ready. Back requires coordinate-based touch and a screen that supports swiping in from the left.
- **Keep the view clear.** Use **夜间模式** for dark mode or **更多设置 → 隐藏导航栏** to hide navigation. On Android, click the sleeping display to request a wake-up. Unlocking stays on the phone.

## Your Windows input method in Android apps

Click a text field and use the input method you already know. With a Chinese IME, candidates stay on Windows until you select a word. To paste once, press <kbd>Ctrl</kbd> + <kbd>V</kbd>.

**Copy a destination on your PC and long-press Paste in your phone’s map app.** Enable **… → 同步剪贴板** to make newly copied text available in both directions.

![Copy a destination from a Windows note, then paste into a map search on Android](docs/media/copy.en.svg)

<sub>Sync is off by default. It covers new text copied during the connection, including potentially sensitive verification codes. Leave it off on shared computers. Some apps restrict pasting into password fields.</sub>

## Drop files in. Share photos back.

**Windows → Android**　Drag files from Explorer into the phone window, or choose **… → 更多设置 → 传文件…**. Photos and videos go to `DCIM/Enclave/`. Other files go to `Download/Enclave/`. Open the folder directly if your gallery is still indexing.

![Photo transfer from Explorer to Android, and sharing an image back to Windows](docs/media/transfer.en.svg)

**Android → Windows**　Pick a photo in your gallery. Choose **Share → 飞地 → 保存到电脑桌面** to save it to the desktop. Enclave reads the single file you share without requiring access to your whole library. Select Original if available. If the source shares a compressed copy, that is what arrives.

Android mirroring and control need only the Windows installer. For sending pictures back, install the bundled `飞地.apk` on Android 8.0 or later, or [download the APK](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk).

<details>
<summary>Direct dragging, file sizes and duplicate names</summary>

Try **… → 更多设置 → 从手机拖图** to drag images from apps that support Android cross-app drag and drop. If a long press only selects items, use Share. Enclave neither scans recent photos for a match nor substitutes a screenshot.

Share one image at a time, up to **96 MiB**. Enclave checks the file header and SHA-256 digest and preserves existing files. Files sent to Android get a unique suffix. Zip folders before transfer and install APKs manually.

</details>

## Sharper text or lighter Wi-Fi traffic

All three Android presets use H.264. **Smooth cuts the target bitrate by one third** versus Default. Choose Detail for small text and photos, where the extra resolution matters.

| Preset | Long edge | Target bitrate | Best for |
| --- | ---: | ---: | --- |
| 默认 · Default | 1,920 px | 12 Mbps | Everyday browsing and video |
| 流畅 · Smooth | 1,280 px | 8 Mbps | Limited bandwidth or a busy decoder |
| 清晰 · Detail | No extra cap | 16 Mbps | Fine print and photos |

Enable **更多设置 → 显示帧率** to see the number of frames rendered on the PC each second. It falls when the image stays still. The presets add no frame-rate cap. Actual performance depends on the device, connection and decoder. Lowering the target bitrate does not guarantee a proportional drop in latency.

To listen through your PC, enable **更多设置 → 手机声音**. Audio forwarding requires Android 11 or later. Unlock Android 11 at startup. Changing audio or quality reconnects the stream.

## 350 ms median home window initialization

While the home screen waits for a choice, neither mirroring engine runs. Android starts scrcpy. Selecting iPhone loads the iPhone components. When you switch phones, Enclave waits for the previous engine to exit before starting the next.

![Twelve samples per version. Median home initialization went from 428.5 to 350 ms. Private memory fell from 53.71 to 35.41 MiB.](docs/media/startup.en.svg)

Across **12 runs per version** on one Windows 11 PC, the 0.16.2 public build took **18.3% less time** to initialize the home window and used **34.1% less private memory** than 0.11.9. These figures exclude phone connection and time to first frame.

<details>
<summary>How we measured it · 24 samples, raw readings and test harness</summary>

Windows 11 x64 (22621), AMD Ryzen 7 6800H. A is the archived 0.11.9 Windows client. B is 0.16.2 built from the public sources with `-PublicRelease`. [RuntimeProbe](scripts/RuntimeProbe.cs) loads the actual WinForms client in a fresh process with an empty profile. Each block runs [test-runtime.ps1](scripts/test-runtime.ps1) with `-Samples 3 -MeasureOnly`. The order was A B B A · B A A B.

| Median | 0.11.9 | 0.16.2 | Reduction |
| --- | ---: | ---: | ---: |
| Home initialization | 428.5 ms | 350 ms | 18.3% |
| Private bytes | 53.71 MiB | 35.41 MiB | 34.1% |
| Working set | 76.54 MiB | 60.74 MiB | 20.6% |

Time runs from probe initialization to the first UI callback after the window is shown. Memory is sampled about 350 ms later and includes the test host. Private bytes and working set overlap. Do not add them. Percentages use unrounded medians. Results depend on the PC and its workload. No phone or competing app was involved.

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

## Choosing a mirroring tool

| What matters to you | Enclave | Alternatives |
| --- | --- | --- |
| Desktop typing in Android apps | Use your Windows input method for free, without activation | [Wormhole’s FAQ](https://er.run/faq) lists direct computer input method support in its paid tier and basic Android functions as free |
| Phone without preinstalled Link to Windows | Authorize Android debugging over USB or a local network. No companion app for everyday mirroring | Microsoft lists device, market and preinstallation requirements for [Phone screen in Phone Link](https://support.microsoft.com/en-US/Windows/Apps/PhoneLink/setting-up-and-using-phone-screen-in-the-phone-link) |
| Wireless connections and quality | Six-digit pairing, cable-assisted setup, reconnection and presets in the window | [scrcpy](https://github.com/Genymobile/scrcpy/blob/v5.0.1/doc/connection.md) exposes command-line connection options for scripting |

## Technical notes and source

<details>
<summary>Window layout, streaming and input paths</summary>

**Window**　C# and WinForms manage device selection, sessions and input. [Edge controls](src/EdgeChromeHost.cs) animate the visible region in reserved space with a smooth acceleration curve over a nominal 280 ms. [Screen fitting](src/ScreenFit.cs) accounts for both toolbars.

**Android**　[Device selection](src/Connection.cs) binds a target. A separate [scrcpy 5.0.1](https://github.com/Genymobile/scrcpy/tree/v5.0.1) process handles audio, video and control. [Launch options](src/MirrorArguments.cs) set H.264, dimensions, bitrate and zero additional video buffering. Encoding, transport and display still take time. [IME handling](src/WindowsImeInput.cs) keeps composition on Windows. [Clipboard](src/ClipboardSync.cs) and [image transfers](src/AndroidImageLink.cs) follow the active session.

**iPhone**　The [workspace](src/IosWorkspace.cs) embeds an AirPlay receiver or a QuickTime USB feed. The [engine](integrations/iphone/EnclaveEngine.cs) checks the target, then sends coordinates through a separate iUsbBridge process or relative movement through Bluetooth HID. The public installer uses the upstream bridge interface. Direct preview and assisted receiver selection are development-only features. See [adapter and bridge source](integrations/iphone/README.md).

</details>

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

## Feedback

To save a local report, select **… → 更多设置 → 导出诊断**. When [opening an issue](https://github.com/qbhugo666/Enclave/issues/new/choose), include your Enclave version, Windows version, phone model, mobile OS version, connection method and steps to reproduce. Review reports for private information, pairing codes and device identifiers before sharing.

[Source map and tests](docs/source-map.md) · [Contributing](CONTRIBUTING.md) · [Windows CI](https://github.com/qbhugo666/Enclave/actions/workflows/build.yml)

## Credits and licenses

- [Genymobile/scrcpy](https://github.com/Genymobile/scrcpy) provides Android video, audio and control. Thank you to Romain Vimont ([rom1v](https://github.com/rom1v)) and the scrcpy contributors.
- Thanks to [RayrenSX](https://github.com/RayrenSX) for [iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror). Enclave builds on it for window embedding, device binding and USB capture.
- Based on [iUsbBridge by RayrenSX](https://github.com/RayrenSX/iUsbBridge) (基于 iUsbBridge，作者：RayrenSX). The bridge and [its separate extensions](integrations/iphone/README.md) carry [noncommercial terms](integrations/iphone/iUsbBridge-LICENSE.txt).
- The interface uses [Lucide](https://lucide.dev/) icons and [Xiaomi MiSans](https://hyperos.mi.com/font/zh/).

The Windows client and Android app are licensed under [GNU GPL v3.0 only](LICENSE). Third-party works retain their own licenses. See [third-party notices](THIRD_PARTY_NOTICES.md).

<sub>Illustrations use a sample home screen, public [QQ](https://apps.apple.com/cn/app/qq/id444934666) and [WeChat](https://apps.apple.com/cn/app/微信/id414478124) icons, system app icons and [The Tetons and the Snake River](https://commons.wikimedia.org/wiki/File:Adams_The_Tetons_and_the_Snake_River.jpg) by Ansel Adams. App names and icons belong to their owners. The demo uses no personal data.</sub>
