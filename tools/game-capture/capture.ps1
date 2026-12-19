# Dev tool: runs the bpd-capture scenario (see make_scenario.py) in Factorio, waits for its
# screenshots, stops the game it started, and copies the screenshots to -Dest (keep them out of the repo).
# Close Factorio first. With SteamAppId set, factorio.exe starts directly instead of restarting
# through Steam (which drops the command line).
param([Parameter(Mandatory)][string]$Dest,
      [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe")
$out = "$env:APPDATA\Factorio\script-output\bpd"
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-capture" -PassThru
$deadline = (Get-Date).AddSeconds(180)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "exited $($p.ExitCode)"; break } }
Start-Sleep -Seconds 4
# Close the game as a player would, so it finishes writing its caches (crop-cache.dat); a forced
# stop mid-write made the next start rebuild them, which took a minute and looked like a hang.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
New-Item -ItemType Directory -Force $Dest | Out-Null
Copy-Item "$out\*.png" $Dest
Get-ChildItem $out -Name
