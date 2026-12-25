# Dev tool: the M5 stage D check (docs/m5-plan.md section 7). Run make.py first. Starts Factorio on the bpd-m5-check-d
# scenario, which builds the check's blueprints and screenshots them, waits for done.txt, closes the game normally,
# and copies the shots to -Dest (game art: keep them out of the repo). -Remove deletes the scenario.
param([string]$Dest = "C:\My\factorio\game-reference\rails\elevated\check-d",
  [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe", [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m5-check-d"
$out = "$env:APPDATA\Factorio\script-output\bpd-m5-check-d"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (-not (Test-Path "$scenario\check.lua")) { "Run make.py first."; exit 1 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-m5-check-d" -PassThru
$deadline = (Get-Date).AddSeconds(300)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) early."; break } }
Start-Sleep -Seconds 3
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\results.txt") {
  New-Item -ItemType Directory -Force $Dest | Out-Null
  Copy-Item "$out\*.png" $Dest; Copy-Item "$out\results.txt" $Dest
  Select-String -Path "$out\results.txt" -Pattern "^(ERR|BUILT)" | ForEach-Object { $_.Line }; "Shots in $Dest"
} else { "No results. See $env:APPDATA\Factorio\factorio-current.log" }
