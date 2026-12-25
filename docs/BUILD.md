# Build and test

This preview uses an offline Windows build script. Run it from the repository root in a Windows desktop session. The script uses the Roslyn assemblies bundled with PowerShell.

## Tested toolchain

- Windows 11 x64 and .NET 10 Desktop Runtime x64
- PowerShell 7.6.11 x64 with .NET 10 versions of System.Management and System.CodeDom
- Visual Studio 2022 Community with Desktop development with C++, MSVC x64 and Windows SDK 10.0.26100.0
- Windows .NET Framework v4 compiler for the launcher

The build locates MSVC through vswhere. Use PowerShell 7.6 with .NET 10 assemblies. Run these commands in separate processes from the repository root.

```powershell
& "$env:ProgramFiles\PowerShell\7\pwsh.exe" -NoProfile -File .\build.ps1
& "$env:ProgramFiles\PowerShell\7\pwsh.exe" -NoProfile -File .\installer\package.ps1
```

Stop if either command fails. The first compiles the native helper, managed code and launcher and runs regression checks. The second bundles the latest matching installed .NET 10 x64 runtime pair with its host and notices. It builds the uninstaller and setup, tests self-removal, verifies a temporary installation and writes SHA256SUMS.txt. Distribute the matching setup EXE and checksum from outputs. The intermediate Rimpad.exe needs the adjacent runtime directory.

To rerun installer verification without editing the production registry, use the following from a short writable path.

```powershell
$env:TEMP=$env:TMP="$PWD\work"
$test = Start-Process .\outputs\Rimpad-0.8.0-preview.1-win-x64-Setup.exe -ArgumentList '--verify' -Wait -PassThru
$test.ExitCode
```

Expect exit code 0. GitHub Actions configuration is in .github/workflows/windows.yml. The hosted workflow requires network access for build dependencies and does not publish releases. It has not run on GitHub yet.

## Performance checks

Connect one supported touchpad. Quit other Rimpad instances and leave the pad idle during the first 65 seconds. Run one command at a time.

```powershell
dotnet .\work\RimpadProbe.dll --qa
dotnet .\work\RimpadProbe.dll --qa --realtime
```

Both measure idle CPU, exercise generated input and sample WPF layout latency. The second command paces the replay over an hour. In accelerated mode each reported minute represents 60 cycles. Exit 2 indicates a missing or incompatible device configuration. Exit 3 indicates a threshold miss. See [QA](QA.md) for limitations.

## Verification scope

The 0.8.0-preview.1 source snapshot passed 253 automated checks on the development machine. Some HID fixtures depend on a matching device descriptor. Read-only device probes and emergency key registration can report unavailable or access denied independently of test results. Automated checks do not establish compatibility with every touchpad.

Before relying on a new device, verify pointer recovery on release, Esc and the emergency shortcut. Check brightness, volume, media, gestures, tray behavior, restart and monitor scaling. Use low volume and save work first. Avoid publishing test logs or diagnostic captures with personal details.
