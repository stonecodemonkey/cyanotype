# Dev tool: the M5 train session (docs/m5-plan.md §5 B7). Installs control.lua as the bpd-m5-trains scenario, with
# stations.lua made from the 1-1 to 1-4 Station strings in the user's library (Train Stuff), and starts Factorio on it.
# The user does the cases, saves one blueprint of the whole area in the game's library and closes the game; the
# designer imports it (Library > Import from Factorio). Items 12 and 13 are written by script to
# script-output\bpd-m5-trains\results.txt. Run with -Remove afterwards to delete the scenario.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [string]$Library = "C:\My\factorio\blueprints\Train Stuff", [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m5-trains"
$out = "$env:APPDATA\Factorio\script-output\bpd-m5-trains"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
$entries = foreach ($n in 1..4) {
  $f = Join-Path $Library "1-$n Station.txt"
  if (Test-Path $f) { "  [==[" + (Get-Content $f -Raw).Trim() + "]==]," } else { "  false, -- 1-$n Station.txt not found"; "Not found: $f" | Write-Warning }
}
Set-Content -Path (Join-Path $scenario "stations.lua") -Value (@("return {") + $entries + "}") -Encoding utf8NoBOM
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-m5-trains" | Out-Null
"Started the train session. Close the game when the blueprint is saved in your library."
