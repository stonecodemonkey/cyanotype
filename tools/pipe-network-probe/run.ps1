# Dev tool: which connections share a pipeline (docs/pipe-network.md), unattended: makes a new map in -Work and runs the
# probe mod on it in Factorio's benchmark mode (no window, never saves), with only the game's own mods.
#   run.ps1 -Work DIR      DIR: an empty folder outside the repo. Close Factorio first.
param([Parameter(Mandatory)][string]$Work,
  [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe")
$ErrorActionPreference = "Stop"
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is running; close it first."; exit 1 }
$out = "$env:APPDATA\Factorio\script-output\bpd-pipe-probe\results.json"
if (Test-Path $out) { Remove-Item $out -Confirm:$false }
$mods = New-Item -ItemType Directory -Force "$Work\mods"
New-Item -ItemType Directory -Force "$mods\bpd-pipe-probe" | Out-Null
Copy-Item "$PSScriptRoot\mod\*" "$mods\bpd-pipe-probe" -Force # over an earlier copy, not inside it
$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
function Run($name, $arguments) {
  $p = Start-Process $Factorio -PassThru -WindowStyle Hidden -RedirectStandardOutput "$Work\$name.log" -ArgumentList ($arguments + @("--mod-directory", "`"$mods`"", "--disable-audio"))
  if (-not $p.WaitForExit(55000)) { Stop-Process -Id $p.Id -Confirm:$false; "The game took too long ($name) and was stopped." }
}
Run "create" @("--create", "`"$Work\map.zip`"")
Run "probe" @("--benchmark", "`"$Work\map.zip`"", "--benchmark-ticks", "5", "--benchmark-runs", "1")
if (Test-Path $out) { Move-Item $out "$Work\results.json" -Force; "Results: $Work\results.json" } else { "No results:"; Get-Content "$Work\probe.log" -Tail 15 }
