# Builds the release zip (docs/release-plan.md §1): Cyanotype.exe self-contained and single-file,
# with LICENSE.md and README.txt, into release\out\Cyanotype-VERSION-win-x64.zip (ignored by git).
# Dev only. Run from anywhere: pwsh tools\release\make-release.ps1
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path "$PSScriptRoot\..\.."
$project = "$repo\src\Blueprint.App\Blueprint.App.csproj"
$version = ([xml](Get-Content $project)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "No <Version> in $project" }

$out = "$repo\release\out"
$publish = "$out\publish"
$stage = "$out\Cyanotype-$version"
$zip = "$out\Cyanotype-$version-win-x64.zip"
Remove-Item $publish, $stage, $zip -Recurse -Force -ErrorAction SilentlyContinue

dotnet publish $project -c Release -r win-x64 --self-contained true -o $publish `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

New-Item -ItemType Directory $stage | Out-Null
Copy-Item "$publish\Cyanotype.exe" $stage
$extra = Get-ChildItem $publish | Where-Object Name -ne 'Cyanotype.exe'
if ($extra) { throw "publish left more than the exe: $($extra.Name -join ', ')" }
Copy-Item "$repo\LICENSE.md" $stage
(Get-Content "$PSScriptRoot\README.txt" -Raw).Replace('{VERSION}', $version) | Set-Content "$stage\README.txt" -NoNewline
Compress-Archive -Path "$stage\*" -DestinationPath $zip
$size = (Get-Item $zip).Length / 1MB
"Built $zip ({0:N1} MB); exe {1:N1} MB" -f $size, ((Get-Item "$stage\Cyanotype.exe").Length / 1MB)
