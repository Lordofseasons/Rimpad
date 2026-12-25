<img src="assets/Rimpad.png" width="72" alt="Rimpad icon">

# Rimpad

Hold a key to turn your Windows Precision Touchpad into a control panel. Slide along an edge to adjust volume, brightness or playback. Tap the top strip to run shortcuts, or draw a gesture in the middle.

**Windows 11 x64 | Preview 0.8.0-preview.2 | .NET 10 Desktop included**

<p align="center">
  <img src="docs/images/volume.png" width="232" alt="Windows-style volume control at 62">
  <img src="docs/images/brightness.png" width="232" alt="Light theme brightness control at 100">
</p>

## See the controls

<img src="docs/images/rimpad-demo.gif" width="840" alt="Simulated gestures for volume, brightness, playback and top-row shortcuts">

This 12-second simulation uses the Rimpad touchpad map and overlay with a Copilot key mapped to Right Control.

## Run Rimpad

1. Quit the previous version from the tray and uninstall it from Installed apps. Your settings are retained. If using a portable version with startup enabled, turn off startup there first. Run **Rimpad-0.8.0-preview.2-win-x64-Setup.exe** from the preview package. This unsigned installer can trigger SmartScreen or antivirus warnings. Keep protections enabled. Verify the source and checksum before proceeding.
2. Install for your own account, then open **Rimpad** from Start. Manual launches open Settings paused. On the tested keyboard, Windows maps the Copilot key to **Right Control**. If your keyboard differs, choose an available activation key in **General**.
3. Select **Apply**, slide one finger and lift it, then select **Enable**.
4. Hold your activation key **before** touching the pad. Lift your finger to finish a gesture. Release the key to regain pointer control.

### Start enabled in the system tray

While paused, slide one finger on your pad and lift it. Open **General**, select **Start with Windows in the tray and enable gestures**, then **Apply**. Windows sign-in starts Rimpad without opening Settings. A fresh normal touch and lift clears the contact guard. Double-click the tray icon to reopen Settings. An emergency stop, failed safety check or different pad can leave Rimpad paused. Check Diagnostics and enable manually after resolving the issue.

> [!IMPORTANT]
> During activation, Rimpad suppresses physical mouse movement, clicks and scrolling, including external mice. There is no hold timeout. **Esc** or **Ctrl+Alt+F11** pauses Rimpad by default. Test the emergency shortcut first. Some native Windows gestures can still trigger.

## Default controls

| Touchpad area | Gesture | Result |
| --- | --- | --- |
| Left edge | Slide up or down | Adjust built-in display brightness |
| Right edge | Slide up or down | Adjust system volume |
| Bottom edge | Slide left or right | Seek backward or forward in a supported player |
| Top strip | Tap, or slide and lift inside the strip | Notes, Screenshot, Desktop, Play/Pause or Mute |
| Center | Draw a clockwise circle | Task View |
| Center | Draw a check mark | Screenshot |

<p align="center"><img src="docs/images/buttons.png" width="292" alt="Top-row shortcuts with Screenshot selected"></p>

Desktop, Task View and custom keyboard shortcuts wait for key release. A single center drawing is limited to eight seconds. You can make several gestures in one hold.

## Customize your pad

Pause before editing. On **Pad**, adjust edge width, sensitivity and the five buttons. On **Gestures**, add a name, record at least three examples and assign an action. Use **Try them** to check recognition without executing commands. Select **Apply** to save.

<img src="docs/images/pad.png" width="760" alt="Rimpad settings showing the live touchpad map, five zones and button assignments">

<details>
<summary>Preview the gesture editor</summary>

<img src="docs/images/gestures.png" width="760" alt="Practice panel, new gesture form and built-in gesture list">

</details>

Closing settings leaves Rimpad in the system tray. Use **Pause**, **Settings** or **Quit** there. Optional sign-in starts in the tray with gestures enabled when safety checks pass. To uninstall, quit from the tray and use **Settings > Apps > Installed apps > Rimpad > Uninstall**. This preserves settings and training examples. Uninstall before installing a newer preview.

## Compatibility and privacy

- Rimpad uses Windows Raw Input, low-level keyboard and mouse hooks, Core Audio, WMI and Windows media sessions. Hardware and player support vary. Desktop shortcuts may fail over elevated apps.
- Settings and normalized training examples are saved in `%AppData%\Rimpad\settings.json`. Backups can include file paths. Diagnostic touch samples are optional and stay in memory.
- Rimpad does not log typed text or send telemetry. Only assign apps and files you trust.
- For a bug report, include your Windows version, touchpad model, steps to reproduce and expected result. Remove personal paths and unrelated content from screenshots.

## Development

Read the [quality report](docs/QA.md) for measurements and outstanding hardware checks. See [Build and test](docs/BUILD.md) for prerequisites and verification. The project uses C# and WPF with a small C++/WinRT helper. The installer bundles an app-local .NET 10 Desktop runtime. See [installation checks](docs/INSTALL.md).

| Folder | Purpose |
| --- | --- |
| `src/Rimpad.Core` | Contact state, gesture matching, calibration and settings |
| `src/Rimpad.Windows` | Touchpad input, hooks and system actions |
| `src/Rimpad.App` | Settings, gesture editor, overlay and tray |
| `src/Rimpad.Diagnostics` | Application entry point, device diagnostics and pad preview |
| `tests` | Local regression tests |

## License

[All rights reserved](LICENSE) for Rimpad. No open-source license is granted. The [Microsoft .NET license notice](docs/DotNet-MIT.txt) applies to the bundled .NET components.
