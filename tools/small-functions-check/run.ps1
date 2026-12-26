# Dev tool: the small functions' game check (docs/small-functions.md §3). Installs control.lua as the
# bpd-small-functions-check scenario and starts Factorio on it. The unattended part writes results.txt and done.txt;
# then a panel in the game asks the user for one screenshot and to close the game. run.ps1 waits for the game to exit.
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-small-functions-check"
$out = "$env:APPDATA\Factorio\script-output\bpd-small-functions-check"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-small-functions-check" -PassThru
$p.WaitForExit()
if (Test-Path "$out\done.txt") { "Results: $out\results.txt" } else { "No results: the check didn't finish. See $env:APPDATA\Factorio\factorio-current.log" }
