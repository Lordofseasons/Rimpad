# Rimpad Preview 12 | Windows 11 release checks

Use the same installer throughout. Keep Preview 11 available to reinstall if necessary. Save your work before power tests. Start with volume low and no important document open. If the pointer stays frozen, release all keys and fingers, press Esc, then try Ctrl+Alt+F11. Stop testing and record any failed recovery.

## Setup

1. Note one existing shortcut, one custom gesture if present, and the edge width. Quit Rimpad from the tray. Uninstall Preview 11 from Windows Settings > Apps > Installed apps. Leave the settings folder intact.
2. Install Preview 12 and open it from Start. Confirm the saved choices above. Setup removes the sign-in entry during uninstall, so re-enable it in Settings.
3. Slide one finger and lift, check **Start with Windows in the tray and enable gestures**, click **Apply** and enable Rimpad.
4. In **Diagnostics**, click **Start 48 h check** once. Close the window to the tray. Use **Open reports** to find the local CSV later. A fresh check creates a new file. Do not restart the check on each boot.

## First hour

| Test | Pass condition | Result |
| --- | --- | --- |
| Upgrade | Saved shortcuts, gestures and edge width match. Startup can be enabled again. | Pending |
| Esc | While holding Right Ctrl, begin a center stroke and press Esc before lifting. Pointer returns, stroke does not run, app shows Paused. | Pending |
| Emergency | Re-enable. Repeat with Ctrl+Alt+F11 during a fresh stroke. Check pointer and scrolling. Confirm the app stays paused after unlock. | Pending |
| Mapped key | Repeat both stops with the mapped key if available. Check that no menu opens and normal shortcuts work afterward. | Pending |
| Lock | Re-enable, use a gesture, then press Win+L and unlock. Wait up to 30 seconds. A new hold works, no action from the old hold runs. | Pending |
| Sleep | With controls enabled, sleep and wake. Unlock if prompted. Confirm a new hold works without opening Settings. | Pending |
| Pause | Manually pause, lock and unlock, then sleep and wake. Both times it stays paused. Reconnect via Diagnostics if disconnected, slide and lift, and enable again. | Pending |

## Five separate Windows restarts

Use **Restart**, sign in and wait up to 30 seconds without holding keys. Keep Settings closed. Check for one tray icon, no popup, an Enabled tooltip and a working volume gesture. Lift before releasing. Do not count an app relaunch or sign-out as a restart. Note any manual intervention as a failure.

| Restart | One icon, no popup | Enabled by itself | Gesture works |
| --- | --- | --- | --- |
| 1 | | | |
| 2 | | | |
| 3 | | | |
| 4 | | | |
| 5 | | | |

## Overnight test

After restart five, leave the same Rimpad process running for at least 24 hours. Use the laptop normally, including some volume, brightness, media, shortcut and drawing actions. Mark sleep periods separately. If the five restarts took more than a day, start a fresh check for this part and keep both files. A 48-hour recording window does not prove 48 hours of continuous use.

- Check **Diagnostics > Open reports**. The report stays local. Review before sharing because timestamps show activity patterns.
- Look for unexpected process changes, pauses, missing samples during active use, rising private memory or a rising handle count. CPU is normalized to the whole machine. Measure idle over a minute without touching the pad. The goal is under 1%.
- The CSV tracks the main app process. It excludes the waiting launcher and cannot prove physical pointer recovery or distinguish every restart from a sign-in. Match the sign-in rows and system uptime to the five manual observations.
- Keep the build in preview if it loses input, runs a cancelled action, resumes after a pause, crashes, or fails startup. Record the approximate time and Diagnostics status.
- Repeat the install, shortcuts, lock and gesture checks on a second Windows 11 x64 Precision Touchpad laptop. Try physical Right Ctrl on a keyboard without a mapped key.

## Signing

This installer is unsigned. No signing credential is included. If signing is added, sign the binaries before packaging and the installer afterward. Verify the signed installer, repeat installation checks and regenerate the published checksum.
