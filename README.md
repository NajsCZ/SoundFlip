<p align="center">
  <img src="Brand.png" width="92" height="92" alt="SoundFlip logo">
</p>
<h1 align="center">SoundFlip</h1>
<p align="center"><strong>Automatic audio switching for Windows 11</strong></p>
<p align="center">
  <a href="https://github.com/NajsCZ/SoundFlip/releases/download/v2.1.3/SoundFlip-2.1.3-Windows-x64.zip"><img src="DownloadButton.svg" width="360" alt="Download SoundFlip for Windows x64 (ZIP)"></a>
</p>
<p align="center"><a href="https://github.com/NajsCZ/SoundFlip/releases/tag/v2.1.3">Version 2.1.3</a> · 2.60 MB · No installation required · <a href="LICENSE">MIT license</a></p>

**Turn on your headphones or plug them in, and SoundFlip switches your audio to them. Turn them off or disconnect them, and your audio goes back to your speakers.**

Pick your two outputs once. SoundFlip runs in the system tray and changes the default Windows playback device for you. It works offline, remembers your choices across restarts, and leaves your microphone settings alone.

<p align="center">
  <img src="docs/soundflip-windows-11.webp" width="470" alt="SoundFlip 2.1.1 running on Windows 11 with Razer speakers active, a Logitech G522 LIGHTSPEED headset selected, and both outputs locked">
</p>

## Why I built it

My Logitech G522 headset uses a LIGHTSPEED USB receiver. When I switched the headset off, Windows still saw the receiver and kept sending audio to it. I wanted my Razer speakers to take over without having to open Windows sound settings every time.

SoundFlip can check the wireless connection on supported receivers. It can also watch for headphones that appear and disappear in Windows when you connect or disconnect them.

## Get started

**No installation is required.** SoundFlip runs directly from the folder where you extract it.

1. [Download the Windows ZIP](https://github.com/NajsCZ/SoundFlip/releases/download/v2.1.3/SoundFlip-2.1.3-Windows-x64.zip).
2. Right-click the ZIP in File Explorer and select **Extract All**. Choose a permanent folder on your C: drive, such as `C:\SoundFlip`, or any other folder where you can save files.
3. Open the extracted folder and double-click `SoundFlip.exe`. Keep `HeadsetControl.exe` in the same folder.

The ZIP also includes the `Source` and `ThirdParty` folders, `LICENSE` and `README.txt`.

> GitHub’s **Code → Download ZIP** option contains only the source code. Use **Download for Windows x64** above to get the app.

### Set up automatic switching

1. Choose your **Headphones** and **Speakers**. Click each padlock to keep that selection even when the device is off at startup.
2. Choose **Connection detection** using the table below.
3. Keep the speaker volume low and leave **Automatic switching** off. Turn your headphones on and off and check that the status changes both ways.
4. Enable **Automatic switching**. Select **Start with Windows** if you want SoundFlip to launch when you sign in.

| Your setup | Detection mode | What triggers a switch |
| --- | --- | --- |
| Supported wireless headset with a USB receiver | Select the matching **USB** receiver | The headset connects to or disconnects from the receiver. Leave the receiver plugged in. |
| Bluetooth, wired or USB headphones | **Windows device availability** | Windows marks the headphone output active or inactive. |

If your speakers are off when you sign in, SoundFlip keeps the locked selection and waits for them to return. You can unlock and reselect an output if a driver update changes its Windows device ID.

### Use SoundFlip in the system tray

- **Hide the window** by clicking **X** or minimizing it. If automatic switching is on, it keeps working in the background.
- **Reopen the window** by clicking the SoundFlip icon near the Windows clock. If the icon is hidden, click the up arrow first.
- **Quit SoundFlip** by right-clicking the tray icon and selecting **Exit**. Do this before replacing the files with a newer version.

## Compatibility and privacy

- The original setup uses a **Logitech G522 LIGHTSPEED** headset and **Razer Nommo** speakers. Other models depend on the receiver, driver and firmware. A receiver appearing in the list does not guarantee reliable power detection.
- In USB mode, removing the receiver leaves SoundFlip waiting for it. In Windows mode, a permanently active USB receiver or analog jack may hide the fact that your headphones are off.
- SoundFlip waits for two consecutive negative readings before switching to speakers. A prolonged wireless interruption can also trigger a switch. Pause automatic switching for private listening.
- Apps that select a specific device may ignore changes to the Windows default. Select **System Default** in the app if you want it to follow SoundFlip.
- SoundFlip stores settings locally and has no telemetry. The PayPal and email buttons open your browser or mail app only when you choose to use them.

## Build from source

Use 64-bit Windows 11 with the .NET Framework 4.8 or 4.8.1 C# compiler. No NuGet packages are required.

1. Clone this repository or extract the source ZIP into a writable folder.
2. Download the [HeadsetControl 4.4.0 portable Windows executable](https://github.com/Sapd/HeadsetControl/releases/download/4.4.0/headsetcontrol-windows-x86_64.exe). Save it as `HeadsetControl.exe` next to `Build.cmd`. If you are building from the Windows package's Source folder, the build script copies the bundled helper from the parent folder.
3. Open PowerShell in that folder and run `Get-FileHash .\HeadsetControl.exe -Algorithm SHA256`. Compare the result with the pinned checksum below.
4. Right-click the SoundFlip tray icon and choose **Exit** if the app is running. Run `.\Build.cmd` to compile or `.\RunChecks.cmd` to rebuild, run the tests and generate a UI preview. Launch `SoundFlip.exe`.

Expected SHA-256 for the helper

```text
7655c4f43206a7e53891e86134d5f5b54009c00ec98fd6d6d7095ed218399c96
```

The test build shares audio settings with the copy you normally use. Launching another copy leaves the existing startup entry unchanged.

## Make it your own

**SoundFlip is free and open source.** You can inspect the code, fork the project, add support for your own hardware, and share your changes under the [MIT license](LICENSE). See [CONTRIBUTING.md](CONTRIBUTING.md) for a guide to the code and tests. Pull requests are welcome.

Have an idea but prefer not to write the code yourself? [Email me at kingstoncz@gmail.com](mailto:kingstoncz@gmail.com?subject=SoundFlip%20feature%20request) or open an issue. Tell me what you would like SoundFlip to do. I can look into adding a feature or adapting the app to your setup. For bug reports, please include your Windows version, headset model, connection type and what happened.

If SoundFlip saves you a few clicks every day, you can [support development on PayPal](https://paypal.me/najscz). Donations are entirely optional. The in-app donation form lists USD, EUR and CZK in that order, with USD selected by default.

## License and credits

SoundFlip's code, documentation and graphics are covered by the [MIT license](LICENSE). Keep the copyright and permission notice when sharing copies or substantial portions.

[HeadsetControl](https://github.com/Sapd/HeadsetControl/releases/tag/4.4.0) is a separate open-source utility distributed under GPLv3. The Windows package includes its license and matching source archive in the ThirdParty folder. This repository contains SoundFlip's source and assets.

SoundFlip is an independent project with no affiliation to the hardware manufacturers.
