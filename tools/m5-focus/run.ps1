# Dev tool: focused game checks, one question per scenario. Installs control.lua as the bpd-m5-focus scenario with
# case.lua naming the case, and starts Factorio on it. A panel in the game says what the case tests, the steps and
# what to expect; each placement is recorded to script-output\bpd-m5-focus\<case>.txt and shown in the panel.
#   run.ps1 -Case signal-reach | stop-reach | stop-r | loco-snap | loco-join-or-stop | loco-stop-colour
#   run.ps1 -Remove     deletes the scenario
param([string]$Case, [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Remove)
$cases = "signal-reach", "stop-reach", "stop-r", "loco-snap", "loco-join-or-stop", "loco-stop-colour"
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m5-focus"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if ($cases -notcontains $Case) { "Choose a case: " + ($cases -join ", "); exit 1 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "case.lua") -Value "return `"$Case`"" -Encoding utf8NoBOM
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-m5-focus" | Out-Null
"Started '$Case'. The panel on the left says what to do; close the game when done."
