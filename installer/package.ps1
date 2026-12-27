$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$dotnet="$env:ProgramFiles\dotnet"
$version=(Get-ChildItem "$dotnet\shared\Microsoft.NETCore.App\10.0.*" -Directory | Where-Object {Test-Path "$dotnet\shared\Microsoft.WindowsDesktop.App\$($_.Name)"} | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1).Name
if(!$version){throw "Missing Desktop runtime"}
$dir="$PWD\work\package-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory "$dir\runtime" | Out-Null
Copy-Item outputs\Rimpad.exe,LICENSE,docs\DotNet-MIT.txt $dir
Copy-Item "$dotnet\dotnet.exe","$dotnet\LICENSE.txt","$dotnet\ThirdPartyNotices.txt" "$dir\runtime"
foreach($rel in "host\fxr","shared\Microsoft.NETCore.App","shared\Microsoft.WindowsDesktop.App"){
 New-Item -ItemType Directory "$dir\runtime\$rel" -Force | Out-Null
 Copy-Item "$dotnet\$rel\$version" "$dir\runtime\$rel" -Recurse
}
$files=Get-ChildItem $dir -File -Recurse | ForEach-Object {$_.FullName.Substring($dir.Length+1)}
[IO.File]::WriteAllLines("$PWD\work\files.txt",[string[]]$files)
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

$testDir="$PWD\work\removal-test-$([guid]::NewGuid().ToString("N"))"
New-Item -ItemType Directory $testDir | Out-Null
[IO.File]::WriteAllLines("$testDir\test-only.marker",[string[]]@("Rimpad.exe","runtime.txt"))
& $csc /nologo /platform:x64 /target:exe /define:REMOVE /main:RemovalProbe /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll "/resource:$testDir\test-only.marker,files" "/out:$testDir\Uninstall.exe" installer\Setup.cs installer\RemovalTest.cs
if($LASTEXITCODE){throw "Removal fixture compilation failed"}
$env:TEMP=$env:TMP="$PWD\work"
& "$testDir\Uninstall.exe"
if($LASTEXITCODE -or !(Test-Path "$testDir\test-only.marker")){throw "Self-removal failed"}
[IO.File]::Delete("$testDir\test-only.marker")
[IO.Directory]::Delete($testDir)
Write-Output "Removal fixture passed"
$common=@('/nologo','/target:winexe','/platform:x64','/win32icon:assets\Rimpad.ico','/r:System.IO.Compression.dll','/r:Microsoft.CSharp.dll','/resource:work\files.txt,files')
& $csc @common /define:REMOVE "/out:$dir\Uninstall.exe" installer\Setup.cs
if($LASTEXITCODE){throw 'uninstaller compile failed'}
$zip="$dir.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($dir,$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
$name="Rimpad-0.8.0-preview.12-win-x64-Setup.exe"
& $csc @common "/resource:$zip,payload" "/out:outputs\$name" installer\Setup.cs
if($LASTEXITCODE){throw 'setup compile failed'}
$env:TEMP=$env:TMP="$PWD\work"
$p=Start-Process "outputs\$name" -RedirectStandardError "$PWD\work\verify-errors.txt" -ArgumentList '--verify' -Wait -PassThru -WindowStyle Hidden
if($p.ExitCode){throw "Installer verification failed $($p.ExitCode)"}
Write-Output "Setup verified with private runtime $version"
$hash=(Get-FileHash "outputs\$name").Hash
[IO.File]::WriteAllText("$PWD\outputs\SHA256SUMS.txt","$hash  $name")
