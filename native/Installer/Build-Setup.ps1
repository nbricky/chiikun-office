param([Parameter(Mandatory=$true)][string]$TestedNativeExe,[Parameter(Mandatory=$true)][string]$ExpectedSha256)
$ErrorActionPreference = 'Stop'
$exe=(Resolve-Path $TestedNativeExe).Path
$hash=(Get-FileHash -Algorithm SHA256 $exe).Hash
if ($hash -ne $ExpectedSha256) { throw 'EXE does not match the native test record' }
if ((Get-Item $exe).Name -ne 'CHiiKUN.Office.exe') { throw 'Use only actual native publish executable' }
if (-not (Get-Command makensis -ErrorAction SilentlyContinue)) { throw 'Install NSIS build tool on the build machine; user does not need NSIS' }
$out=Join-Path $PSScriptRoot '..\artifacts\CHiiKUN_Office_Native_RC2_x64_Setup.exe'
& makensis "/DNATIVE_EXE=$exe" "/DSETUP_OUT=$out" (Join-Path $PSScriptRoot Setup.nsi)
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $out)) { throw 'Setup build failed' }
Get-FileHash -Algorithm SHA256 $out
