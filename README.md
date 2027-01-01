<p align="center">
  <img src="Brand.png" width="82" height="82" alt="SoundFlip logo">
</p>
<h1 align="center">SoundFlip 3.0.1</h1>
<p align="center"><strong>One PC, two headsets and a two-way intercom.</strong><br>Share the game, talk to each other or switch automatically between headphones and speakers.</p>
<p align="center">
  <a href="https://github.com/NajsCZ/SoundFlip/releases/download/v3.0.1/SoundFlip-3.0.1-Windows-x64.zip"><img src="DownloadButton.svg" width="360" alt="Download SoundFlip 3.0.1 for Windows x64 (ZIP)"></a>
</p>
<p align="center"><a href="https://github.com/NajsCZ/SoundFlip/releases/tag/v3.0.1">Version 3.0.1</a> · Windows 11 x64 · No installation required · <a href="LICENSE">MIT license</a></p>

**Turn on your headphones or plug them in, and SoundFlip switches Windows audio to them.** Turn off the last active pair and the sound goes back to your speakers. Save as many [headsets](#switch-among-multiple-headsets) as your PC can distinguish, then pick two for Shared Mode.

[Quick start](#quick-start) · [Discord playback](#include-calls) · [Automatic switching](#switch-among-multiple-headsets) · [Voice chat](#share-one-microphone-input-in-a-call-or-game) · [Release notes](RELEASE_NOTES.md) · [Build from source](#build-a-local-copy)

## Shared Mode and two-way intercom

You're in the middle of a game. Your partner puts on a wireless headset in the next room. With **Auto share** and **Auto mics** set up, they hear the game and you can talk to each other right away. Both headsets connect to the same PC. The intercom works offline, anywhere within headset range, without a phone, chat app or extra mixer.

- **Listen together.** Turn on [Auto share](#auto-share) for your chosen pair. Both headsets play the same audio when they are on. Turn one off and the other keeps playing. Microphones stay off unless you enable them separately.
- **Talk both ways.** Approve both microphones with [Auto mics](#auto-mics). Each person can hear the other, even when both speak at once. Adjust each microphone separately and [lower game or music volume during speech](#lower-pc-sound-while-talking).
- **Choose what your guest hears.** In [manual Shared Mode](#manual-shared-mode), share the main headset's audio, a single app or just your voice. Choose **Partner only** for an intercom without PC audio in the guest headset.

<p align="center">
  <img src="Interface.png" width="47%" alt="SoundFlip Home before setup, with empty headset and speaker slots">
  <img src="AutoShare.png" width="47%" alt="Two headsets sharing audio with separate microphone levels and a 30% reduction in PC volume during speech">
</p>

To send both voices to Discord, Steam, a game or another call app through one input, you also need a [compatible audio connection](#share-one-microphone-input-in-a-call-or-game).

## Switch among multiple headsets

Keep a gaming headset, wireless earbuds and a wired pair connected to one PC. Add each one under **Devices → + Add headset**. During automatic switching, the most recently activated headset plays. Turn it off and another active headset takes over.

**SoundFlip has no fixed limit on saved headsets.** Your PC, Windows and audio drivers determine how many devices you can connect and control separately. Each headset needs its own Windows playback output, and identical USB receivers can share a detection ID. See [headset detection](#headset-detection) for details. **Shared Mode plays on two headsets at a time**, the pair you select as **MAIN** and **GUEST**.

## Quick start

1. **Run SoundFlip.** Exit any older copy from the tray near the Windows clock. Extract [SoundFlip-3.0.1-Windows-x64.zip](https://github.com/NajsCZ/SoundFlip/releases/download/v3.0.1/SoundFlip-3.0.1-Windows-x64.zip) into a permanent folder such as `C:\SoundFlip`. Keep `HeadsetControl.exe` beside `SoundFlip.exe` and double-click `SoundFlip.exe`.
2. **Pick your devices.** On Home, choose your headset under **MAIN** and your speakers under **SPEAKERS**. Choose a second headset under **GUEST** for sharing. A new profile starts with empty slots. Upgrades keep your local settings.
3. **Try the switch.** Enable **Auto switch** on Home. Set your player or game to the Windows default output and play something quietly. Leave USB receivers plugged in. If a powered-off headset still shows **On**, open **Devices → Headset detection**.
4. **Switch calls too.** On Home, turn on [**Include calls**](#include-calls) next to **Auto switch**. In Discord, select **Voice & Video → Output Device → Default**. The option starts off because calls can be heard on speakers or a shared headset.
5. **Try it together.** Enable **Auto share** and review the prompt. Turn on both headsets. To use the intercom, select **Auto mics**, check both microphone names and confirm. Use **Sharing now** to adjust levels.

> **Privacy tip** — The guest can hear calls and notifications playing on MAIN. Audio can return to the speakers when all headsets are off. Mute the speakers before sharing private audio.

**Speakers on a 3.5 mm jack** work when Windows offers the motherboard audio output separately from the headset. Under **SPEAKERS**, choose the sound card output, often **Speakers (Realtek Audio)**. The speakers' own power switch may be invisible to Windows. Leave them powered on for automatic playback. If both jacks share a single Windows output, SoundFlip cannot select between them.

## Include calls

**Want Discord to switch with your music?** Windows can use a separate output for calls. Enable **Include calls** to switch both outputs together.

1. Choose your headset under **MAIN** and your monitor or speakers under **SPEAKERS**. Turn on **Auto switch**. If you are sharing, stop manual sharing or turn off one headset and wait for Auto share to stop.
2. On Home, enable **Include calls** and confirm. It starts off for both new and existing users. People in the room may hear calls on the speakers. With Auto share, your guest may hear them too.
3. In Discord, choose **User Settings → Voice & Video → Output Device → Default**. In Windows 11, check **Settings → System → Sound → Volume mixer → Apps → Discord** while Discord is playing. Set the output to **Default** there too. Leave the input alone.
4. Play some music while a friend talks. Turn off the last headset, then turn it back on. Check that you hear both sources on each output. Rejoin the call if Discord keeps using its old output.

**Include calls** follows Windows playback when the active device changes. It also works with Auto share on MAIN. Turning it off leaves the current Windows output selected and stops future communications changes during automatic switching. You can choose a separate call device again in Windows. Manual Shared Mode continues to manage playback defaults for that session.

A fixed app output can bypass the Windows default. If you still hear only music, open **Report**, choose **Mark issue now**, wait for the next scan and check **Windows defaults**. With the last headset off, look for **media speakers, communications speakers**. The report shows the Windows defaults, not an individual app's output. No extra microphone or mixer is required to hear incoming calls.

## Auto share

**Auto share is off by default.** Choose **Auto share** on Home. At the first prompt, review what will change and choose **Yes** to enable it. This also turns on **Automatic switching** and **Start with Windows** for this copy. If another copy owns the startup entry, SoundFlip asks before replacing it. To launch SoundFlip yourself, turn off **Start with Windows** separately. If you only need automatic switching at sign-in, choose **Start with Windows** on Home.

SoundFlip remembers your pair across restarts. Here is what happens when those are the only two headsets in use.

| Confirmed headset status | Where sound plays |
| --- | --- |
| Only one is on | The active headset |
| Both are on | MAIN plays directly and **Mirror main headset** copies its stereo playback to GUEST |
| One turns off during sharing | Mirroring stops and playback goes to the remaining headset |
| Both are off | Your saved speakers, when available |

If you have more headsets, [normal switching](#which-device-plays) applies whenever the pair is not sharing. Sharing starts only when **both** selected headsets report **On**. Auto share alone leaves the microphones off. It preserves a separate communications output unless you enable **Include calls**. Sound played through MAIN can include private calls and notifications. Apps pinned to a different device may be absent from the guest mix.

Select **Sharing now** to adjust **Guest volume**. Turn off **Auto share** before changing the pair or using manual **Shared mode**. This clears the Auto mics permission and leaves **Automatic switching** and **Start with Windows** as they were.

## Auto mics

1. Turn on both headsets and unmute their physical microphones. Select **Auto mics** on Home.
2. Check both pairs in the prompt. Each headset should have its own matching microphone. Choose **Yes** to allow automatic local conversation. If a microphone is missing or incorrect, turn off **Auto share**, open **Shared mode** and select the correct microphone under each headset. Return to Home and try again.
3. Speak into each microphone in turn. Each person should hear the other. You can also talk at the same time. To reduce a delayed echo of the guest's voice, music in the guest headset may dip briefly while the guest speaks.

If Auto share was off, this also enables **Auto share**, **Automatic switching** and **Start with Windows**. If Auto share was already on, your startup choice stays as it was.

**Auto mics starts a continuous local conversation when both headsets are on**, including when SoundFlip is hidden or restarts. The conversation stops when SoundFlip confirms either headset is off. A short G935 power check can keep existing mics open for up to 5 seconds. If a microphone disappears, SoundFlip waits for the approved microphone to reconnect. Auto mics leaves the Windows recording default unchanged and does not send voices to a call app. Other apps can still use their selected microphones independently.

Open **Sharing now** to check both mic meters or adjust **Mic volume**. Click one microphone's status to mute or unmute it. A saved gain of 0% keeps that microphone silent. Raise **Partner volume** if the main listener cannot hear the guest.

**To keep listening without the microphones**, turn off **Auto mics** on Home, choose **Turn off Auto mics** from the tray, or open **Sharing now** and select **Mute both mics**. All three clear the saved microphone permission. Auto share stays on.

## Lower PC sound while talking

Turn on both headsets, **Auto share** and **Auto mics**. Choose **Sharing now** on Home. Click the **Lower PC sound while talking** label to try 30%, or drag the slider from 0% (Off) to 100%. Use the arrow keys for 5% steps. SoundFlip saves the percentage for next time. The same control is available in manual **Shared mode**.

SoundFlip checks each enabled microphone separately for speech. It looks for sustained, changing patterns in pitch and frequency content. A key press, a desk tap or a steady fan is less likely to turn down the game. A TV, someone else speaking nearby or some other complex sounds can still trigger it. Whispers and voices covered by noise may go undetected.

The slider sets how much quieter apps get. At 30%, an app playing at 80% goes to 56%. Both people can speak together without doubling the reduction. SoundFlip leaves local conversation at your chosen levels, waits briefly between words and fades supported apps on MAIN back up when you finish. Speech detection runs locally in memory and only controls this volume change. Moving the slider never turns on a microphone. The manual Voice gate is separate.

Use **Mirror main headset** to hear the same change on GUEST. The feature works through Windows app volume controls on MAIN. Incoming voice in a game or call app can get quieter with that app. Exclusive playback, other audio outputs and some shared sessions may be unaffected. A separate app capture can behave differently from the mirror.

SoundFlip restores the levels it changed on a normal stop and respects manual mixer changes. If Windows or the app shuts down unexpectedly during speech, check **Settings → System → Sound → Volume mixer** and readjust any affected apps. Set the slider to **Off** to stop automatic volume changes.

## Manual Shared Mode

On **Home**, turn off **Auto share** and select **Shared mode**. **Home** at the top right takes you back. **Setup guide** at the bottom explains the mixer. Normal switching continues until you start a session.

1. Turn on the saved pair and check the **MAIN** and **GUEST** assignments.
2. Keep both mics off and **Voice chat** on **Local only**. Select **Guest audio → All PC sound**. Choose **Start sharing** at low volume and confirm. Start or resume playback with the player set to the Windows default.
3. If one headset stays silent or you see `0x8000000E`, stop sharing and select **Mirror main headset**. Start sharing again. This copies playback from MAIN to GUEST without Stereo Mix or a microphone.

![Shared mode with two headsets and microphone controls](Shared.png)

### Talk without a call

For music and conversation, select **Guest audio → Mirror main headset**. To talk without sharing PC sound, choose **Partner only**. Keep **Voice chat → Local only**, match both microphones, turn on **Hear each other** and set each mic to **Mic on** or **Voice**. Select **Start sharing**. Leave both receivers connected to the same PC. No account or internet connection is needed.

### What the guest hears

- **All PC sound** includes games, calls and notifications. Close private audio before sharing. SoundFlip normally excludes its own audio and supports two-way local talk. If Windows cannot start this capture, SoundFlip automatically switches to **Mirror main headset**.
- **Mirror main headset** copies the main Windows playback output. **Hear each other** works in both directions. SoundFlip reduces the guest's own voice in the copy sent back to GUEST. If you still hear an echo, try **Partner only**.
- To share **one app**, play sound in it and select its process. Child processes are included. Select it again after a restart. If the selection fails, sharing stops without capturing any other apps.
- **Partner only** skips PC capture. Keep **Hear each other** on for conversation. Apps playing sound on MAIN may still be audible to the main listener.

### Check the signal

Click **Guest audio** while sharing for route details. **IN** shows captured PC audio. **OUT** shows sound sent to GUEST, including any partner voice. A dark IN meter is normal in Partner only.

- If IN stays dark during music, check that playback uses the Windows default or MAIN and restart playback. If needed, stop sharing and try **Mirror main headset**.
- If IN moves but OUT stays dark, check the guest headset power status and **Guest volume**.
- If OUT moves but the guest hears nothing, check the headset volume wheel, Windows volume mixer and the selected playback device. OUT cannot measure sound at the physical earcups.

If one person is silent, check the microphone under their headset, physical mute, mic gain and Windows microphone access for desktop apps. In manual mode use **Mic on** to test without a voice threshold. If the GUEST meter moves but the MAIN listener hears nothing, check **Hear each other** and raise **Partner volume**.

During a manual session, Windows playback stays on MAIN while either headset is active. If both turn off, SoundFlip selects your saved speakers when available. Apps with fixed outputs may ignore Windows defaults.

### Listen and speak

- Use Windows to adjust the main headset's PC audio. **Partner volume** adjusts only the guest's voice in the main headset. **Guest volume** adjusts the entire guest mix.
- **Mic off** removes your voice from the mix. **Mic on** includes it while your headset is active. **Voice** passes sound above a threshold and can also pick up noise. It controls the manual sound gate, independently of **Auto mics** on Home. Use **Mic volume** to set gain from 0% to 150%. Start at 100%.
- An enabled mic can resume when its headset powers back on during a session. Listening volume doesn't mute it. **SoundFlip mute affects only its own mix.** Other apps can still use the mic directly. Use hardware mute for privacy.

## Share one microphone input in a call or game

In manual **Shared mode**, two people can use one recording input in Discord, Steam, in-game voice chat or WhatsApp Desktop. App mute and push-to-talk affect both people.

SoundFlip doesn't create a virtual microphone. Windows must already have a recording input that can receive audio from a spare playback output. You can listen together and talk locally without this connection.

End calls, close recording apps and stop sharing before changing devices. Note your current playback and recording choices. Choose a separate unused playback output and its matching input.

- **Stereo Mix** or **What U Hear** needs a spare output on the sound card that supplies this input.
- **Line In** needs a physical cable from a spare line output. Start at low volume.
- **An existing virtual cable** can connect its playback side, often **CABLE Input**, to its recording side, often **CABLE Output**. Choose the recording side in the call app.

**Keep audible speakers, games, notifications and all other playback off this spare output.** Stereo Mix can capture everything playing there. If you can't isolate it, use **Local only** and choose one physical mic in your call app.

1. In **Voice chat**, choose the matching pair. Use an output separate from your saved headsets, speakers and all Windows playback defaults. If the list is empty, choose **Find Stereo Mix in Windows…** to open Sound settings. Under **Recording**, right-click the device list and enable **Show Disabled Devices**. If your card provides Stereo Mix, enable it, then reopen **Voice chat**.
2. Match each headset to its microphone and set both to **Mic on** or **Voice**. Select **Start sharing**. Choose whether to make the combined input the Windows default for this session. This setting covers console, multimedia and communications. SoundFlip sends a short test tone through the spare output before sending any voices. If the check fails, verify the pairing, cabling and volume. A successful test confirms a connection but cannot guarantee isolation.
3. In the call app, select the tested recording input or use the Windows default if you changed it above. Some apps need an explicit selection or restart. Keep playback on the main headset or Windows default.
4. While sharing, use **Voice chat** to switch the mic mix on or off. In a private test, confirm that both voices arrive without games or incoming speech. Turn voice chat off if you hear echo or other audio. **Hear each other** works independently.

## Stop sharing or exit

**X** hides the window. Sharing continues. During a manual session, right-click SoundFlip near the clock and choose **Mute both mics** to mute both voices in SoundFlip.

To end automatic listening, turn off **Auto share** on Home. For manual sessions, end the call before choosing **Stop sharing** in the window or tray. SoundFlip tries to restore Windows defaults it changed if they still point to its selections. Verify the defaults afterward and restore any in-app changes yourself.

Click the tray icon to reopen SoundFlip. Right-click and choose **Exit** to quit. At the next launch, **Auto share** and **Auto mics** can resume if you left them enabled. Manual sessions and voice chat require a new start.

## Devices and automatic switching

Open **Devices** at the top of Home for advanced settings. Turn off **Auto share** before changing your listening pair. Use **+ Add headset** to save additional headsets. To pick a new pair from those you already saved, return to **Home** and click **MAIN** or **GUEST**. Choose **Swap** to exchange roles. Confirm Auto mics again if you want to use the intercom with the new pair.

![Devices with headset detection and locks](Devices.png)

### Headset detection

SoundFlip automatically selects the matching receiver for **Logitech G522, G935 and G933**. Windows may display **G935/G933s**, **G933s/G935** or **G933s**. These names all use the G935 receiver ID. The G933 has a separate ID.

If the playback name is unfamiliar and SoundFlip finds an unused supported receiver, it asks you to choose a USB receiver or **Bluetooth or cable** before saving. Without an available receiver, SoundFlip follows Windows.

To adjust detection, select a headset under **Edit headset** and click **Change** under **Headset detection**. The menu automatically scans for receivers.

- **USB receiver · [name]** checks headset power through the receiver. A clear match is marked **(recommended)**. SoundFlip can assign each USB vendor and product ID combination only once. It cannot track the power of two receivers with identical IDs separately.
- **Bluetooth or cable · Windows** follows Windows playback availability. Use this when the output becomes inactive on disconnect. Some USB adapters stay active after power-off. For those, use receiver detection when supported.
- **Scan USB receivers again** refreshes the list after you plug in a receiver.

### Manage saved headsets

SoundFlip monitors all saved headsets. **Edit headset** selects which settings you see. Each headset has its own padlock. The speaker lock is shared. Lock an output to keep its Windows ID and name while it is offline. To remove a headset, select it, unlock it and click the trash icon next to **+ Add headset**.

Adding another headset or changing detection leaves **Automatic switching** in its current state. Replacing an output or removing a headset pauses switching. Test at low volume and re-enable it afterward.

### Which device plays?

During normal automatic switching, the most recently powered-on headset takes priority. The first saved headset wins a tie. After the active headset turns off, the next active headset takes over. SoundFlip chooses speakers only once all saved headsets are off. Most headsets need two consecutive off readings. G935 USB detection uses a [longer check](#checking-and-audio-dropouts). If the receiver and its Windows output disappear together, two consecutive unplugged readings are sufficient.

A missing receiver alone does not trigger a switch to speakers while its Windows playback output remains active. Repeated wireless errors can resemble a power-off, and Windows can change outputs independently. For private audio, pause switching or mute the speakers. Apps with a fixed playback output may need to use **System Default**.

Automatic switching changes the console and multimedia playback defaults. **Include calls** adds communications playback. Neither setting changes the default microphone.

## If the window does not open

Extract the entire Windows ZIP and run **SoundFlip.exe**. Double-click it again to bring the existing SoundFlip window back from the tray. If an older copy is running, choose **Exit** from its tray menu first.

Open **Check-startup.cmd** in the extracted folder for a read-only check. It looks for the two executables, checks whether SoundFlip is running and shows the latest local startup report. It does not launch the app, change settings or send data. Review the timestamp and text before sharing a screenshot.

The report at `%LOCALAPPDATA%\G522Switch\Startup-3010.log` (fallback `%TEMP%\SoundFlip-Startup-3010.log`) contains the startup steps and error codes without device names or audio. A problem before managed startup can prevent creation of the report. Leave Windows security protections enabled.

## Checking and audio dropouts

A G935 USB receiver can return a negative reading when the battery query fails. SoundFlip waits for at least four consecutive negative results over at least four seconds before switching away. A positive result ends the check immediately. This can delay the switch when you actually turn the G935 off.

During **Checking**, already open **Auto mics** can keep working locally for up to 5 seconds after the first negative G935 reading. Both approved inputs and both outputs must still be available, with the other headset confirmed on. A single unanswered check has a shorter limit of 1.6 seconds. Muting still works. SoundFlip cannot open or retry a mic during this hold. It never sends this local conversation to a voice chat device.

If the check lasts longer, the microphones pause until the pair is confirmed again. Mirroring can continue for up to 6.5 seconds from the first negative G935 reading. A missing output ends this protection. Uncertain readings cannot start sharing. This extended microphone hold only applies to Auto mics with the G935 receiver.

## Report a problem

1. Open **Report** on Home or right-click SoundFlip by the Windows clock and choose **Diagnostic report**. Click **Mark issue now** when you notice a problem. This adds a timestamp to the history.

2. After the problem stops, click **Refresh**. Review the preview and choose **Save TXT** or **Copy report**. Both use the text shown in the preview.

3. **Email developer** opens a draft for kingstoncz@gmail.com. Attach the TXT yourself or paste the copied report. Include your headset models, what you were doing and what you expected. Nothing is sent automatically.

The summary shows the current session, app and system versions, settings, receiver checks, Windows playback defaults, sharing and microphone status. Events include launches, settings errors, playback requests, USB replies, mic retries, capture interruptions and gaps of at least 60 ms between guest output writes. A pause between scans may go unnoticed. Software counters cannot confirm radio reception or what you heard.

The **Local mic pauses during USB rechecks** counter tracks observed pauses while checking a receiver. It cannot measure what reached your ears.

The latest **Mic packet gaps** row counts delays of 80 ms or more between deliveries of microphone data while an input is open. It includes the longest delay for MAIN and GUEST. This can reveal a stall even when both inputs stay open. Silent samples still count as data. A gap alone does not establish a hardware fault. The report records the selected percentage and mixer errors without a timeline of speech.

SoundFlip keeps the latest 600 timestamped events across launches in `%LOCALAPPDATA%\G522Switch\SoundFlip-history.log`. If storage is unavailable, the report uses memory. The last few events may be lost after a sudden crash. The history includes sensor categories such as G935 USB, with no recordings, device IDs, custom device names or raw error messages. **Clear history** removes the local event history. It leaves exported reports and the separate startup log alone.

To narrow down a dropout, play a quiet, continuous sound on GUEST alone, then on both with Auto mics off, then on both with Auto mics on. Note the time and whether the guest was speaking. For a comparison, exit SoundFlip from the tray and select GUEST directly in Windows.

## Settings and upgrades

SoundFlip saves your device list in `%LOCALAPPDATA%\G522Switch\SoundFlip-Headsets.txt`. The folder name is retained for compatibility. Back up this folder before upgrading. If the device list is missing, SoundFlip imports earlier settings and leaves `SoundFlip.txt` and `settings.txt` intact.

Launching another copy alone leaves the startup entry unchanged. To move startup, select **Start with Windows** in the new copy or enable **Auto share**, then confirm the change if prompted.

SoundFlip remembers **Include calls** in `CallPlayback.txt` beside the device list. The file contains just the opt-in flag.

Shared mode stores headset and mic identifiers, volumes, gains and the local conversation preference in `%LOCALAPPDATA%\G522Switch\Native.txt`. The optional `Native.txt.duck` file stores the speech reduction percentage. The adjacent `AutoShare.txt` stores the Auto share preference and the chosen MAIN and GUEST identifiers. `LocalMics.txt` stores the separate Auto mics permission for the approved headset, receiver and microphone IDs. Voice chat permission lasts only for the current manual session. SoundFlip processes audio in memory and does not save recordings or send telemetry.

To remove SoundFlip, turn off **Auto share**, stop any manual session and disable **Start with Windows** in the copy that owns the startup entry. Choose **Exit** from the tray and delete the extracted folder.

## Build a local copy

Use the .NET Framework 4.8 or 4.8.1 C# compiler on 64-bit Windows. The scripts use the Framework64 compiler in the Windows folder. No NuGet packages are needed.

1. Extract the entire release to a writable folder. Click **Open source** in SoundFlip to open this directory, or go to **Source** in Explorer.
2. Exit the running copy of SoundFlip. Double-click **Build.cmd** or run it in Command Prompt. It creates **SoundFlip.exe** in this directory and copies the original helper from the parent release folder if needed.
3. If you have only the source ZIP or a repository checkout, download [HeadsetControl 4.4.0 for Windows x64](https://github.com/Sapd/HeadsetControl/releases/download/4.4.0/headsetcontrol-windows-x86_64.exe). Put it beside Build.cmd and rename it **HeadsetControl.exe**. Compiling works without the helper. The app and full tests require it.
4. Run **RunChecks.cmd** from Command Prompt. It rebuilds the executable, runs the test suites and generates UI previews. Run your new **SoundFlip.exe** in this folder to try your changes.

Verify the helper in PowerShell with `Get-FileHash .\HeadsetControl.exe -Algorithm SHA256`. The pinned SHA-256 is `7655c4f43206a7e53891e86134d5f5b54009c00ec98fd6d6d7095ed218399c96`.

Local builds and packaged copies share audio settings. Automated checks cannot verify physical USB power detection, driver behavior, echo, latency or a real call.

## Feedback and contributions

**Share app** copies [the public SoundFlip link](https://github.com/NajsCZ/SoundFlip) to your clipboard. Paste it into a message to share the app. **Star** opens the project page in your browser. Select **Star** on GitHub if you like the project. Neither button sends your report, settings or audio.

Anyone can inspect, modify and share SoundFlip under the MIT license. See [CONTRIBUTING.md](CONTRIBUTING.md) for a code map and hardware checklist. Use **Contact** or [kingstoncz@gmail.com](mailto:kingstoncz@gmail.com) exclusively for bug reports and feature ideas. If you need a change for your setup, describe what you would like SoundFlip to do and include your Windows version and headset models.

Donations through [PayPal](https://paypal.me/najscz) are optional. Choose USD, EUR or CZK, then check the amount and recipient on PayPal. SoundFlip never handles payment credentials.

## License and dependencies

This unsigned build is independent of headset manufacturers. The SoundFlip code, documentation and included SoundFlip graphics are available under the [MIT license](LICENSE). Keep the copyright and permission notice when sharing copies or substantial portions.

[HeadsetControl](https://github.com/Sapd/HeadsetControl/releases/tag/4.4.0) is an independent executable distributed under GPLv3. Its own license applies. The Windows ZIP includes its license and matching source archive in ThirdParty. Keep those files with the helper when redistributing that bundle.
