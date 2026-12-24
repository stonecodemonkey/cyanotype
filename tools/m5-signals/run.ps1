# Dev tool: the M5 signals and stops session (docs/m5-plan.md §6 C8). Installs control.lua as the bpd-m5-signals
# scenario, with every4a.lua made from the user's "01 Every 4a type, wired" string (item 6), and starts Factorio on it.
# The script's items are written to script-output\bpd-m5-signals\ (results.txt and the screenshots) when the
# scenario starts. The user does the cases, saves one blueprint of the whole area in the game's library and closes the
# game; the designer imports it (Library > Import from Factorio). Run with -Remove afterwards to delete the scenario.
# -Check runs it unattended: waits for done.txt, closes the game normally and prints the ERR lines.
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe",
  [string]$Every4a = "C:\My\factorio\blueprints\Step 4 tests\01 Every 4a type, wired.txt", [switch]$Remove, [switch]$Check)
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-m5-signals"
$out = "$env:APPDATA\Factorio\script-output\bpd-m5-signals"
if ($Remove) { Remove-Item -Recurse -Force $scenario -Confirm:$false -ErrorAction SilentlyContinue; "Removed $scenario"; exit 0 }
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $Every4a) {
  Set-Content -Path (Join-Path $scenario "every4a.lua") -Value ("return [==[" + (Get-Content $Every4a -Raw).Trim() + "]==]") -Encoding utf8NoBOM
} else { "Not found: $Every4a (case 6c will be skipped)" | Write-Warning; Remove-Item (Join-Path $scenario "every4a.lua") -ErrorAction SilentlyContinue }
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-m5-signals" -PassThru
if (-not $Check) { "Started the signals session. Close the game when the blueprint is saved in your library."; exit 0 }
$deadline = (Get-Date).AddSeconds(300)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) early."; break } }
Start-Sleep -Seconds 3
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\results.txt") { Select-String -Path "$out\results.txt" -Pattern "^ERR" | ForEach-Object { $_.Line }; "Results: $out\results.txt" } else { "No results. See $env:APPDATA\Factorio\factorio-current.log" }
