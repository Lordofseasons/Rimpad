# Rimpad 0.8.0-preview.1 for Windows 11 x64

## Release notes

The installer adds a Start menu shortcut, per-user removal and a private .NET 10 Desktop runtime. No system-wide runtime install is needed. The startup checkbox now follows the current launcher's Windows startup entry. The gesture engine and key bindings are unchanged from 0.7A.

This release uses an offline, app-local runtime bundle in place of an SDK publish. It includes .NET 10.0.16 on the tested build and uses Windows .NET Framework for setup and the launcher. The bundled runtime must be updated by rebuilding and reinstalling Rimpad. Setup requires Windows Script Host shortcut support and approximately 200 MB of free space. No automatic updates or code signature are included. Windows may show security warnings. Do not disable security protections.

## Verify the download

Run in the folder containing the installer and its matching SHA256SUMS.txt.

```powershell
$actual = (Get-FileHash .\Rimpad-0.8.0-preview.1-win-x64-Setup.exe -Algorithm SHA256).Hash
$expected = ((Get-Content .\SHA256SUMS.txt -Raw) -split '\s+')[0]
if ($actual -ne $expected) { throw 'Checksum mismatch. Do not run the installer.' }
```

## Verification record

- The tester confirmed 0.7A on the original laptop before packaging began.
- 253 automated checks passed on the preview build. The hotkey registration probes are separate and were denied in the restricted test environment.
- The setup verification extracted the package into a temporary path containing spaces, created a local shortcut and verified its target, refused a duplicate install, ran the launcher's tests with a private host and removed the temporary installation. A separate removal executable verified self-removal and retention of an unrelated marker.
- The registry was inaccessible. The isolated run skips Windows Installed apps registration and real startup writes. The GitHub workflow and a clean Windows account remain untested.

## Desktop acceptance checklist

1. In the previous portable build, disable sign-in startup if enabled, apply and quit from the tray. Keep the previous EXE until verification is complete.
2. Use a standard Windows account. Run setup and open Rimpad from Start. Check that it starts paused and appears under Installed apps. Launch again and confirm there is only one tray icon.
3. Verify Esc and Ctrl+Alt+F11 independently, re-enabling between checks. Verify normal pointer recovery after releasing Copilot. Check volume, brightness and shortcuts.
4. Enable sign-in startup, apply, then sign out and back in after saving work. Confirm one paused instance.
5. With startup still enabled, quit from the tray. Uninstall via Installed apps. Verify the app, Start shortcut and startup entry are gone. The settings folder in %AppData% remains. An in-use removal helper may remain as a temporary file in %TEMP%.
6. Reinstall and confirm settings are preserved, startup is off and the app is paused.

The install folder is %LocalAppData%\Programs\Rimpad. Setup refuses to overwrite an existing directory. Move any retained personal files before reinstalling. Keep this build in preview until the desktop checklist is complete.