<p align="center">
  <a href="README.md">简体中文</a> · <strong>English</strong>
</p>

<p align="center">
  <a href="https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe"><img src="docs/media/download.en.svg" alt="Download Enclave for Windows x64" width="362"></a><br>
  <strong>Windows 10 / 11 · 0.16.2 Preview</strong>　·　
  <a href="https://github.com/qbhugo666/Enclave/releases/tag/v0.16.2">Release notes &amp; checksums</a>　·　
  <a href="https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Android-0.16.2.apk">Optional Android APK</a>　·　
  <a href="docs/iphone.md#english">iPhone setup</a>
</p>

![Enclave · A world within another.](docs/media/cover.en.png)

<h1 align="center">Enclave · 飞地</h1>

<p align="center"><strong>Use your Android phone in a Windows window, with the mouse, keyboard and input method you already use.</strong></p>

<p align="center">
  <a href="docs/quickstart.en.md"><strong>Get started</strong></a>　·　
  <a href="https://github.com/qbhugo666/Enclave/archive/refs/heads/main.zip">Download source</a>　·　
  <a href="docs/source-map.md">Explore the code</a>　·　
  <a href="https://github.com/qbhugo666/Enclave/issues">Report an issue</a>
</p>

Ever sent yourself a message just to get a sentence onto your phone? Or emailed yourself a photo to put in a document?

Enclave gives your phone a place next to the document. It brings [scrcpy](https://github.com/Genymobile/scrcpy) into a native Windows window and adds desktop input, clipboard sync and file transfers. **Free to use. No account, activation key or PC limit.** Once you authorize Android debugging, everyday mirroring and control work without a companion app.

**Android**　[Run the Windows installer](https://github.com/qbhugo666/Enclave/releases/download/v0.16.2/Enclave-Setup-0.16.2-x64.exe) and choose Android. USB and Wi-Fi, mouse and keyboard control, Windows IME, text sync and file transfer are built in. Only sharing a photo back requires the included APK. The Windows installer is unsigned. The interface is in Simplified Chinese.

**iPhone · Experimental**　The installer includes Enclave’s iPhoneMirror adapter. Import the [upstream ZIP](docs/iphone.md#english) once on your PC. Wireless display uses Screen Mirroring. Touch uses a separate noncommercial bridge. [Display and input architecture](docs/iphone.md#english) · [Build recipes](docs/packaging.md)

## Two screens, one keyboard

**Type on your phone with your desktop input method.** Click an Android text field, compose in Windows and commit your text. Turn on clipboard sync to make new text copied on either device available on the other. You choose where and when to paste it.

![Illustration of copying a line from a Windows note and pasting it into a phone note](docs/media/text.gif)

**Drop files onto the phone.** Drag from File Explorer into the mirrored window. Photos and videos go to `DCIM/Enclave`. Other files go to `Download/Enclave`. Enclave keeps both copies if the name is already taken.

![Illustration of dragging a picture from a PC to the phone](docs/media/files.gif)

**Bring one photo back.** With the [optional Android share target](docs/quickstart.en.md#share) installed, select a photo in your gallery, share it to 飞地 and tap *Save to desktop*. Enclave transfers the file the source app provides. Apps that support Android cross-app drag and drop can also use the experimental drag receiver.

![Illustrated steps to pick a photo, share to Enclave and save to the Windows desktop](docs/media/share.en.png)

<sub>The cover and animations combine Enclave controls with fictional sample content. The sharing diagram illustrates the workflow. Image quality depends on the file offered by the source app. Animation timing is illustrative.</sub>

## Controls that get out of the way

Move the pointer to the edge to reveal the window controls and Android navigation together. Pin the window above your work, switch to dark mode or fit the phone to your display with room for both bars.

![Actual Enclave controls showing the platform picker, Android connection options, dark wireless pairing and the settings menu](docs/media/gallery.png)

- **First connection.** Plug in a USB cable, or enter a six-digit pairing code on supported Android 11+ phones with wireless debugging.
- **Next time.** Opt into automatic connection to try the last method on launch. A reboot, a network change or revoked authorization can require setup again.
- **Motion and detail.** Three presets adjust resolution and bitrate. The optional FPS counter measures frames rendered on the PC. It drops when the picture is still.

## Run from source (developers)

On Windows x64, install [Git for Windows](https://git-scm.com/downloads/win) and open [PowerShell 7](https://learn.microsoft.com/en-us/powershell/scripting/install/install-powershell-on-windows). Alternatively, [download the ZIP](https://github.com/qbhugo666/Enclave/archive/refs/heads/main.zip), extract it and run just the last two lines in the extracted folder.

```powershell
git clone https://github.com/qbhugo666/Enclave.git
cd Enclave
.\scripts\prepare-android.ps1
& '.\artifacts\build\飞地Enclave.exe'
```

The setup script fetches scrcpy 5.0.1 and Xiaomi's MiSans archive from their official sources, verifies the required files and builds locally. After that, just open the executable. The **[setup guide](docs/quickstart.en.md)** maps Chinese UI labels to English and covers pairing, offline builds and troubleshooting.

## Help make the next connection easier

Tell us the moment something went wrong. “USB worked, then the first wireless click did nothing after unplugging” gives us a place to start. Include the OS versions, connection method and reproducible steps. Remove personal data first. Translations, compatibility fixes and regression tests are welcome.

[Open an issue](https://github.com/qbhugo666/Enclave/issues/new/choose) · [Contribute](CONTRIBUTING.md) · [Source map and tests](docs/source-map.md)

## Credits and license

Enclave starts with [Genymobile's scrcpy](https://github.com/Genymobile/scrcpy). Thank you to Romain Vimont ([rom1v](https://github.com/rom1v)) and the contributors who made Android mirroring and control on a PC possible. Their work is the foundation of this window.

Thanks to [RayrenSX's iPhoneMirror](https://github.com/RayrenSX/iPhoneMirror) for the iPhone integration foundation. The optional touch pipeline is based on [iUsbBridge by RayrenSX](https://github.com/RayrenSX/iUsbBridge) (基于 iUsbBridge，作者：RayrenSX). The interface uses [Lucide](https://lucide.dev/) icons and [MiSans by Xiaomi](https://hyperos.mi.com/font/zh/).

The Enclave desktop and Android apps are licensed under [GNU GPL v3.0 only](LICENSE). If you distribute a modified GPL-covered build, provide its corresponding source as required by the license. Third-party works retain their own terms. See [third-party notices](THIRD_PARTY_NOTICES.md).
