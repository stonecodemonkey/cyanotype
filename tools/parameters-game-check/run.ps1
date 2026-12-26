# Dev tool: the parameters check in the game (docs/blueprint-parameters.md section 8 step 6).
# Makes two blueprints with the designer's own code (ParametersGameCheck in Blueprint.GameData.Tests): A, parametrised
# as the Parametrise window writes it; B, a copy of A placed into a blueprint with its own parameter-0, renumbered.
# The designer's predictions for the values the panel names go in predicted.json beside the scenario.
# Installs control.lua as the bpd-parameters-game-check scenario and starts Factorio on it; a panel says what to do.
# Results: script-output\bpd-parameters-game-check\results.txt; then run compare.py.
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-parameters-game-check"
$out = "$env:APPDATA\Factorio\script-output\bpd-parameters-game-check"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
$env:BPD_PARAMETERS_CHECK = $scenario
$repo = Resolve-Path (Join-Path $PSScriptRoot "..\..")
dotnet test (Join-Path $repo "tests\Blueprint.GameData.Tests") --filter MakeTheCheck | Select-String -Pattern "Passed!|Failed" | ForEach-Object { $_.Line }
Remove-Item Env:BPD_PARAMETERS_CHECK
if (-not (Test-Path (Join-Path $scenario "bp.lua"))) { "The pieces weren't made."; exit 1 }
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-parameters-game-check" | Out-Null
"Started. Follow the panel on the left; press Record, then close the game. Then: python compare.py"
