# 🧪 PICXY PAD — Run the full test suite
# Runs every test project and writes TRX results to TestResults/.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$results = Join-Path $root "TestResults"
New-Item -ItemType Directory -Force -Path $results | Out-Null

$projects = @(
    "tests/PICXY.Pad.UnitTests",
    "tests/PICXY.Pad.EngineTests",
    "tests/PICXY.Pad.IntegrationTests",
    "tests/PICXY.Pad.DeviceTests",
    "tests/PICXY.Pad.UI.Tests"
)

$failed = @()
foreach ($p in $projects) {
    Write-Host "🧪 Running $p..." -ForegroundColor Cyan
    dotnet test (Join-Path $root $p) -c Release `
        --logger "trx;LogFileName=$(Split-Path $p -Leaf).trx" `
        --results-directory $results
    if ($LASTEXITCODE -ne 0) { $failed += $p }
}

if ($failed.Count -gt 0) {
    Write-Host "❌ Failed: $($failed -join ', ')" -ForegroundColor Red
    exit 1
}
Write-Host "✅ All tests passed." -ForegroundColor Green
