# Dev tool: the blueprint setup session (docs/blueprint-setup.md, its research). Installs control.lua as the
# bpd-blueprint-setup scenario and starts Factorio on it. Part 1 (the game's default icons for eight test groups) runs
# by itself; part 2's panel on the left says which windows to open and screenshot, and asks what placing does; press
# Done, then close the game. Results: script-output\bpd-blueprint-setup\results.txt.
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-blueprint-setup"
$out = "$env:APPDATA\Factorio\script-output\bpd-blueprint-setup"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-blueprint-setup" | Out-Null
"Started. The panel on the left says what to do; press Done, then close the game. Results: $out\results.txt"
