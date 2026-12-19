# 🛠️ Build Guide

Everything builds and tests on the **GitHub Heavy Runner** (`.github/workflows/build.yml`, `windows-latest`, .NET 10 LTS). Local builds work too but CI is the source of truth.

## 📋 Prerequisites

- Windows 10/11 x64
- .NET 10 SDK (see `global.json`)
- Internet only for the first `dotnet restore` (NuGet) and, for the installer, the WiX tool + extensions

## 🔨 One-liners

```powershell
# Restore + build everything (Release)
./scripts/Build.ps1

# Run the full test suite (unit, engine, integration, device, UI)
./scripts/Run-Tests.ps1

# Produce dist/PICXY-PAD-Portable-x64.zip (self-contained, spec §29)
./installer/Package-Portable.ps1

# Produce dist/PICXY-PAD-Setup-x64.exe (WiX 5.0.2, spec §30)
./installer/Package-Installer.ps1
```

## 🧪 Test projects

| Project | What it covers |
|---|---|
| `PICXY.Pad.UnitTests` | Core models, settings, stores, resource parity |
| `PICXY.Pad.EngineTests` | Pipeline, mapping, macros, routing, performance budget |
| `PICXY.Pad.IntegrationTests` | End-to-end session flows with simulated devices |
| `PICXY.Pad.DeviceTests` | Report parsers against crafted byte layouts (honesty: fixtures, not hardware) |
| `PICXY.Pad.UI.Tests` | Design tokens, localization, static XAML resources |

## 📦 CI pipeline

1. **build-test** — restore → build → all five test suites → upload results/build output.
2. **package** (only after `build-test` is green) — portable zip → WiX installer → extract the zip on a clean directory and assert `--self-test` exits `0` → upload `release-artifacts` (`PICXY-PAD-Portable-x64.zip`, `PICXY-PAD-Setup-x64.exe`, `SHA256SUMS.txt`).

## ⚠️ Notes

- The app targets `net10.0-windows10.0.19041.0` (WinUI 3); `PICXY.Pad.Virtual` and a few libraries stay on plain `net10.0`.
- WiX is **pinned to 5.0.2** — v7 requires accepting the OSMF EULA (decision TD-008).
- `TreatWarningsAsErrors` is `false` by design; CI still fails on any error and on any failing test.
