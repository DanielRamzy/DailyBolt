# Compiles and runs the core unit tests with the C# compiler that ships with Windows.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = Join-Path $root 'build'
New-Item -ItemType Directory -Force $out | Out-Null

$sources = @(Get-ChildItem (Join-Path $root 'src\Core') -Filter *.cs | ForEach-Object { $_.FullName })
$sources += Join-Path $PSScriptRoot 'CoreTests.cs'
$exe = Join-Path $out 'CoreTests.exe'

& $csc -nologo -optimize+ -warn:4 -target:exe "-out:$exe" $sources
if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }

& $exe
exit $LASTEXITCODE
