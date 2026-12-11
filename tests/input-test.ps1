# Drives Dailybolt with the real mouse (briefly takes over the cursor) to verify the actual input
# path: click to open/close, drag, edge snapping, flick, and the right-click menu.
# Every press first checks that the window under the cursor is Dailybolt's own dot.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\Dailybolt.exe'
$data = Join-Path ([IO.Path]::GetTempPath()) 'dailybolt-input-test'
Remove-Item -Recurse -Force $data -ErrorAction SilentlyContinue

Add-Type @'
using System; using System.Runtime.InteropServices; using System.Collections.Generic;
public static class U {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
  [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
  public static List<IntPtr> Visible(uint pid) {
    var list = new List<IntPtr>();
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) list.Add(h); return true; }, IntPtr.Zero);
    return list;
  }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
  [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
  public static RECT Rect(IntPtr h) { RECT r; GetWindowRect(h, out r); return r; }
  public static bool Owns(IntPtr target, int x, int y) {
    var p = new POINT { X = x, Y = y };
    return GetAncestor(WindowFromPoint(p), 2) == target;
  }
}
'@

[void][U]::SetProcessDPIAware() # work in physical pixels, like Dailybolt does
$results = New-Object System.Collections.Generic.List[string]
$failed = 0
function Check($ok, $what) { if ($ok) { $results.Add("  PASS  $what") } else { $results.Add("  FAIL  $what"); $script:failed++ } }

$saved = New-Object U+POINT; [void][U]::GetCursorPos([ref]$saved)
$p = Start-Process $exe -ArgumentList "--data `"$data`"" -PassThru
try {
    Start-Sleep -Milliseconds 1500
    $wins = [U]::Visible([uint32]$p.Id)
    # The dot is the smallest of our windows (sizes vary with the display scale).
    $dot = $wins | Sort-Object { $r = [U]::Rect($_); $r.R - $r.L } | Select-Object -First 1
    $dotW = ([U]::Rect($dot)).R - ([U]::Rect($dot)).L
    Check ($dot -ne $null) 'found the dot window'
    function Center { $r = [U]::Rect($dot); @([int](($r.L + $r.R) / 2), [int](($r.T + $r.B) / 2)) }
    function PanelVisible { @([U]::Visible([uint32]$p.Id) | Where-Object { $r = [U]::Rect($_); $_ -ne $dot -and ($r.R - $r.L) -gt $dotW * 2 -and $r.L -gt -10000 }).Count -gt 0 }
    function Press([int]$x, [int]$y) {
        [void][U]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 80
        if (-not [U]::Owns($dot, $x, $y)) { throw "refusing to click: ($x,$y) is not over Dailybolt's dot" }
        [U]::mouse_event(0x2, 0, 0, 0, [IntPtr]::Zero)
    }
    function Release { [U]::mouse_event(0x4, 0, 0, 0, [IntPtr]::Zero) }

    # 1. click opens, click closes
    $c = Center; Press $c[0] $c[1]; Start-Sleep -Milliseconds 60; Release; Start-Sleep -Milliseconds 700
    Check (PanelVisible) 'click on the dot opens the list'
    $c = Center; Press $c[0] $c[1]; Start-Sleep -Milliseconds 60; Release; Start-Sleep -Milliseconds 700
    Check (-not (PanelVisible)) 'clicking it again collapses the list'

    # 2. slow drag to the middle of the screen: follows the cursor and stays where dropped
    $c = Center; $tx = $c[0] - 500; $ty = $c[1] + 120
    Press $c[0] $c[1]
    for ($i = 1; $i -le 25; $i++) { [void][U]::SetCursorPos([int]($c[0] + ($tx - $c[0]) * $i / 25), [int]($c[1] + ($ty - $c[1]) * $i / 25)); Start-Sleep -Milliseconds 12 }
    Start-Sleep -Milliseconds 40 # let the last moves drain
    $mid = Center
    Check ([Math]::Abs($mid[0] - $tx) -le 2 -and [Math]::Abs($mid[1] - $ty) -le 2) "dot tracks the cursor 1:1 while dragging ($($mid -join ',') vs $tx,$ty)"
    Start-Sleep -Milliseconds 150; Release; Start-Sleep -Milliseconds 700
    $after = Center
    Check ([Math]::Abs($after[0] - $tx) -le 3 -and [Math]::Abs($after[1] - $ty) -le 3) "a slow drop mid-screen stays put ($($after -join ','))"
    Check (-not (PanelVisible)) 'a drag is not mistaken for a click'

    # 3. quick flick to the right: carries on and snaps to the right edge
    $c = Center; Press $c[0] $c[1]
    for ($i = 1; $i -le 8; $i++) { [void][U]::SetCursorPos($c[0] + $i * 45, $c[1]); Start-Sleep -Milliseconds 8 }
    Release; Start-Sleep -Milliseconds 900
    $r = [U]::Rect($dot); $end = Center
    Check ($end[0] -gt $c[0] + 360 + 100) "a flick carries the dot past the release point ($($c[0] + 360) -> $($end[0]))"
    $results.Add("        dot window after flick: $($r.L),$($r.T) - $($r.R),$($r.B)")

    # 4. right-click opens the quick menu (a new popup window), Esc closes it
    $before = ([U]::Visible([uint32]$p.Id)).Count
    $c = Center; [void][U]::SetCursorPos($c[0], $c[1]); Start-Sleep -Milliseconds 80
    if (-not [U]::Owns($dot, $c[0], $c[1])) { throw 'cursor not over dot' }
    [U]::mouse_event(0x8, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 40; [U]::mouse_event(0x10, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 500
    Check (([U]::Visible([uint32]$p.Id)).Count -gt $before) 'right-click opens the quick menu'
    # Left open on purpose: opening the list (step 5) dismisses it. Keystrokes can't close it
    # from here, since they'd go to whatever app has focus (the dot never takes focus).

    # 4b. Ctrl+Alt+B is held by Dailybolt: registering it from here must fail.
    Check (-not [U]::RegisterHotKey([IntPtr]::Zero, 0x7777, 0x2 -bor 0x1, 0x42)) 'Ctrl+Alt+B global shortcut is registered'
    [void][U]::UnregisterHotKey([IntPtr]::Zero, 0x7777)
    Check (-not [U]::RegisterHotKey([IntPtr]::Zero, 0x7778, 0x2 -bor 0x1, 0x4F)) 'Ctrl+Alt+O (open Dailybolt) shortcut is registered'
    [void][U]::UnregisterHotKey([IntPtr]::Zero, 0x7778)

    # 5. a second launch opens the running instance's dashboard instead of starting another
    Start-Process $exe -ArgumentList "--data `"$data`"" -Wait
    Start-Sleep -Milliseconds 800
    $big = @([U]::Visible([uint32]$p.Id) | Where-Object { $r = [U]::Rect($_); ($r.R - $r.L) -gt $dotW * 8 }).Count
    Check ($big -gt 0) 'launching again opens the running instance (its dashboard)'
    Check (-not $p.HasExited) 'original instance still running'
}
finally {
    Release
    [void][U]::SetCursorPos($saved.X, $saved.Y)
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
}
$results
"{0} failed" -f $failed
exit $failed
