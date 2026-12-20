[Enclave](../README.en.md) · [简体中文](quickstart.md)

# Your first Android connection

## 1　Install Enclave

[Download the Windows x64 installer](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe). Open it and launch **飞地 Enclave** from Start. Choose **Android**. The preview is unsigned. Verify its [checksum](https://github.com/qbhugo666/Enclave/releases/tag/v0.16.2). For iPhone, see [first connection](iphone.md#english).

<details>
<summary>Optional developer build using PowerShell 7</summary>

[Download the source](https://github.com/qbhugo666/Enclave/archive/refs/heads/main.zip) and extract it. Open PowerShell in the folder containing `build.ps1` and run

```powershell
.\scripts\prepare-android.ps1
```

The script downloads [scrcpy for Windows x64](https://github.com/Genymobile/scrcpy/releases/tag/v5.0.1) and the [MiSans font archive](https://hyperos.mi.com/font/zh/download/) from their publishers, about 239 MB in total. It extracts just the required font, checks the SHA-256 hashes of that file and the scrcpy ZIP, then compiles locally. It leaves system fonts, phone apps and Apple components alone.

Open `artifacts\build\飞地Enclave.exe`. Keep `scrcpy-win64-v5.0.1` next to it if you move it. Choose **Android**. The visible iPhone option requires separate components unavailable in this source preview.

</details>

## 2　Choose a connection

![The platform picker, USB and wireless choices, pairing and menu](media/gallery.png)

| Method | On the phone | In Enclave |
| --- | --- | --- |
| USB data cable | Enable USB debugging under Developer options. Connect the cable, verify the computer fingerprint and approve the prompt. | Select 有线连接 (USB). |
| Android 11+ with wireless debugging | Join a trusted network shared with the PC. In Developer options → Wireless debugging, open *Pair device with pairing code*. Keep the dialog open. | Select 无线连接 (Wireless). Enter the six-digit code when prompted. If discovery fails, use the address and port in the pairing dialog. |
| Use a cable to set up Wi-Fi | Authorize USB debugging and connect both devices to the same trusted network. | Select 无线连接. If the pairing screen appears, choose 用数据线设置 (Use a cable). Wait for a wireless picture before unplugging. |

The built-in guide is under **… → 使用教程**. Keep pairing codes private. See the [Android debugging guide](https://developer.android.com/tools/adb).

Tick 下次自动连接 to try the last connection at startup. In Android mode, **… → 更多设置 → 忘记无线设备** clears the PC's saved connection. To revoke trust, also remove the PC in the phone settings. Cable-assisted wireless setup enables **ADB over TCP on port 5555**. Use it only on a trusted network. To return the connected device to USB mode, run `adb -s <address:5555> usb` with its actual endpoint. Forgetting a record alone leaves the port unchanged.

## 3　Try the keyboard and files

- Click a phone text field to use your PC input method. Some secure fields restrict pasting. Enable **… → 同步剪贴板** for two-way text clipboard sync. Leave it off on shared devices to keep private text such as one-time codes local.
- Drag a file into the phone window. Look for photos and videos under `DCIM/Enclave` and other files under `Download/Enclave`.
- If video works but clicks do nothing, check debugging permissions. Some Xiaomi devices need *USB debugging (Security settings)* too. See [scrcpy prerequisites](https://github.com/Genymobile/scrcpy/tree/v5.0.1#prerequisites).

<a id="share"></a>

## Optional　Share one image back

Android 8 or later. [Download the APK](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk) or copy 飞地.apk from the Windows installation folder. Check the source and confirm installation on the phone.

<details>
<summary>Build the APK from source</summary>

Requires Android 8.0 or newer. Install JDK 17, Android SDK Platform 35 and Build Tools 35.0.0. Set `JAVA_HOME` and `ANDROID_SDK_ROOT` and run this from the repository root.

```powershell
.\scripts\build-android.ps1
```

Copy the locally signed `artifacts\android\飞地.apk` to your device and follow Android's installation prompts. Keep the development signing files under `%LOCALAPPDATA%\EnclaveBuild\android` private and out of Git.

</details>

With the PC connected, select a photo in your gallery. Choose **Share → 飞地 → 保存到电脑桌面** (Save to desktop). If the source offers a compressed version, that is the file Enclave receives. Choose the original in the source app when possible. The experimental **更多设置 → 从手机拖图** receiver requires a source that supports cross-app drag and drop.

![One image from your gallery to your desktop](media/share.en.png)

## Build help

- **Offline.** Supply both official archives locally with `.\scripts\prepare-android.ps1 -FontZip .\MiSans.zip -ScrcpyZip .\scrcpy-win64-v5.0.1.zip`.
- **Digest mismatch.** Compare the [official scrcpy checksum](https://github.com/Genymobile/scrcpy/blob/v5.0.1/doc/windows.md) and [font version](../assets/fonts/MiSans-SOURCE.md). Please report upstream changes and keep integrity checks enabled.
- **Script blocked.** Check the source and review the script. Follow the PowerShell policy for your machine. On managed PCs, ask your administrator.
- **Missing engine.** Confirm `scrcpy-win64-v5.0.1\scrcpy.exe` exists alongside the frontend. Exit Enclave normally before rebuilding it.

[Report an issue](https://github.com/qbhugo666/Enclave/issues/new/choose) · [Testing notes](source-map.md)
