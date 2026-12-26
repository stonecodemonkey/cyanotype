# Dev tool: the blueprint tool check (docs/blueprint-tool.md §8 step 5). Installs control.lua as the
# bpd-blueprint-tool-check scenario and starts Factorio on it. Unattended: the script builds the session's full area,
# exports it whole and with each filter combination, then writes done.txt; run.ps1 waits for it and closes the game as a
# player would. Then BPD_BLUEPRINT_TOOL_CHECK=<results.txt> dotnet test --filter BlueprintToolGameCheck, and compare.py.
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-blueprint-tool-check"
$out = "$env:APPDATA\Factorio\script-output\bpd-blueprint-tool-check"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-blueprint-tool-check" -PassThru
$deadline = (Get-Date).AddSeconds(300)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the probe finished."; break } }
Start-Sleep -Seconds 3
# Close the game as a player would, so it finishes writing its caches; force it only if it won't.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\results.txt") { "Results: $out\results.txt" } else { "No results: the probe didn't run. See $env:APPDATA\Factorio\factorio-current.log" }
