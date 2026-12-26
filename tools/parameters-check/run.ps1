# Dev tool: the parameters check (docs/blueprint-parameters.md section 8 step 1, the questions in section 9).
# Installs control.lua as the bpd-parameters-check scenario, with bp.lua holding the user's Uncommon upcycler from
# the library, and starts Factorio on it. A panel on the left says what to do: place the upcycler twice through the
# game's prompt, press Record, close the game.
# Results: script-output\bpd-parameters-check\results.txt.
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Upcycler = "C:\My\factorio\blueprints\Aquilo\Others\[virtual-signal=signal-any-quality]Upcyclers\[quality=uncommon]Uncommon upcycler.txt",
  [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-parameters-check"
$out = "$env:APPDATA\Factorio\script-output\bpd-parameters-check"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
if (-not (Test-Path -LiteralPath $Upcycler)) { "Missing $Upcycler"; exit 1 }
$b = (Get-Content -Raw -LiteralPath $Upcycler).Trim()
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "bp.lua") -Value "return { upcycler = [==[$b]==] }" -Encoding utf8NoBOM
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-parameters-check" | Out-Null
"Started. Follow the panel on the left; press Record, then close the game. Results: $out\results.txt"
