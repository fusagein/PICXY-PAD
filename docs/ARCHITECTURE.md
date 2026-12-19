# 🏛️ PICXY PAD — Architecture

**Status:** Phase 0 · **Last updated:** 2026-12-18

---

## 1. Principles

1. **Correctness first.** Reliable functionality before everything else.
2. **Deterministic input path.** Low latency, bounded work, no UI coupling.
3. **Strict dependency direction.** Dependencies point inward toward Core.
4. **Interface-driven hardware.** No low-level API ever leaks to the UI.
5. **Fail gracefully.** Optional backends degrade; they never crash the app.
6. **Honest capability model.** Unsupported features are hidden or labeled, never faked.

## 2. Solution Structure

```text
PICXY-PAD/
├── PICXY-PAD.sln
├── src/
│   ├── PICXY.Pad.App/            # WinUI 3 shell, views, viewmodels, themes, navigation
│   ├── PICXY.Pad.Core/           # Models, interfaces, events, configuration (no deps)
│   ├── PICXY.Pad.Engine/         # Input pipeline: normalize → map → macro → output
│   ├── PICXY.Pad.Devices/        # Discovery, HID/USB/Bluetooth, device providers
│   ├── PICXY.Pad.Virtual/        # Virtual controller backends + output routing
│   ├── PICXY.Pad.Profiles/       # Profile models, storage, import/export, migration
│   ├── PICXY.Pad.Games/          # Process detection, auto-profiles
│   ├── PICXY.Pad.Drivers/        # Component detect/install/verify/recover
│   ├── PICXY.Pad.Diagnostics/    # Health checks, logging, reports, perf
│   └── PICXY.Pad.Infrastructure/ # Persistence, IPC, security, platform helpers
├── tests/
│   ├── PICXY.Pad.UnitTests/
│   ├── PICXY.Pad.IntegrationTests/
│   ├── PICXY.Pad.EngineTests/
│   ├── PICXY.Pad.DeviceTests/
│   └── PICXY.Pad.UI.Tests/
├── installer/                    # WiX, Portable packaging, offline payload
├── scripts/                      # Build.ps1, Publish.ps1, Run-Tests.ps1, ...
└── docs/
```

## 3. Dependency Direction

```text
App ──► Engine ──► Core ◄── Devices
 │        │                 ▲
 │        ▼                 │
 │     Virtual ─────────────┤
 │        │                 │
 ├──── Profiles ────────────┤
 ├──── Games ───────────────┤
 ├──── Drivers ─────────────┤
 ├──── Diagnostics ─────────┤
 └──── Infrastructure ──────┘
```

**Rules:**
- `Core` depends on nothing (pure models + interfaces).
- `Engine` depends only on `Core`.
- `App` never references `Devices`, `Virtual`, or native APIs directly — only through `Core` interfaces.
- Cross-cutting concerns (logging, persistence) live in `Infrastructure` behind `Core` interfaces.

## 4. Input Processing Pipeline

```text
Physical Controller
  → Device Provider          (PICXY.Pad.Devices)
  → Raw Input State          (snapshot, struct-based)
  → Normalization            (axis range, button debouncing)
  → Deadzone & Sensitivity   (per-stick, per-trigger)
  → Button Mapping           (physical → virtual/keyboard/mouse)
  → Macro Evaluation         (deterministic scheduler)
  → Profile Rules            (hold/toggle/threshold conditions)
  → Motion & Touchpad        (gyro → right stick; touch → mouse/stick + tap-click)
  → Output Combination       (merge into final output state)
  → Virtual Controller Backend (PICXY.Pad.Virtual)
```

### Threading model

| Thread | Responsibility |
|---|---|
| UI thread (WinUI) | Rendering only. Never polls devices. |
| Input worker (dedicated) | Runs the pipeline at the configured frequency. |
| Device watcher | Plug/unplug notifications, reconnect orchestration. |
| Macro scheduler | Timed action dispatch; shares the input worker tick. |

**Hard rules:**
- No file/network I/O in the input loop.
- No unbounded queues; no busy-wait; minimal per-cycle allocation.
- Guaranteed **button-release** on cancellation, disconnect, and shutdown.
- Feedback-loop guard: virtual device output is never re-ingested as physical input.

## 5. Key Abstractions (Core interfaces)

```csharp
// Device side
IDeviceProvider          // enumerates + opens physical controllers
IDeviceSnapshotSource    // produces raw state snapshots per tick
IDeviceCapabilities      // honest capability model per device

// Engine side
IInputProcessor          // runs one pipeline tick
IMacroScheduler          // deterministic, cancellable macros
IProfileResolver         // resolves active profile (manual/game/default)

// Output side
IVirtualControllerBackend // create/remove/status of virtual devices
IVirtualController        // per-device output surface
IDuplicateInputFilter     // optional physical-device hiding (recovery-safe)
```

The backend abstraction keeps the app **permanently decoupled** from any single virtual-controller SDK (ViGEmBus is retired; HIDMaestro is under evaluation).

## 6. Data & Persistence

- **JSON** for configuration, profiles, themes (versioned schemas, atomic writes, automatic backups).
- **SQLite** only if game-library/device-history queries materially benefit (decision pending in Phase 4).
- Portable Edition: data beside the executable (`Portable.mode` marker).
- Installer Edition: per-user `%LOCALAPPDATA%\PICXY PAD\`.
- Imported profiles are **validated data only** — never executed.

## 7. UI Architecture

- **WinUI 3 / Windows App SDK**, XAML, MVVM (`CommunityToolkit.Mvvm`).
- Centralized **design tokens** (colors, spacing, radii, typography, animation timing). No hardcoded accent colors.
- Page-per-module navigation with loading / empty / error / success states.
- Theme engine (Dark, AMOLED, Light, Custom) rebinds tokens at runtime; theme changes can never affect engine processing.
- Localization via resource files: English (default) + Persian (RTL).

## 8. Security & Driver Posture

- Least privilege; the regular UI and engine never run as Administrator permanently.
- Never: disable Secure Boot, enable test-signing, disable signature enforcement, install unsigned drivers, inject into games, bypass anti-cheat.
- Driver operations require explicit consent, verification (publisher, signature, hash, arch, OS), and a rollback path.
- Duplicate-input filtering is opt-in, scoped to one device, with an emergency unhide and safe recovery after crashes.

## 9. Diagnostics & Performance

- Measured (never fabricated): CPU, memory, processing duration, update frequency, missed cycles, reconnect events.
- Structured logging with bounded files; serial numbers redacted in exported reports.
- Visual refresh rate is decoupled from input processing rate.
- `DiagnosticsRunner` (PICXY.Pad.Diagnostics): settings/profile-store loads, en↔fa resource parity, a **measured** engine micro-benchmark (µs/tick over 20k synthetic ticks), virtual-backend status, provider load, log inventory — surfaced in the Diagnostics page with JSON export.

## 10. Packaging

| Edition | Artifact | Notes |
|---|---|---|
| Portable | `PICXY-PAD-Portable-x64.zip` | .NET + Windows App SDK **self-contained**, spec §29 layout, `Portable.mode` marker (AppPaths switches data beside the exe), `Licenses/` (MIT + third-party notices) |
| Installer | `PICXY-PAD-Setup-x64.exe` | WiX 5.0.2: per-user MSI (license → dir → ready, Start Menu + optional desktop shortcut, MajorUpgrade) in a Burn bundle; offline — no payload downloads |

Built by `installer/Package-Portable.ps1` / `installer/Package-Installer.ps1` in the CI `package` job (runs only after the full test suite is green), which also extracts the zip on a clean directory and asserts the windowless `--self-test` exits 0. `SHA256SUMS.txt` ships with the artifacts.

Both editions share the same application core — they are not separate products. No driver payload is bundled (TD-005); the limitation is stated in the app (Drivers page) and in `THIRD-PARTY-NOTICES.txt`.
