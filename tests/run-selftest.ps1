# Launches dist\Dailybolt.exe in self-test mode against a throwaway data folder.
# It drives the real windows through every feature and saves screenshots to the output folder.
param([string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'dailybolt-selftest'))
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\Dailybolt.exe'
$data = Join-Path $Out 'data'
Remove-Item -Recurse -Force $Out -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $Out | Out-Null

$p = Start-Process $exe -ArgumentList "--data `"$data`" --selftest `"$Out`"" -PassThru
if (-not $p.WaitForExit(120000)) { $p.Kill(); throw 'Self-test timed out' }
Get-Content (Join-Path $Out 'results.txt')
$log = Join-Path $data 'error.log'
if (Test-Path $log) { Write-Host '--- error.log ---' -ForegroundColor Yellow; Get-Content $log }
Write-Host "Screenshots: $Out"
exit $p.ExitCode
