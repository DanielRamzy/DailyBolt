# Measures real-world startup time and memory of dist\Dailybolt.exe in normal mode.
param([int]$Runs = 5, [string]$Exe = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist\Dailybolt.exe'))
$ErrorActionPreference = 'Stop'
$exe = $Exe
$data = Join-Path ([IO.Path]::GetTempPath()) 'dailybolt-measure'
Remove-Item -Recurse -Force $data -ErrorAction SilentlyContinue

Add-Type @'
using System; using System.Runtime.InteropServices;
public static class W {
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
  public static bool HasVisibleWindow(uint pid) {
    bool found = false;
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) { found = true; return false; } return true; }, IntPtr.Zero);
    return found;
  }
}
'@

$times = @()
for ($i = 0; $i -lt $Runs; $i++) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process $exe -ArgumentList "--data `"$data`"" -PassThru
    while (-not [W]::HasVisibleWindow([uint32]$p.Id)) { Start-Sleep -Milliseconds 5; if ($sw.ElapsedMilliseconds -gt 10000) { break } }
    $times += $sw.ElapsedMilliseconds
    if ($i -lt $Runs - 1) { Stop-Process -Id $p.Id -Force; Start-Sleep -Milliseconds 400 }
}
"launch -> dot window visible (ms): " + ($times -join ', ')

Start-Sleep -Seconds 3
$p.Refresh()
"idle (dot only):      working set {0:N1} MB, private {1:N1} MB" -f ($p.WorkingSet64 / 1MB), ($p.PrivateMemorySize64 / 1MB)

# A second launch with the same data folder asks the running one to open the dashboard.
Start-Process $exe -ArgumentList "--data `"$data`"" -Wait
Start-Sleep -Seconds 2
$p.Refresh()
"dashboard open:       working set {0:N1} MB, private {1:N1} MB" -f ($p.WorkingSet64 / 1MB), ($p.PrivateMemorySize64 / 1MB)
"CPU time used so far: {0:N0} ms" -f $p.TotalProcessorTime.TotalMilliseconds
$cpu0 = $p.TotalProcessorTime.TotalMilliseconds
Start-Sleep -Seconds 5
$p.Refresh()
"CPU while idle for 5 s: {0:N0} ms" -f ($p.TotalProcessorTime.TotalMilliseconds - $cpu0)
Stop-Process -Id $p.Id -Force
