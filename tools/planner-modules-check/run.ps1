# Dev tool: the upgrade planner module check (docs/upgrade-modules.md §8 step 4). Installs control.lua as the
# bpd-planner-check scenario, with data.lua (-Data FILE, made by BPD_PLANNER_CHECK=FILE dotnet test --filter
# UpgradeModulesGameCheck), and starts Factorio on it. Unattended: the script builds the designer's blueprint, runs the
# designer's planner over each region, applies it and exports, then writes done.txt; run.ps1 waits for it and closes
# the game as a player would. Compare with compare.py.
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [string]$Data, [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-planner-check"
$out = "$env:APPDATA\Factorio\script-output\bpd-planner-check"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (-not $Data) { "Give -Data FILE."; exit 1 }
Copy-Item $Data (Join-Path $scenario "data.lua") -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-planner-check" -PassThru
$deadline = (Get-Date).AddSeconds(300)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the probe finished."; break } }
Start-Sleep -Seconds 3
# Close the game as a player would, so it finishes writing its caches; force it only if it won't.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\results.txt") { "Results: $out\results.txt" } else { "No results: the probe didn't run. See $env:APPDATA\Factorio\factorio-current.log" }
