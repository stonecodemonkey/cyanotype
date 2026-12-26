# Dev tool: the vehicles check (docs/vehicles.md §7). Installs control.lua as the bpd-vehicles-check
# scenario, with data.lua (the designer's blueprints, -Data FILE, a Lua chunk returning { designer = "...", lone = "..." }),
# and starts Factorio on it. For V2 (vehicles.md §8.7), make -Data with BPD_VEHICLES_CHECK=FILE dotnet test --filter VehiclesGameCheck. Unattended: the script builds them, exports what it built, places items, then writes
# done.txt; run.ps1 waits for it and closes the game as a player would. Compare with compare.py.
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [string]$Data, [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-vehicles-check"
$out = "$env:APPDATA\Factorio\script-output\bpd-vehicles-check"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (-not $Data) { "Give -Data FILE."; exit 1 }
Copy-Item $Data (Join-Path $scenario "data.lua") -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-vehicles-check" -PassThru
$deadline = (Get-Date).AddSeconds(300)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the probe finished."; break } }
Start-Sleep -Seconds 3
# Close the game as a player would, so it finishes writing its caches; force it only if it won't.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\results.txt") { "Results: $out\results.txt" } else { "No results: the probe didn't run. See $env:APPDATA\Factorio\factorio-current.log" }
