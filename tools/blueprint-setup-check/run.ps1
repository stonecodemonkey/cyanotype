# Dev tool: the blueprint setup check (docs/blueprint-setup.md section 6 step 1). Installs control.lua as the
# bpd-blueprint-setup-check scenario, with bp.lua holding Basic Block's string from the library, and starts Factorio.
#   run.ps1          unattended: the script reads default icons, icon types, labels, key orders and placing, writes
#                    done.txt; run.ps1 waits for it and closes the game as a player would.
#   run.ps1 -Hands   the steps that need a person: a panel in the game says what to do; Done saves the answers.
#   run.ps1 -Remove  deletes the scenario
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting through Steam.
param([string]$Basic = "C:\My\factorio\blueprints\City Blocks\Basic Block.txt",
  [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [switch]$Hands, [switch]$Remove)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-blueprint-setup-check"
$out = "$env:APPDATA\Factorio\script-output\bpd-blueprint-setup-check"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
if (-not (Test-Path $Basic)) { "Missing $Basic"; exit 1 }
$b = (Get-Content -Raw $Basic).Trim()
$h = if ($Hands) { "true" } else { "false" }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
Set-Content -Path (Join-Path $scenario "bp.lua") -Value "return { hands = $h, basic = [==[$b]==] }" -Encoding utf8NoBOM
if (-not $Hands -and (Test-Path $out)) { Remove-Item -Recurse -Force $out -Confirm:$false }
if ($Hands -and (Test-Path "$out\done.txt")) { Remove-Item "$out\done.txt" -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario", "bpd-blueprint-setup-check" -PassThru
if ($Hands) { "Started. Follow the panel on the left; press Done, then close the game. Results: $out\results.txt"; exit 0 }
$deadline = (Get-Date).AddSeconds(300)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the check finished."; break } }
Start-Sleep -Seconds 2
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\results.txt") { "Results: $out\results.txt" } else { "No results: the check didn't run. See $env:APPDATA\Factorio\factorio-current.log" }
