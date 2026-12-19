# PICXY PAD — Portable edition packager (spec §29).
# Produces: dist/PICXY-PAD-Portable-x64.zip (+ SHA-256 line in SHA256SUMS.txt)
# Runs on the GitHub Heavy Runner (windows-latest) and on any Windows machine
# with the .NET 10 SDK. Fully offline after `dotnet publish` restores once.
param(
    [string]$Configuration = "Release",
    [string]$Runtime       = "win-x64",
    [string]$OutDir        = ""
)
$ErrorActionPreference = "Stop"

$root = Resolve-Path (Join-Path $PSScriptRoot "..")
if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path $root "dist" }
$publish = Join-Path $OutDir "publish-portable"
$stage   = Join-Path $OutDir "PICXY-PAD-Portable"
$zip     = Join-Path $OutDir "PICXY-PAD-Portable-x64.zip"

Write-Host "[1/4] dotnet publish (self-contained .NET + self-contained Windows App SDK)"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
dotnet publish (Join-Path $root "src/PICXY.Pad.App/PICXY.Pad.App.csproj") `
    -c $Configuration -r $Runtime --self-contained true `
    -p:WindowsAppSDKSelfContained=true `
    -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

Write-Host "[2/4] stage spec-29 layout"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item -Path (Join-Path $publish "*") -Destination $stage -Recurse

foreach ($d in @("Profiles", "Themes", "Data", "Licenses", "Config", "Drivers")) {
    New-Item -ItemType Directory -Path (Join-Path $stage $d) -Force | Out-Null
}

# Portable marker consumed by AppPaths (data lives beside the executable).
Set-Content -Path (Join-Path $stage "Portable.mode") -Value `
    "PICXY PAD Portable mode. User data is stored in .\Data next to this file." -Encoding utf8

# License payload (product + third-party notices).
Copy-Item (Join-Path $root "LICENSE") (Join-Path $stage "Licenses") -ErrorAction Stop
Copy-Item (Join-Path $root "THIRD-PARTY-NOTICES.txt") $stage -ErrorAction Stop
Copy-Item (Join-Path $root "THIRD-PARTY-NOTICES.txt") (Join-Path $stage "Licenses") -ErrorAction Stop

Write-Host "[3/4] compress to PICXY-PAD-Portable-x64.zip"
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal

Write-Host "[4/4] SHA-256"
$hash = (Get-FileHash -Path $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$sumsPath = Join-Path $OutDir "SHA256SUMS.txt"
# Force array: Get-Content returns a bare string for single-line files, and
# "string + string" would concatenate instead of adding a line (observed in
# run 50487140166 — merged SHA256SUMS.txt).
$existing = @()
if (Test-Path $sumsPath) {
    $existing = @(Get-Content $sumsPath | Where-Object { $_ -notmatch "PICXY-PAD-Portable-x64\.zip$" })
}
(@($existing) + "$hash  PICXY-PAD-Portable-x64.zip") | Set-Content -Path $sumsPath -Encoding ascii

Write-Host "Portable edition ready:"
Write-Host "  $zip"
Write-Host "  SHA-256: $hash"
