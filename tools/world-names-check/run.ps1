# Dev tool: the game check of docs/world-export.md section 6: a pasted blueprint holding a train group, interrupt or
# logistic group that the save also has, with other content. Installs control.lua as the bpd-world-names-check scenario, starts Factorio on it, waits for
# script-output\bpd-world-names-check\done.txt, closes the game normally, removes the scenario, and says where the results are.
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe")
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-world-names-check"
$out = "$env:APPDATA\Factorio\script-output\bpd-world-names-check"
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-world-names-check" -PassThru
$deadline = (Get-Date).AddSeconds(240)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the probe finished."; break } }
Start-Sleep -Seconds 3
# Close the game as a player would, so it finishes writing its caches; force it only if it won't.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue
if (Test-Path "$out\results.txt") { "Results: $out\results.txt"; if (-not (Test-Path "$out\done.txt")) { "(not finished: done.txt is missing)" } } else { "No results: the probe didn't run. See $env:APPDATA\Factorio\factorio-current.log" }
