# Contributing to SoundFlip 3.0.1

Work on a copy or a branch. Follow the [build instructions](README.md#build-a-local-copy) and run `RunChecks.cmd`. Include a test or a short explanation of what you checked. Say which results came from simulated devices and which from physical hardware.

## Code map

| Files | Responsibility |
| --- | --- |
| SoundFlip.cs, Startup.cs, Tray.cs | Window, device polling, startup and tray controls |
| HomeUI.cs, HomeDesign.cs, Design.cs | Home and advanced Devices controls |
| AutoShare.cs, AutoShareTests.cs | Ordered pair, saved opt-in, power state checks and retries |
| MicConsent.cs, MicConsentTests.cs | Local microphone opt-in, exact device checks and permission tests |
| ReturnFilter.cs, ReturnFilterTests.cs | Reduce the guest voice in the mirrored playback sent to the guest |
| Audio.cs, Detection.cs | Windows defaults, saved devices, switch priority and HeadsetControl queries |
| SharedUI.cs, SharedDesign.cs | Shared controls and two-headset display |
| SharedSettings.cs | Device pairing, saved preferences and candidate recording paths |
| SharedSession.cs | Worker lifetime, current microphone state and headset readings |
| Wasapi.cs, ProcessAudio.cs | Windows capture, playback, live process selection and loopback |
| GuestCapture.cs, MirrorFormat.cs | Main endpoint fallback, multichannel decoding and sample rate conversion |
| NativeTools.cs, NativeDefaults.cs | Level gates, test tone, default devices and restoration |
| SpeechDetector.cs, SpeechDucking.cs, SpeechDuckingTests.cs, ProcessAudio.cs | Mic activity, per-session Windows volume, manual override and restore tests |
| NativePump.cs, NativeMix.cs, NativePumpTests.cs, NativeMixTests.cs | Mixing at 48 kHz, per-destination buffers and simulated audio tests |
| Stability.cs, ReportHistory.cs, ReportDialog.cs, StabilityTests.cs, CompatibilityTests.cs | Bounded local diagnostic history, export, privacy and release binary checks |
| Support.cs, Preview.cs | Contact and PayPal links, UI previews |

For a first edit, adjust a color in Design.cs and compare the [Home](Interface.png), [Devices](Devices.png), [Auto share](AutoShare.png) and [Shared mode](Shared.png) previews. For a routing change, add a simulated regression case before testing live devices.

## Home and Auto share checks

Before a hardware test on Windows 11 x64, note your playback and recording defaults. Close calls and recording apps. Mute speakers, keep headset volume low and use two different physical headsets. Test with separate microphones for the manual mixer checks.

- On a fresh Windows profile with connected devices, verify all three slots are empty and automatic options are off. Select **MAIN**, **GUEST** and **SPEAKERS** on Home. Swap the two headsets. Check that the order survives a restart. Open **Devices**, verify the same choices, and return with **Home**.
- Test declining and accepting the first **Auto share** prompt. Verify that enabling it turns on **Automatic switching** and **Start with Windows** for the selected portable copy. Test the confirmation before replacing an older startup entry. Disable startup separately and verify a manual launch still respects the saved pair.
- Start with one headset on. Expect ordinary playback. Turn on the other and verify automatic **Mirror main headset** starts only after both report **On**. Check stereo on both, the **Sharing now** button and guest volume. With **Auto mics** and **Include calls** off, keep microphones closed, voice chat off and the separate communications default unchanged.
- Power down either headset. Verify mirroring stops and playback follows the remaining headset. Power down both and check speaker fallback. Repeat in the reverse order, with the window hidden, and after signing in with both headsets on. Check missing receivers, uncertain readings and a failed capture attempt. Repeated failures must not produce a rapid restart loop.
- Verify **AutoShare.txt** stores only the opt-in and ordered pair. Try an invalid file and mismatched or duplicate IDs. No unapproved pair may start. Check that earlier manual microphone choices cannot grant microphone or chat permission at startup.
- Turn **Auto share** off. Check ordinary switching and the existing startup choice remain unchanged. Change the pair and enter **Shared mode**. Verify the top **Home** button and bottom **Setup guide**.

## Auto mics checks

- Decline the **Auto mics** prompt and check that no mic opens. Confirm the exact G522 and G935 inputs in both headset orders. If Auto share is off, accepting should enable it and offer startup. If Auto share is already on with startup disabled, startup should remain disabled.
- With both headsets on, test continuous local speech in each direction and simultaneously. Verify the app leaves recording defaults and chat routing untouched. Repeat while hidden and after signing back in. A confirmed power-off must close both mics.
- Disconnect one input. Confirm that another mic of the same model cannot replace it and that reconnecting the approved ID works. Check swapped, duplicate, virtual and mismatched devices, changed USB detection, malformed `LocalMics.txt` and denied mic access.
- Test **Auto mics** on Home, **Turn off Auto mics** in the tray and **Mute both mics** in the automatic details separately. Each should clear permission across restarts and keep automatic playback enabled. Turning off **Auto share** must also clear microphone permission.

## Stability checks

- With G522 off, turn on G935. Feed two negative USB replies followed by a positive one. The Windows playback target should remain G935. Repeat with over four fast negative replies spanning less than four seconds and with three replies spanning over four seconds. Check cold start, a gap longer than five seconds, recovery, a failed probe, both receiver and endpoint unplugged, and sustained power-off.
- With G522 on MAIN and G935 on GUEST, play continuous audio. During a G935 recheck, keep playback on an established pair. Only approved, already open Auto mics may continue locally for up to 5 seconds after a negative reading or 1.6 seconds for a single missed reply. Confirm that mute, input removal and permission changes take effect immediately. No mic may open, retry or transmit to voice chat during a hold. Verify a hard limit of 6.5 seconds from the first missed reply, including repaints and repeated scans. For other USB misses the single retry still expires after 1.6 seconds. A missing output cancels playback protection. Check the same behavior when G935 is MAIN.
- In manual sharing, test G935 on GUEST with MAIN already powered off and both USB endpoints present. Verify that only an established stream survives the recheck. Confirm a fresh pair starts with both headsets on, that explicit stop wins and that automatic failure of a running session re-evaluates devices before selecting speakers.
- Try 150% guest mic gain, 33% partner volume and 34% guest volume. Check mono and stereo music with pauses, background noise and both voices. Listen on GUEST for excessive attenuation or delayed self-monitoring.
- Open **Report** from Home and **Diagnostic report** from the tray. Mark an issue, refresh after recovery, save the TXT and compare with the preview. Check that the email draft has no report or attachment. Restart and check the marker survives. Clear the history and restart again. Make sure exported files remain intact. Check for absence of endpoint IDs, custom names, raw helper output, private paths and recordings.
- Test a separate analog motherboard playback endpoint with the headset on USB. Check speaker fallback after the last headset powers off and the return to headphones on power-up.

## Manual Shared mode checks

Leave Auto share off for these tests.

- Start with **Local only**. Check that the main headset plays Windows audio directly. Compare guest playback with **All PC sound**, one playing app and **Partner only**. Test a process restart. Losing the selected process must never expand capture to all apps.
- Reproduce a process activation failure such as `0x8000000E`. All PC sound should switch to mirroring the exact MAIN endpoint. A specific app must stop instead. Direct **Mirror main headset** should bypass process capture. Check IN and OUT with music. Enable both microphones and **Hear each other**. Verify the G935 guest reaches the G522 listener while the guest hears the G522. Listen for a delayed copy of the guest voice in GUEST. Brief dips in guest music can occur during speech. Check that the music recovers during silence.
- For a local conversation without a call, test **Partner only** with both mics enabled. It should work even if both kinds of PC capture fail.
- Check **Hear each other** one mic at a time. Verify opposite-headset monitoring without self-monitoring. Test independent gain, **Voice**, background noise, **Mic off** and both volume controls. Listen for feedback, clipping and gradual drift during a long session.
- Power down one headset. Its mic must leave the mix. Check that unknown or stale power readings never enable a mic or trigger speaker fallback. Confirm the main playback default while either headset is active and speaker fallback only when both are confirmed off.
- Test **Mute both mics** from the tray with the window hidden. Reopen SoundFlip and verify it saves only the two headset and microphone IDs, levels and local conversation preference in `Native.txt`. With Auto share disabled, a fresh launch must leave sharing, microphones and voice transmission off.
- Test voice chat only with an isolated spare playback output and its matching recording input. Keep all other audio and audible speakers off that path. Try a mismatched pair and confirm a failed test blocks sending. Use a private test call for a working pair. Both enabled voices should reach the input without game sound, notifications or incoming speech.
- Test explicit app input selection and temporary Windows recording defaults separately. Check console, multimedia and communications roles after stopping. Preserve manual changes made during a session. Test disconnects during startup and playback, denied mic access, interrupted tests, stopping and tray exit.

## Incoming call playback

- With Auto switch enabled and all headsets off, choose the monitor for music and a different Windows communications output. Decline **Include calls** and confirm the two defaults stay separate. Confirm the prompt next time and verify only the communications playback endpoint moves to the monitor. Check the recording default before and after the switch.
- In a private test call, set Discord and its Windows app output to Default. Play music and check both sources on headset power-up and confirmed power-off. Repeat after a restart. Repeat with Auto share, then power down one headset and finally the other. Check the three playback roles in **Report** after each transition.
- Try a fixed Discord output. SoundFlip must leave the app preference alone. Change the Windows communications default manually while staying on the same device and verify it is left alone until the next transition. Turn **Include calls** off, restore a dedicated communications device and repeat the power cycle.

## Devices, automatic switching and release checks

- Add a headset and change detection with automatic switching on and off. Adding or changing detection should preserve the current state. Replacing an output or removing a headset should pause switching. Check each headset lock and the shared speaker lock with speakers offline at launch.
- Test G522, G935 and G933 matching. G935/G933s, G933s/G935 and G933s use `046d:0a87`. G933 uses `046d:0a5b`. Reject duplicate receiver IDs. With a renamed headset and an unused supported receiver, cancel the detection prompt and verify the list stays unchanged.
- Power on A, power on B, power off B, then power off A. Expect A, B, A, speakers. The first saved headset wins a same-scan tie. A single off reading or a missing receiver with an active output must not force speakers.
- Test upgrades in a separate Windows profile. Verify saved locks, manual detection choices, previous settings files and the startup entry survive. Test both switching directions after closing the window with **X**. Use **Exit** from the tray and relaunch.
- Verify the pinned HeadsetControl release, SHA-256, license and source archive. Keep the SoundFlip MIT notice in [LICENSE](LICENSE). For a fork, review the name, support address, donation destination, settings directory and startup entry.

Use **Contact** for bugs and feature ideas. Include your Windows version, audio devices and steps to reproduce. Remove private details and device identifiers from reports.

## Share links

- Confirm **Share app** copies only https://github.com/NajsCZ/SoundFlip. Check how it handles a busy clipboard. **Star** should open this URL in a browser and leave the choice to the visitor. Check keyboard navigation and verify neither action alters audio settings.

## Speech and playback checks on Windows

- At a fixed mic gain, compare normal voices with typing, mouse clicks, fans and desk taps. Evaluate false starts as well as missed soft words. Check the two inputs separately. The detector must clear its state on mute, input reset or a long packet gap. Its output only affects per-app attenuation.

- Check both default and upgraded settings with the slider Off. It should leave the Windows volume mixer untouched.
- Mirror MAIN to GUEST with two microphones. Try 30% with different starting app volumes. Test each voice, both voices together, pauses, silence, background noise and mute. Listen for attenuation applied twice to the mirror. Confirm that local speech remains at its original gain.
- Adjust one app manually during speech. Verify that SoundFlip leaves this change in place after the conversation. Test pausing playback, new apps, disconnecting either headset, turning the slider off and using tray Exit. Check the Windows mixer after each test.
- With a simulated microphone stall, confirm the Report identifies the affected input and longest delay without flagging the first data packet as an interruption.
- Open Report with history from an earlier version. Try the timestamp marker, preview, export, clipboard, and an unwritable destination. Playback should continue throughout.

## Binary compatibility

Use the Windows .NET Framework 4.8 or 4.8.1 compiler or its matching reference assemblies. Cross-building against a host runtime can change which assembly owns a framework type. Early development builds referenced the generic queue in mscorlib. Windows could not resolve it when creating the main window.

`RunChecks.cmd` checks the rebuilt binary. Before release, also run `CompatibilityTests.exe "path-to-extracted-release\SoundFlip.exe"` on Windows with the exact packaged executable. This resolves its type and member references and window fields, checks incompatible string overloads, then exercises the history and preview with 600 entries. An earlier build referenced a parameterless String.TrimEnd overload unavailable in Windows .NET Framework. Use only a trusted build. Follow up with the interactive checks below.

## Manual startup checks

Use a Windows test profile. Check a normal launch, a repeated launch with the window hidden, a launch while an older copy is open and a sign-in launch with `/tray`. A regular launch should show Home before device discovery. Verify that delayed enumeration still permits a responsive window. Check that the first process handles repeated launches and that the second does not alter settings or switch audio. In a separate extracted test copy, omit the helper and verify an explicit error and a new startup entry. Test the read-only **Check-startup.cmd** with and without a log.
