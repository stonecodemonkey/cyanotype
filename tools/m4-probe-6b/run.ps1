# Dev tool: the step 6 run (m4-design §9 step 6): run 2: pastes onto set and wired targets, untested fields, Ratio with by_player, more wire spans.
# Installs control.lua as the bpd-m4-probe-6b scenario, starts Factorio on it, waits for
# script-output\bpd-probe-6b\done.txt, closes the game it started, and prints results.txt.
# Close Factorio first. SteamAppId makes factorio.exe start
# directly instead of restarting through Steam (which drops the command line).
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe")
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m4-probe-6b"
$out = "$env:APPDATA\Factorio\script-output\bpd-probe-6b"
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-m4-probe-6b" -PassThru
$deadline = (Get-Date).AddSeconds(600)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the probe finished."; break } }
Start-Sleep -Seconds 2
# Close the game as a player would, so it finishes writing its caches; force it only if it won't.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\results.txt") { "Results: $out\results.txt" } else { "No results: the probe didn't run. See $env:APPDATA\Factorio\factorio-current.log" }
