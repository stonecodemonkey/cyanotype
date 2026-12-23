# Dev tool: "snap and go", the user's guided screenshots of building windows (see control.lua).
# Installs control.lua as the bpd-m4-snap scenario and starts Factorio on it; the user follows the panel and
# closes the game when it says all done. Screenshots: script-output\bpd-snap (game art: never in the repo).
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe")
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m4-snap"
$out = "$env:APPDATA\Factorio\script-output\bpd-snap"
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-m4-snap" | Out-Null
"Started. Follow the Snap and go panel; close the game when it says all done. Shots: $out"
