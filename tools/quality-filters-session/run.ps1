# Dev tool: the filters-and-quality session (docs/quality-filters.md section 8). Installs control.lua as the
# bpd-quality-filters scenario and starts Factorio on it. A panel on the left asks questions 1 and 2 (you answer in
# its boxes and press Done); question 3's alt-mode screenshots are taken by the script. Close the game when done.
# Results: script-output\bpd-quality-filters\results.txt and the screenshots beside it (game art: keep them out of
# the repo).
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-quality-filters"
$out = "$env:APPDATA\Factorio\script-output\bpd-quality-filters"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-quality-filters" | Out-Null
"Started. The panel on the left says what to do; press Done, then close the game. Results: $out\results.txt"
