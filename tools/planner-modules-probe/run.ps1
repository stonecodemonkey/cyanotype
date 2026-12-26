# Dev tool (docs/upgrade-modules.md): how the game applies the upgrade planner's module settings
# (module_filter, module_limit, module_slots) and underground pairs. Installs control.lua as a scenario, starts Factorio on it,
# waits for script-output\planner-modules-probe\done.txt, closes the game normally, removes the scenario, prints the results.
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [string[]]$Only)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-planner-modules-probe"
$out = "$env:APPDATA\Factorio\script-output\planner-modules-probe"
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
$onlyFile = Join-Path $scenario "only.lua"
if ($Only) { "return { " + (($Only | ForEach-Object { '"' + $_ + '"' }) -join ", ") + " }" | Set-Content -Encoding ascii $onlyFile } else { Remove-Item $onlyFile -ErrorAction SilentlyContinue }
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-planner-modules-probe" -PassThru
$deadline = (Get-Date).AddSeconds(180)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the probe finished."; break } }
Start-Sleep -Seconds 2
# Close the game as a player would, so it finishes writing its caches; force it only if it won't.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue
if (Test-Path "$out\results.txt") { Get-Content "$out\results.txt" } else { "No results: the probe didn't run." }
