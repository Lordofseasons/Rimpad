# Rimpad 0.8.0-preview.12 for Windows 11 x64

## Release notes

Preview 12 supports physical Right Ctrl and the dedicated key mapped to Right Control in Windows. Both work without a picker. The app ignores earlier key preferences and keeps custom gestures. Uninstall the older build first. Open Settings, slide and lift once, select Start with Windows, apply and turn on the switch. Wait for Enabled before signing out.

This release uses an offline, app-local runtime bundle in place of an SDK publish. It includes .NET 10.0.16 on the tested build and uses Windows .NET Framework for setup and the launcher. The bundled runtime must be updated by rebuilding and reinstalling Rimpad. Setup requires Windows Script Host shortcut support and approximately 200 MB of free space. No automatic updates or code signature are included. Windows may show security warnings. Do not disable security protections.

## Verify the download

Run in the folder containing the installer and its matching SHA256SUMS.txt.

```powershell
$actual = (Get-FileHash .\Rimpad-0.8.0-preview.12-win-x64-Setup.exe -Algorithm SHA256).Hash
$expected = ((Get-Content .\SHA256SUMS.txt -Raw) -split '\s+')[0]
if ($actual -ne $expected) { throw 'Checksum mismatch. Do not run the installer.' }
```

## Verification record

- The tester confirmed 0.7A on the original laptop before packaging began.
- 725 automated checks passed on the preview build. The hotkey registration probes are separate and were denied in the restricted test environment.
- The setup verification extracted the package into a temporary path containing spaces, created a local shortcut and verified its target, refused a duplicate install, ran the launcher's tests with a private host and removed the temporary installation. A separate removal executable verified self-removal and retention of an unrelated marker.
- The isolated run skipped Windows Installed apps registration and real startup writes. Preview 2 initially started correctly but later remained paused at sign-in. Test Preview 12 after an ordinary Esc pause and separately after an emergency stop. Only the emergency stop should require manual activation at next sign-in. Testing on a clean Windows account remains open.

## Desktop acceptance checklist

1. In the previous portable build, disable sign-in startup if enabled, apply and quit from the tray. Keep the previous EXE until verification is complete.
2. Use a standard Windows account. Run setup and open Rimpad from Start. Check that it starts paused and appears under Installed apps. Launch again and confirm there is only one tray icon.
3. Verify Esc and Ctrl+Alt+F11 independently, re-enabling between checks. Verify normal pointer recovery after releasing each key separately. Check that Left Ctrl, Alt, the Windows key and function keys alone never start gestures. Verify Right Ctrl+C still copies. Check volume, brightness and shortcuts.
4. While paused, slide and lift a finger, select Start with Windows under Settings and apply. Save work, then sign out and back in. Confirm a single tray icon, no Settings popup and an Enabled tooltip. Move a finger and lift it before the first gesture. Test volume, then open Settings from the tray. Confirm the larger Rimpad icon in Task Manager and test emergency pause followed by manual Enable.
5. With startup still enabled, quit from the tray. Uninstall via Installed apps. Verify the app, Start shortcut and startup entry are gone. The settings folder in %AppData% remains. An in-use removal helper may remain as a temporary file in %TEMP%.
6. Reinstall and confirm settings are preserved, startup is off and the app is paused on manual launch.

The install folder is %LocalAppData%\Programs\Rimpad. Setup refuses to overwrite an existing directory. Move any retained personal files before reinstalling. Keep this build in preview until the desktop checklist is complete.
