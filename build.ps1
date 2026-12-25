$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -Type Directory -Force outputs,work | Out-Null
$base="$env:ProgramFiles\dotnet\shared"
$core=(Get-ChildItem "$base\Microsoft.NETCore.App\10.0.*" -Directory | Sort-Object {[version]$_.Name} -Descending)[0]
$desktop="$base\Microsoft.WindowsDesktop.App\$($core.Name)"
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.dll","$PSHOME\Microsoft.CodeAnalysis.CSharp.dll"
$refs=@{}
foreach($d in @($core.FullName,$desktop)){
 foreach($a in Get-ChildItem $d -Filter *.dll){
  try { [Reflection.AssemblyName]::GetAssemblyName($a.FullName) | Out-Null } catch { continue }
  $refs[$a.Name]=[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($a.FullName)
 }
}
@("System.Management.dll","System.CodeDom.dll") | ForEach-Object {
 Copy-Item "$PSHOME\$_" work -Force
 $refs[$_]=[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$PSHOME\$_")
}
& .\native.cmd
if($LASTEXITCODE){throw "Native build failed"}
$trees=foreach($a in Get-ChildItem src,tests -Recurse -Filter *.cs){
 [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($a.FullName),$null,$a.Name)
}
$opt=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication)
$c=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('RimpadProbe',[Microsoft.CodeAnalysis.SyntaxTree[]]$trees,[Microsoft.CodeAnalysis.MetadataReference[]]$refs.Values,$opt)
$s=[IO.File]::Create("$PSScriptRoot\work\RimpadProbe.dll")
try { $r=$c.Emit($s) } finally { $s.Dispose() }
$r.Diagnostics | Where-Object Severity -ne Hidden | ForEach-Object ToString
if(!$r.Success){throw 'Compilation failed'}
'{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"10.0.0"}}}' | Set-Content work\RimpadProbe.runtimeconfig.json -Encoding utf8NoBOM
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /out:outputs\Rimpad-6C.exe /resource:docs\DotNet-MIT.txt /resource:work\System.CodeDom.dll /resource:work\System.Management.dll /resource:work\RimpadNative.dll /resource:work\RimpadProbe.dll /resource:work\RimpadProbe.runtimeconfig.json Launcher.cs
if($LASTEXITCODE){throw 'Launcher failed'}
dotnet work\RimpadProbe.dll --test
if($LASTEXITCODE){throw 'Tests failed'}






