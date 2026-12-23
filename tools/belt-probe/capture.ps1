# Dev tool: the belt reader capture. Installs capture.lua as the bpd-belt-capture scenario, starts
# Factorio on it, waits for done.txt, closes the game it started and copies the screenshots to -Dest
# (game art: keep them out of the repo). Close Factorio first.
param([string]$Dest = "C:\My\factorio\game-reference\belt-reader",
      [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe")
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-belt-capture"
$out = "$env:APPDATA\Factorio\script-output\bpd-belt-capture"
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "capture.lua") "$scenario\control.lua" -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-belt-capture" -PassThru
$deadline = (Get-Date).AddSeconds(240)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) early."; break } }
Start-Sleep -Seconds 4
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
New-Item -ItemType Directory -Force $Dest | Out-Null
Copy-Item "$out\*.png" $Dest -ErrorAction SilentlyContinue
Get-ChildItem $out -Name
