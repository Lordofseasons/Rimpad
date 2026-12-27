<p align="center"><img src="assets/Rimpad.png" width="80" alt="Rimpad logo"></p>

# Rimpad

Hold a key and slide along your touchpad to change volume, adjust brightness or skip through a video. Tap the top strip for shortcuts, or draw a gesture in the center. Release the key to use your pointer again.

**[Download Preview 7 for Windows 11 x64](https://github.com/Lordofseasons/Rimpad/releases/tag/v0.8.0-preview.7)** · [Installation](#install-and-try-it) · [Controls](#default-controls) · [Report a problem](https://github.com/Lordofseasons/Rimpad/issues)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/pad.png">
  <source media="(prefers-color-scheme: light)" srcset="docs/images/pad-light.png">
  <img src="docs/images/pad.png" width="100%" alt="Rimpad Touchpad page with five shortcuts, brightness and volume edges, a seek strip and a check mark drawn in the center">
</picture>

*Preview 7 showing a sample gesture. The live trace clears after a short pause. [Dark view](docs/images/pad.png) · [Light view](docs/images/pad-light.png)*

## Install and try it

You need Windows 11 x64 and a compatible Windows Precision Touchpad. The per-user installer includes .NET 10 Desktop.

1. **Upgrading?** Quit Rimpad from the tray and uninstall the old version in **Settings → Apps → Installed apps**. Your settings and gesture examples are retained. Disable startup in any portable copy before switching.
2. Download **Rimpad-0.8.0-preview.7-win-x64-Setup.exe** and **SHA256SUMS.txt** from [release assets](https://github.com/Lordofseasons/Rimpad/releases/tag/v0.8.0-preview.7). The installer is unsigned. [Check the checksum](docs/INSTALL.md#verify-the-download) and keep Windows security protections enabled.
3. Run Setup and open Rimpad from Start. Manual launches start paused. Pick an activation key in **Settings** and select **Apply**. For Copilot, set the Windows Copilot key action to **Right control**.
4. Slide one finger on the touchpad and lift it. Turn on the switch in the top right.
5. Hold the activation key **before** touching the pad. Slide up the right edge to raise the volume, lift your finger, then release the key.

> [!IMPORTANT]
> While you hold the key, Rimpad blocks physical mouse movement, clicks and scrolling, including external mice. There is no hold timeout. Release the key to restore pointer control. **Esc** pauses for the session. **Ctrl+Alt+F11** is the default emergency stop and requires manual reactivation. Test both. Some Windows gestures can still trigger.

## Default controls

| Area | Gesture | Action |
| --- | --- | --- |
| Left edge | Slide up or down | Built-in display brightness |
| Right edge | Slide up or down | System volume |
| Bottom edge | Slide left or right | Seek backward or forward in a supported player |
| Top strip | Tap a shortcut | Notes, Screenshot, Desktop, Play/Pause or Mute |
| Center | Draw a clockwise circle | Task View |
| Center | Draw a check mark | Screenshot |

<p align="center">
  <img src="docs/images/volume.png" width="232" alt="Volume popup at 62 percent">
  <img src="docs/images/brightness.png" width="232" alt="Brightness popup at 100 percent">
</p>

Desktop, Task View and keyboard shortcuts wait for key release. Each center drawing has an eight-second limit. You can make several gestures in one hold.

## Customize your touchpad

Select a zone on **Touchpad** to inspect it. Pause to edit, then choose **Apply** and turn Rimpad back on.

- **Touchpad** controls the shared edge width, enabled zones and sensitivity.
- **Shortcuts** assigns the five top buttons. Selecting a button on the map opens its settings without running the action.
- **Gestures** lets you name a gesture, record at least three examples and assign an action. Select **Try them** to practice without running commands.

<details>
<summary>View the gesture editor</summary>

<img src="docs/images/gestures.png" width="100%" alt="Gesture practice, recording and action assignment in Preview 7">

</details>

## Start enabled in the tray

While paused, slide one finger and lift it. In **Settings**, select **Start with Windows in the tray and enable gestures** and click **Apply**. Turn Rimpad on once. After reinstalling, check this option again.

At sign-in, Rimpad starts in the tray and checks that the saved touchpad is connected. Opening Settings during startup no longer cancels activation. Double-click the tray icon to reopen the window. Closing it keeps Rimpad running. Choose **Quit** in the tray menu to exit.

If Rimpad stays paused, open **Diagnostics** and check the last session event and stop reason. A different touchpad, an emergency stop or a failed safety check can require manual activation. After a low-confidence touch, release the key, lift all fingers and make one normal slide and lift before trying again.

## Privacy and compatibility

- Settings and trained gestures stay in `%AppData%\Rimpad\settings.json`. Backups can include file paths. Optional diagnostic touch samples stay in memory.
- Rimpad uses Windows Raw Input and keyboard and mouse hooks. It does not log typed text or send telemetry. Only assign files and apps you trust.
- Brightness and seeking depend on hardware and media player support. Desktop shortcuts may fail over elevated apps.
- When reporting a problem, include the Windows version, touchpad model and steps to reproduce. Remove personal paths and unrelated content from screenshots.

## Development

Rimpad uses C# and WPF with a C++/WinRT helper. See [Build and test](docs/BUILD.md), [installer verification](docs/INSTALL.md) and [test coverage](docs/QA.md).

## License

[All rights reserved](LICENSE). No open-source license is granted. The [Microsoft .NET license notice](docs/DotNet-MIT.txt) applies to the bundled .NET components.
