# Dev tool: the M5 stage D session, elevated rails (docs/m5-plan.md section 7, D7): one question per scenario.
# Installs control.lua as the bpd-m5-elevated scenario with case.lua naming the case, and starts Factorio on it.
# Results go to script-output\bpd-m5-elevated\<case>.txt (and <case>\ for shots and views.json).
#   Unattended (D7 items 1, 4, 5): reach | pictures | trains
#     The script builds, tests and shoots by itself and writes <case>.done; this waits for it, closes the game
#     normally (its main window, as a player would) and copies the results and shots to -Dest\<case> (game art:
#     keep them out of the repo). It never forces the game closed: if the game won't close, close it yourself.
#   By the user (D7 items 2, 3, 6): support-spots | plan-ramp | plan-end | plan-turn | plan-diagonal | plan-down |
#     plan-ghost | plan-rotate | two-layers
#     A panel in the game says what the case tests, the steps and what to expect; results are recorded as you go.
#     Close the game when done.
#   run.ps1 -Remove     deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Case, [string]$Dest = "C:\My\factorio\game-reference\rails\elevated",
  [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Remove)
$unattended = "reach", "pictures", "trains"
$byUser = "support-spots", "plan-ramp", "plan-end", "plan-turn", "plan-diagonal", "plan-down", "plan-ghost", "plan-rotate", "two-layers"
$cases = $unattended + $byUser
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m5-elevated"
$out = "$env:APPDATA\Factorio\script-output\bpd-m5-elevated"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if ($cases -notcontains $Case) { "Choose a case: " + ($cases -join ", "); exit 1 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "case.lua") -Value "return `"$Case`"" -Encoding utf8NoBOM
# This case's earlier results go, so nothing old is read as new.
foreach ($f in "$out\$Case.txt", "$out\$Case.done") { if (Test-Path $f) { Remove-Item -Force $f -Confirm:$false } }
if (Test-Path "$out\$Case") { Remove-Item -Recurse -Force "$out\$Case" -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"

if ($byUser -contains $Case) {
  Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-m5-elevated" | Out-Null
  "Started '$Case'. The panel on the left says what to do; close the game when done. Results: $out\$Case.txt"
  exit 0
}

$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-m5-elevated" -PassThru
$deadline = (Get-Date).AddSeconds(600)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\$Case.done")) {
  Start-Sleep -Seconds 2
  if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the case finished."; break }
}
Start-Sleep -Seconds 3
# Close the game as a player would, so it finishes writing its caches. Never forced: a forced stop left the next
# launch rebuilding its sprite cache.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(60000) | Out-Null }
if (-not $p.HasExited) { "Factorio has not closed by itself: close it from its menu." }
if (-not (Test-Path "$out\$Case.txt")) { "No results. See $env:APPDATA\Factorio\factorio-current.log"; exit 1 }
if (-not (Test-Path "$out\$Case.done")) { "(not finished: $Case.done is missing)" }
$target = Join-Path $Dest $Case
New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item "$out\$Case.txt" $target -Force
if (Test-Path "$out\$Case") { Copy-Item "$out\$Case\*" $target -Force }
$text = Get-Content "$out\$Case.txt"
foreach ($kind in "REACH", "TRAIN", "SUPPORT", "SHOT", "ERR") {
  "{0,-8} {1}" -f $kind, ($text | Where-Object { $_ -like "$kind *" }).Count
}
$text | Where-Object { $_ -like "ERR *" }
"Results and shots in $target"
