# Repeated animation benchmark: median UI-thread frame time for open / fold / theme change.
param([int]$Runs = 2)
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path ([IO.Path]::GetTempPath()) 'dailybolt-perf'
$env:DAILYBOLT_PERF = '1'
try {
    for ($i = 0; $i -lt $Runs; $i++) {
        Remove-Item -Recurse -Force $out -ErrorAction SilentlyContinue
        $p = Start-Process (Join-Path $root 'dist\Dailybolt.exe') -ArgumentList "--data `"$out\data`" --selftest `"$out`"" -PassThru
        [void]$p.WaitForExit(120000)
        Get-Content (Join-Path $out 'results.txt') | Select-String 'median'
    }
} finally { $env:DAILYBOLT_PERF = '' }
