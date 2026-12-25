# Dev tool: the M5 stage E check (docs/m5-schedules.md section 11, step 6). Installs control.lua as the
# bpd-m5-check-e scenario with bp.lua holding the two blueprints made in the designer, and starts Factorio on it.
# The game builds them, reads the schedules back and exports them; a panel says what to compare. Close the game
# when done, then run compare.py to diff the game's exports with the designer's blueprints.
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Train = "C:\My\factorio\blueprints\TESTS\Stage E check - train.txt",
  [string]$Hub = "C:\My\factorio\blueprints\TESTS\Stage E check - hub.txt",
  [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m5-check-e"
$out = "$env:APPDATA\Factorio\script-output\bpd-m5-check-e"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
$t = (Get-Content -Raw $Train).Trim()
$h = (Get-Content -Raw $Hub).Trim()
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "bp.lua") -Value "return { train = [==[$t]==], hub = [==[$h]==] }" -Encoding utf8NoBOM
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-m5-check-e" | Out-Null
"Started. The panel on the left says what to compare; close the game when done. Results: $out\results.txt"
