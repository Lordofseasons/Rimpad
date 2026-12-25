$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -Type Directory -Force outputs,work | Out-Null
$base="$env:ProgramFiles\dotnet\shared"
$core=Get-ChildItem "$base\Microsoft.NETCore.App\10.0.*" -Directory | Where-Object {Test-Path "$base\Microsoft.WindowsDesktop.App\$($_.Name)"} | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
if(!$core){throw "Install .NET 10 Desktop x64"}
$desktop="$base\Microsoft.WindowsDesktop.App\$($core.Name)"
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.dll","$PSHOME\Microsoft.CodeAnalysis.CSharp.dll"
$refs=@{}
foreach($d in @($core.FullName,$desktop)){
 foreach($a in Get-ChildItem $d -Filter *.dll){
  try { [Reflection.AssemblyName]::GetAssemblyName($a.FullName) | Out-Null } catch { continue }
  $refs[$a.Name]=[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($a.FullName)
 }
}
# The PowerShell dotnet tool can split Windows files and common assemblies.
function Resolve-RimpadReference([string]$Name) {
 $locations = @($PSHOME)
 if ((Split-Path $PSHOME -Leaf) -eq 'win') {
  $locations += Split-Path $PSHOME -Parent
 }
 # Check the installed desktop PowerShell and .NET 10 SDK, if available.
 $locations += "$env:ProgramFiles\PowerShell\7"
 foreach($root in @($env:DOTNET_ROOT, "$env:ProgramFiles\dotnet") | Where-Object { $_ } | Select-Object -Unique) {
  $locations += @(Get-ChildItem "$root\sdk\10.0.*" -Directory -ErrorAction SilentlyContinue |
   Sort-Object Name -Descending | ForEach-Object FullName)
 }
 foreach($location in $locations) {
  $file = Join-Path $location $Name
  if (!(Test-Path -LiteralPath $file -PathType Leaf)) { continue }
  $identity = [Reflection.AssemblyName]::GetAssemblyName($file)
  if ($identity.Name -eq [IO.Path]::GetFileNameWithoutExtension($Name) -and $identity.Version.Major -eq 10) {
   return $file
  }
 }
 throw "Missing .NET 10 assembly $Name. Checked $($locations -join ', ')"
}
foreach($name in 'System.Management.dll','System.CodeDom.dll'){
 $file = Resolve-RimpadReference $name
 Write-Host "Using $file"
 Copy-Item -LiteralPath $file -Destination work -Force
 $refs[$name]=[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$PSScriptRoot\work\$name")
}
