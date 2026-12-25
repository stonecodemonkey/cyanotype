# Dev tool: the M5 done check (docs/m5-plan.md section 9, "Planner"). Installs control.lua as the bpd-m5-check-f
# scenario with bp.lua holding the blueprint made in the designer, and starts Factorio on it. The game pastes it,
# builds it, reads the schedules back and exports it; a panel says what to compare. Close the game when done, then
# run compare.py to diff the game's export with the designer's blueprint piece by piece.
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Blueprint = "C:\My\factorio\blueprints\TESTS\Stage F check.txt",
  [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m5-check-f"
$out = "$env:APPDATA\Factorio\script-output\bpd-m5-check-f"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
if (-not (Test-Path $Blueprint)) { "No blueprint at $Blueprint"; exit 1 }
$b = (Get-Content -Raw $Blueprint).Trim()
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "bp.lua") -Value "return { check = [==[$b]==] }" -Encoding utf8NoBOM
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-m5-check-f" | Out-Null
"Started. The panel on the left says what to compare; close the game when done. Results: $out\results.txt"
