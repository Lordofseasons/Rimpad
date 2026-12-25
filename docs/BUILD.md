# Build and test

This preview uses an offline Windows build script. Run it from the repository root in a Windows desktop session. The script uses the Roslyn assemblies bundled with PowerShell.

## Tested toolchain

- Windows 11 x64 and .NET 10 Desktop Runtime x64
- PowerShell 7.6.11 x64 with .NET 10 versions of System.Management and System.CodeDom
- Visual Studio 2022 Community with Desktop development with C++, MSVC x64 and Windows SDK 10.0.26100.0
- Windows .NET Framework v4 compiler for the launcher

The native build script references the default VS 2022 Community location. Adjust the vcvars64.bat path in native.cmd for another edition. Keep the SDK version aligned with the installed Windows SDK. Shells bundling .NET 11 assemblies can cause compiler error CS1705.

## Commands

From PowerShell in the repository root, run

```powershell
& "$env:ProgramFiles\PowerShell\7\pwsh.exe" -NoProfile -File .\build.ps1
```

The script creates `work` and `outputs`, compiles the native helper and WPF application, packages the launcher and runs the console tests. The resulting executable is `outputs\Rimpad-6C.exe`. To rerun just the tests or verify the packaged executable, use

```powershell
dotnet .\work\RimpadProbe.dll --test
$test = Start-Process .\outputs\Rimpad-6C.exe -ArgumentList '--test' -Wait -PassThru
$test.ExitCode
```

A successful packaged test exits with code 0. The launcher extracts dependencies into a per-run temporary directory and uses the installed Desktop Runtime. To check a downloaded release asset, compare the output of `Get-FileHash .\Rimpad-6C.exe -Algorithm SHA256` with SHA256SUMS.txt from the same release. A local rebuild may have different bytes.

## Verification scope

The 0.6C source snapshot passed 250 automated checks on the development machine. Some HID fixtures depend on a matching device descriptor. Read-only device probes and emergency key registration can report unavailable or access denied independently of test results. Automated checks do not establish compatibility with every touchpad.

Before relying on a new device, verify pointer recovery on release, Esc and the emergency shortcut. Check brightness, volume, media, gestures, tray behavior, restart and monitor scaling. Use low volume and save work first. Avoid publishing test logs or diagnostic captures with personal details.
