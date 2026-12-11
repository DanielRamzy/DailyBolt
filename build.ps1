# Builds Dailybolt with the .NET Framework toolchain that ships inside Windows 10/11.
# Output: dist\Dailybolt.exe (a single file, no installer, no runtime download).
param([switch]$SkipTests)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$msbuild = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe'

if (-not $SkipTests) {
    Write-Host '== Core unit tests ==' -ForegroundColor Cyan
    & (Join-Path $root 'tests\run-tests.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed' }
}

Write-Host '== Building Dailybolt ==' -ForegroundColor Cyan
# MSB3644/MSB3270 only say no targeting pack is installed; the in-box framework is used directly.
& $msbuild (Join-Path $root 'src\Dailybolt.csproj') /nologo /v:minimal /p:Configuration=Release |
    Where-Object { $_ -notmatch 'MSB3644|MSB3270' } | ForEach-Object { Write-Host $_ }
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
Copy-Item (Join-Path $root 'build\app\Dailybolt.exe') $dist -Force
$size = (Get-Item (Join-Path $dist 'Dailybolt.exe')).Length
Write-Host ("Built dist\Dailybolt.exe ({0:N0} KB)" -f ($size / 1KB)) -ForegroundColor Green
