# Dev tool: the vehicles window session (docs/vehicles.md §8.7), one question per scenario. Installs control.lua as
# the bpd-vehicles-session scenario with case.lua naming the case, and starts Factorio on it. A panel in the game says
# what the case tests, the steps and what to watch for; each time the vehicle's window closes, the vehicle is
# blueprinted and the key in question recorded to script-output\bpd-vehicles-session\<case>.txt and shown in the panel.
#   run.ps1 -Case trunk-filter | ammo-filter | spider-request
#   run.ps1 -Remove     deletes the scenario
param([string]$Case, [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Remove)
$cases = "trunk-filter", "ammo-filter", "spider-request"
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-vehicles-session"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if ($cases -notcontains $Case) { "Choose a case: " + ($cases -join ", "); exit 1 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "case.lua") -Value "return `"$Case`"" -Encoding utf8NoBOM
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-vehicles-session" | Out-Null
"Started '$Case'. The panel on the left says what to do; close the game when done."
