# 🔨 PICXY PAD — Release build script
# Reproducible build: restore → build (Release) → report.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

Write-Host "⚙️ Restoring packages..." -ForegroundColor Cyan
dotnet restore "$root/PICXY-PAD.sln"
if ($LASTEXITCODE -ne 0) { throw "Restore failed." }

Write-Host "🔨 Building Release..." -ForegroundColor Cyan
dotnet build "$root/PICXY-PAD.sln" -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

Write-Host "✅ Build succeeded." -ForegroundColor Green
