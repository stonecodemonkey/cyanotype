# Dev tool: exports the user's whole "My blueprints" library from Factorio as blueprint strings.
# Installs control.lua as the bpd-library-export scenario, starts Factorio on it, waits for
# script-output\bpd-library\done.txt, stops the game it started, and prints the report.
# The strings land in %APPDATA%\Factorio\script-output\bpd-library\library.txt; import them with
#   Blueprint.App --import <that file> --library <library folder>
# Close Factorio first. SteamAppId makes factorio.exe start directly instead of restarting
# through Steam (which drops the command line).
param([string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe")
$scenario = "$env:APPDATA\Factorio\scenarios\bpd-library-export"
$out = "$env:APPDATA\Factorio\script-output\bpd-library"
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is already running; close it first."; exit 1 }
New-Item -ItemType Directory -Force $scenario | Out-Null
Copy-Item (Join-Path $PSScriptRoot "control.lua") $scenario -Force
if (Test-Path $out) { Remove-Item -Recurse -Force $out -Confirm:$false }
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process -FilePath $Factorio -ArgumentList "--load-scenario","bpd-library-export" -PassThru
$deadline = (Get-Date).AddSeconds(180)
while ((Get-Date) -lt $deadline -and -not (Test-Path "$out\done.txt")) { Start-Sleep -Seconds 2; if ($p.HasExited) { "Factorio exited ($($p.ExitCode)) before the export finished."; break } }
Start-Sleep -Seconds 2
# Close the game as a player would, so it finishes writing its caches; force it only if it won't.
if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null; $p.WaitForExit(30000) | Out-Null }
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Confirm:$false }
if (Test-Path "$out\report.txt") { Get-Content "$out\report.txt" } else { "No report: the export didn't run." }
