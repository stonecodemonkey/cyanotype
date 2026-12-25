# Dev tool: the filters and quality check (docs/quality-filters.md section 7 step 4). Installs control.lua as the
# bpd-quality-filters-check scenario with bp.lua holding the blueprint and the two planners made in the designer, and
# starts Factorio on it. The game builds the blueprint, reads the filters back, exports it, and imports and exports
# each planner, then writes done.txt; run.ps1 waits for it and closes the game as a player would. Then run compare.py.
#   run.ps1 -Watch    leaves the game open on its panel, to look at the built pieces and planners by eye
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Blueprint = "C:\My\factorio\blueprints\TESTS\Filters check.txt",
  [string[]]$Planners = @("C:\My\factorio\blueprints\Planners\Filters check deconstruction.txt",
    "C:\My\factorio\blueprints\Planners\Filters check upgrade.txt"),
  [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Watch, [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-quality-filters-check"
$out = "$env:APPDATA\Factorio\script-output\bpd-quality-filters-check"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
foreach ($f in @($Blueprint) + $Planners) { if (-not (Test-Path $f)) { "Missing $f"; exit 1 } }
$b = (Get-Content -Raw $Blueprint).Trim()
$p = ($Planners | ForEach-Object { "[==[" + (Get-Content -Raw $_).Trim() + "]==]" }) -join ", "
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "bp.lua") -Value "return { check = [==[$b]==], planners = { $p } }" -Encoding utf8NoBOM
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-quality-filters-check" -PassThru
if ($Watch) { "Started. The panel on the left says what to compare; close the game when done. Results: $out\results.txt"; exit 0 }
$deadline = (Get-Date).AddSeconds(300)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the check finished."; break } }
Start-Sleep -Seconds 2
# Close the game as a player would, so it finishes writing its caches; force it only if it won't.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\results.txt") { "Results: $out\results.txt" } else { "No results: the check didn't run. See $env:APPDATA\Factorio\factorio-current.log" }
