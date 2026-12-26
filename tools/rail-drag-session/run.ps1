# Dev tool: the rail drag session (docs/backlog.md "Drag to lay track"). Installs control.lua as the bpd-rail-drag
# scenario with case.lua naming the case, starts Factorio on it and waits for the game to close. The user follows the
# panel, answers its questions and presses Done; the results are in script-output\bpd-rail-drag\<case>.txt.
#   run.ps1 -Case straight|long|diagonal|shallow|turn|turned-hand|from-end
#   run.ps1 -Remove   deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [string]$Case, [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-rail-drag"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (-not $Case) { "Give -Case NAME."; exit 1 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "case.lua") -Value "return `"$Case`"" -Encoding ascii
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-rail-drag" -PassThru
$p.WaitForExit()
$out = "$env:APPDATA\Factorio\script-output\bpd-rail-drag\$Case.txt"
if (Test-Path $out) { "Results: $out" } else { "No results for $Case. See $env:APPDATA\Factorio\factorio-current.log" }
