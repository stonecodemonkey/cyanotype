# Dev tool: the M5 drag session (docs/m5-plan.md §4 A4). Installs control.lua as the bpd-m5-drags scenario and
# starts Factorio on it. The user lays the cases by hand, saves them as a blueprint in the game's library and closes
# the game; the designer imports it (Library > Import from Factorio). Run with -Remove afterwards to delete the scenario.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m5-drags"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-m5-drags" | Out-Null
"Started the drag session. Close the game when the blueprint is saved in your library."
