param([switch]$Publish)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if ($env:OS -ne 'Windows_NT') { throw 'Use a real Windows 10/11 x64 build machine for WPF and WinRT PDF.' }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install a supported patched .NET 10 SDK and Windows desktop/Windows SDK targeting packs first on the build machine.' }
function Run-Dotnet { & dotnet @args; if ($LASTEXITCODE -ne 0) { throw "dotnet failed: $args" } }
$fixtures = Join-Path $PSScriptRoot 'verification'
$out = Join-Path $PSScriptRoot 'verification\native-results'
Run-Dotnet --info
Run-Dotnet run --project Tests/CHiiKUN.Office.Tests.csproj --configuration Release -- $fixtures $out
Run-Dotnet build App/CHiiKUN.Office.csproj --configuration Release -r win-x64
if ($Publish) {
  $publish = Join-Path $PSScriptRoot 'artifacts\win-x64'
  Run-Dotnet publish App/CHiiKUN.Office.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -o $publish
  $exe = Join-Path $publish 'CHiiKUN.Office.exe'
  if (-not (Test-Path $exe)) { throw 'No actual native executable generated' }
  $extra = Get-ChildItem $publish -File | Where-Object { $_.Name -ne 'CHiiKUN.Office.exe' }
  if ($extra) { throw ('Single-file acceptance failed: ' + ($extra.Name -join ', ')) }
  Get-FileHash -Algorithm SHA256 $exe
  Write-Host 'Native build only, NOT production ready. Complete manual GUI, offline and compatibility tests before installing or release.'
}
