# Dev tool: what the game draws for turrets' ranges (docs/turret-range.md section 4). Installs control.lua as the bpd-turret-range
# scenario and starts Factorio on it. Unattended, about a minute: the script lays each case out and asks for a picture
# (shoot-*.txt), and this copies the game's window from the screen, only while that window is in front. Leave the mouse
# over the open map, since a building in hand is drawn there. Then it closes the game as a player would.
# Results: script-output\bpd-turret-range\ (results.txt and pictures, which are game art: keep them out of the repo).
#   run.ps1 -Map        map.lua instead: artillery on the map view
#   run.ps1 -Map -Only combined   only the cases whose names start so
#   run.ps1 -Remove     deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [switch]$Remove, [switch]$Map, [string]$Only)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-turret-range"
$out = "$env:APPDATA\Factorio\script-output\bpd-turret-range"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class BpdWindow {
  public struct R { public int L, T, Rt, B; } public struct P { public int X, Y; }
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref P p);
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
}
"@
[BpdWindow]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
function Save-Window($id, $file) {
  $h = [BpdWindow]::GetForegroundWindow(); $owner = [uint32]0
  [BpdWindow]::GetWindowThreadProcessId($h, [ref]$owner) | Out-Null
  if ($owner -ne $id) { "No picture for $(Split-Path $file -Leaf): the game wasn't the window in front."; return }
  $r = New-Object BpdWindow+R; $o = New-Object BpdWindow+P
  [BpdWindow]::GetClientRect($h, [ref]$r) | Out-Null; [BpdWindow]::ClientToScreen($h, [ref]$o) | Out-Null
  $bitmap = New-Object System.Drawing.Bitmap $r.Rt, $r.B
  $g = [System.Drawing.Graphics]::FromImage($bitmap)
  $g.CopyFromScreen($o.X, $o.Y, 0, 0, $bitmap.Size); $bitmap.Save($file); $g.Dispose(); $bitmap.Dispose()
  "Picture: $(Split-Path $file -Leaf)"
}
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot ($Map ? "map.lua" : "control.lua")) "$scenario\control.lua" -Force
if ($Only) { (Get-Content "$scenario\control.lua" -Raw).Replace('local ONLY = ""', "local ONLY = `"$Only`"") | Set-Content "$scenario\control.lua" -NoNewline }
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-turret-range" -PassThru
$deadline = (Get-Date).AddMinutes(2)
$n = 1
while ((Get-Date) -lt $deadline -and -not $p.HasExited) {
  $ask = "$out\shoot-$n.txt"
  if (Test-Path $ask) { Start-Sleep -Milliseconds 100; Save-Window $p.Id "$out\$((Get-Content $ask -Raw).Trim()).png"; $n++; continue }
  if (Test-Path "$out\done.txt") { break }
  Start-Sleep -Milliseconds 100
}
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\results.txt") { Get-Content "$out\results.txt"; Get-ChildItem $out -Name -Filter *.png } else { "No results. See $env:APPDATA\Factorio\factorio-current.log" }
