# 🎮 PICXY PAD

> **Your Controller. Your Rules.**

**Publisher:** PICXY STUDIO
**Product:** PICXY PAD
**Target:** Native Windows 10/11 desktop application
**Distribution:** Portable Edition + Full Offline Installer Edition
**Primary language:** English · **Secondary language:** Persian (RTL)

---

## 📌 Overview

PICXY PAD is a next-generation, native Windows controller-management platform inspired by the practical functionality of DS4Windows, with a modern interface and a broader architecture. It detects, configures, remaps, calibrates, and routes physical game-controller input to supported virtual controllers.

This is **not** a visual mockup, a web application, or a superficial reskin. It is a real, professional, native WinUI 3 desktop product.

## ✨ Core Capabilities

- 🔌 Physical controller discovery and identification (USB + Bluetooth) — **HID + XInput implemented**
- 🔁 Multiple simultaneous controllers with reconnect handling (DeviceWatcher + XInput poll)
- 🎹 Button and axis remapping with conflict detection
- 🎚️ Analog stick and trigger tuning (deadzones, curves, sensitivity)
- 📁 Profile creation, assignment, import, export, and migration
- 🎮 Game detection and automatic profile switching (process-based, no injection)
- ⚡ Macro and button-combination engine (deterministic, cancellable)
- 📊 Live input monitoring and visualization
- 🎯 Calibration and drift diagnostics
- 🌀 Gyroscope, accelerometer, and touchpad configuration where supported
- 🔊 Vibration, lighting, and adaptive-trigger configuration where supported
- 🕹️ Virtual controller output through a verified, replaceable backend
- 🛡️ Safe duplicate-input prevention with emergency recovery
- 🧩 Driver and dependency management with signature verification
- 🔍 Diagnostics, recovery, logging, and performance monitoring

## 🖥️ Target Devices

| Family | Notes |
|---|---|
| Sony DualShock 4 | Full capability matrix documented |
| Sony DualSense / DualSense Edge | Motion, touchpad, haptics where supported |
| Xbox One / Series / Elite | Standard + supported advanced features |
| Nintendo Switch Pro / Joy-Con | Where supported |
| Generic HID controllers | Compatibility-tested third parties |

> ⚠️ A compatibility matrix in [docs/SUPPORTED-DEVICES.md](docs/SUPPORTED-DEVICES.md) distinguishes *detection*, *standard input*, and *full feature support*. Basic HID detection is never equated with full feature support.

## 🛠️ Technology Stack

- **Language:** C#
- **Runtime:** .NET 10 LTS
- **UI:** WinUI 3 + Windows App SDK (native XAML — no Electron, no WebView)
- **Architecture:** MVVM with CommunityToolkit.Mvvm, strict dependency injection
- **Input backends:** SDL3 (evaluated), Microsoft GameInput (evaluated), Windows HID APIs, Raw Input where appropriate
- **Virtual output:** Replaceable backend abstraction (HIDMaestro under evaluation — see [docs/DEPENDENCY-AUDIT.md](docs/DEPENDENCY-AUDIT.md))

## 📦 Editions

| Edition | Artifact | Description |
|---|---|---|
| 🧳 Portable | `PICXY-PAD-Portable-x64.zip` | No installation, self-contained, data beside executable |
| 📥 Full Offline Installer | `PICXY-PAD-Setup-x64.exe` | WiX-based, complete offline payload, repair & uninstall |

No mandatory internet access. No first-run downloads. Ever.

## 🚀 Build & Contribute

```powershell
# Build
./scripts/Build.ps1

# Test
./scripts/Run-Tests.ps1

# Package (produces dist/PICXY-PAD-Portable-x64.zip + dist/PICXY-PAD-Setup-x64.exe)
./installer/Package-Portable.ps1
./installer/Package-Installer.ps1
```

CI runs on the **Heavy Runner** (GitHub Actions, `windows-latest`, .NET 10 LTS) on every push to `main`.

## 📚 Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Technical Decisions](docs/TECHNICAL-DECISIONS.md)
- [Dependency Audit](docs/DEPENDENCY-AUDIT.md)
- [Implementation Roadmap](docs/IMPLEMENTATION-ROADMAP.md)
- [Product Specification](docs/PRODUCT-SPEC.md)
- [Build Guide](docs/BUILD.md) — *coming in Phase 1*
- [Installation](docs/INSTALLATION.md) — *coming in Phase 7*
- [Driver Management](docs/DRIVER-MANAGEMENT.md) — *coming in Phase 7*
- [Security](docs/SECURITY.md) — *coming in Phase 7*

## 📊 Project Status

| Phase | Name | Status |
|---|---|---|
| 0 | Research & Architecture | ✅ Complete |
| 1 | Foundation | ✅ Complete (CI green) |
| 2 | Device Management | ✅ Complete (CI green) |
| 3 | Processing Engine | ✅ Complete (CI green) |
| 4 | Profiles & Mapping | ✅ Complete (CI green) |
| 5 | Virtual Controller | ✅ Complete (CI green) |
| 6 | Advanced Features | ✅ Complete (CI green: build + 179 tests passing) |
| 7 | Drivers & Offline Deployment | ✅ Complete (CI green: build + 179 tests + packaging job: portable zip, WiX setup exe, clean-machine self-test) |
| 8 | QA & Release | ✅ Complete (CI green: build + 180 tests + packaging; tray/single-instance live; docs BUILD/INSTALLATION/DRIVER-MANAGEMENT/SECURITY; artifacts SHA-256 verified) |

> 🧾 **Honesty policy:** Implemented, simulated, untested, and unsupported functionality are always clearly distinguished. No feature is claimed unless it has been implemented and tested.

## 📄 License

License decision pending — see [docs/TECHNICAL-DECISIONS.md](docs/TECHNICAL-DECISIONS.md).

---

**PICXY PAD — Your Controller. Your Rules.** © PICXY STUDIO
