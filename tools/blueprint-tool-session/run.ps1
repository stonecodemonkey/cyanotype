# Dev tool: the blueprint tool session (docs/blueprint-tool.md §7), one question per scenario. Installs control.lua as
# the bpd-blueprint-tool scenario with case.lua naming the case, and starts Factorio on it.
#   run.ps1 -Case auto            unattended: create_blueprint with each flag flipped; waits, then closes the game
#   run.ps1 -Case filters-shown | remembered | leave-out | copy
#                                 by hand: a panel in the game says what the case tests, the steps and what to expect;
#                                 every blueprint that comes into the hand is recorded and shown in the panel
#   run.ps1 -Remove               deletes the scenario
# Results: script-output\bpd-blueprint-tool\<case>.txt. Close Factorio first. SteamAppId makes factorio.exe start
# directly instead of restarting through Steam.
param([string]$Case, [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Remove)
$cases = "auto", "filters-shown", "remembered", "leave-out", "copy"
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-blueprint-tool"
$out = "$env:APPDATA\Factorio\script-output\bpd-blueprint-tool"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if ($cases -notcontains $Case) { "Choose a case: " + ($cases -join ", "); exit 1 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "case.lua") -Value "return `"$Case`"" -Encoding utf8NoBOM
Remove-Item -Force "$out\$Case.txt", "$out\done.txt" -Confirm:$false -ErrorAction SilentlyContinue
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-blueprint-tool" -PassThru
if ($Case -ne "auto") { "Started '$Case'. The panel on the left says what to do; close the game when done. Results: $out\$Case.txt"; exit 0 }
$deadline = (Get-Date).AddSeconds(300)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the run finished."; break } }
Start-Sleep -Seconds 3
# Close the game as a player would, so it finishes writing its caches; force it only if it won't.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\auto.txt") { "Results: $out\auto.txt" } else { "No results: the run didn't happen. See $env:APPDATA\Factorio\factorio-current.log" }
