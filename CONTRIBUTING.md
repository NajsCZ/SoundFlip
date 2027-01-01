# Working on SoundFlip

Small changes are welcome. Work on a copy or create a branch, keep the change focused, and include a test or a short description of how you checked it.

## Where to start

| File | Responsibility |
| --- | --- |
| SoundFlip.cs | Window, tray menu, startup, selection menus and polling |
| Tray.cs | Hiding the main window and handling explicit exit requests |
| Audio.cs | Windows playback endpoints, saved selections, locks and switching logic |
| Detection.cs | Receiver discovery and read-only HeadsetControl calls |
| Design.cs | Layout, palettes, icons and control drawing |
| Support.cs | PayPal links and contact dialog |
| Tests.cs and DetectionTests.cs | Tray behavior, simulated device changes, persistence, icon and link checks |
| Preview.cs | UI preview using example devices |

For a first edit, change the Cyan or Pink color in Design.cs and run RunChecks.cmd. Compare Preview.png at normal size. To change the switching behavior, start in Router.Evaluate in Audio.cs. Add a test with simulated outputs before testing on a physical PC.

## Before sharing a change

- Run RunChecks.cmd and note your Windows version, headset model and connection type.
- Test both connection directions, then launch with the locked speakers powered off and turn them on later.
- Check temporary receiver failures, pause and restart. Test at low speaker volume.
- Click **X** while automatic switching is enabled. Check both switching directions with the window hidden. Reopen it from the tray, minimize it, then use **Exit** from the tray menu and confirm you can launch SoundFlip again.
- Keep the helper checksum check in place. If updating the helper, verify its release, output format, checksum, license and source archive.
- Remove any personal device IDs or private details from reports. You can send bug reports and feature ideas via Contact. Please open a pull request for code changes.

If you distribute a fork, review the name, support email, donation destination, settings directory and startup entry so users know which build they are using. The MIT license terms are in LICENSE.
