# Dev tool: the done check of docs/world-export.md §7, step 5, unattended. Makes the designer's blueprint from the last
# export, copies the save, and runs the copy for a few ticks in Factorio's benchmark mode (no window, never saves) with
# copies of the user's mods and the check mod. Then compare.py judges the results.
#   run.ps1 -Save C:\...\saves\NAME.zip -Work DIR      DIR: an empty folder outside the repo (it gets the save's names)
# Close Factorio first. The user's save, mods folder and settings are only read.
param([Parameter(Mandatory)][string]$Save, [Parameter(Mandatory)][string]$Work,
  [string]$Factorio = "C:\Program Files (x86)\Steam\steamapps\common\Factorio\bin\x64\factorio.exe")
$ErrorActionPreference = "Stop"
if (Get-Process factorio -ErrorAction SilentlyContinue) { "Factorio is running; close it first."; exit 1 }
if (Test-Path $Work) { if (Get-ChildItem $Work) { "$Work is not empty."; exit 1 } } else { New-Item -ItemType Directory $Work | Out-Null }
$user = "$env:APPDATA\Factorio"
$out = "$user\script-output\bpd-world-done-check\results.json"
if (Test-Path $out) { Remove-Item $out -Confirm:$false }

$env:BPD_WORLD_CHECK = "$Work\blueprint.txt"
dotnet test "$PSScriptRoot\..\..\tests\Blueprint.GameData.Tests" --no-build --filter "FullyQualifiedName~WorldExportGameCheck" | Select-Object -Last 1
Remove-Item Env:BPD_WORLD_CHECK
if (-not (Test-Path "$Work\blueprint.txt")) { "No blueprint was made."; exit 1 }

Copy-Item $Save "$Work\copy.zip"
$mods = New-Item -ItemType Directory "$Work\mods"
$list = Get-Content -Raw "$user\mods\mod-list.json" | ConvertFrom-Json
foreach ($name in ($list.mods | Where-Object enabled).name) {
  Get-ChildItem "$user\mods" | Where-Object { $_.Name -eq $name -or $_.Name -like "${name}_*" } | ForEach-Object {
    # A linked folder's contents, never the link
    if ($_.PSIsContainer) { Copy-Item "$($_.FullName)\*" (New-Item -ItemType Directory "$mods\$($_.Name)") -Recurse } else { Copy-Item $_.FullName $mods }
  }
}
Copy-Item "$user\mods\mod-settings.dat" $mods
$list.mods += [pscustomobject]@{ name = "bpd-world-done-check"; enabled = $true }
$list | ConvertTo-Json -Depth 5 | Set-Content "$mods\mod-list.json" -Encoding utf8NoBOM
Copy-Item "$PSScriptRoot\mod" "$mods\bpd-world-done-check" -Recurse
Set-Content "$mods\bpd-world-done-check\bp.lua" "return [==[$((Get-Content -Raw "$Work\blueprint.txt").Trim())]==]" -Encoding utf8NoBOM

$env:SteamAppId = "427520"; $env:SteamGameId = "427520"
$p = Start-Process $Factorio -PassThru -WindowStyle Hidden -RedirectStandardOutput "$Work\game.log" -ArgumentList `
  "--benchmark", "`"$Work\copy.zip`"", "--benchmark-ticks", "20", "--benchmark-runs", "1", "--mod-directory", "`"$mods`"", "--disable-audio"
if (-not $p.WaitForExit(100000)) { Stop-Process -Id $p.Id -Confirm:$false; "The game took too long and was stopped." }
if (-not (Test-Path $out)) { "No results. The end of the game's log:"; Get-Content "$Work\game.log" -Tail 15; exit 1 }
Copy-Item $out "$Work\results.json"
python -I "$PSScriptRoot\compare.py" $Work
