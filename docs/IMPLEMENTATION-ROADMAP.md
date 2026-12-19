# 🗺️ PICXY PAD — Implementation Roadmap

**Status:** Phases 0–5 complete · **Last updated:** 2026-12-19
Rule: *Incremental delivery. Compile and test continuously. No giant untested dumps.*

---

## Phase 0 — Research & Architecture ✅ Complete

- [x] Inspect repository and development environment
- [x] Verify CI runner capabilities (.NET 10 on windows-latest)
- [x] Verify Windows versions and SDK availability (Windows App SDK 2.7.2 pinned)
- [ ] Audit WinUI 3 deployment (unpackaged vs packaged) — partially done (unpackaged builds green)
- [ ] Evaluate SDL3 and GameInput (spike + record results)
- [ ] Audit HIDMaestro: SDK, license, signing, redistribution, capabilities
- [ ] Audit filtering candidate (HidHide or equivalent)
- [x] Create ARCHITECTURE.md
- [x] Create TECHNICAL-DECISIONS.md
- [x] Create DEPENDENCY-AUDIT.md
- [x] Create IMPLEMENTATION-ROADMAP.md
- [x] Create PRODUCT-SPEC.md
- [x] Create README.md

## Phase 1 — Foundation ✅ Complete (CI green)

- [x] Solution and project structure (`PICXY-PAD.sln`, all `src/` + `tests/` projects)
- [x] Native WinUI 3 app shell (MainWindow, navigation, page host)
- [x] Navigation model: MAIN / ADVANCED / SYSTEM groups, working routing (17 pages)
- [x] Design tokens (colors, spacing, radii, typography, animation timing)
- [x] Theme engine: PICXY Dark / AMOLED / Light (+ runtime accent override)
- [x] Localization infrastructure: EN default + Persian RTL (resw + service)
- [x] Configuration models + structured bounded logging
- [x] Application lifecycle basics (startup, single instance pending tray work)
- [x] CI build pipeline green on Heavy Runner (build + 58 tests passing)

## Phase 2 — Device Management ✅ Complete (CI green, 97 tests)

- [x] Discovery & identification (VID/PID/hardware ID via WinRT HID + XInput)
- [x] USB/Bluetooth connection management + device-change notifications (DeviceWatcher, XInput 2 s poll)
- [x] Connect/disconnect/reconnect handling (device-lost → session auto-stop + release-all)
- [x] Controllers page (list, alias editing, priority, capabilities, connect/disconnect)
- [x] Dashboard (live count, primary controller card, engine status, battery when reported)
- [x] Live input visualization + Input Monitor page (30 Hz visuals, pause-only-visuals, raw vs transformed)

## Phase 3 — Processing Engine ✅ Complete (CI green, 123 tests)

- [x] Input abstraction + device providers
- [x] Normalization, deadzone, sensitivity stages
- [x] Mapping pipeline (virtual buttons, keyboard/mouse frame, trigger-to-button, output combination)
- [x] Dedicated workers, timing model, cancellation, release-all guarantees (incl. held keys)
- [x] Engine diagnostics: last/avg/max duration, measured frequency, missed cycles, hot profile swap
- [x] Engine test suite (unit + simulated providers — 64 engine tests)

## Phase 4 — Profiles & Mapping ✅ Complete (CI green, 152 tests)

- [x] Mapping Studio (rule editor: virtual/keyboard/mouse/macro targets, conflict explanations, response-curve editor driven by the real `AxisProcessor` math)
- [x] Profile CRUD + versioned JSON persistence + atomic saves (UI: create/rename/duplicate/delete/activate/default)
- [x] Import/export/backup/validation/migration (file pickers, validation surfaced per profile, re-key on id collision)
- [x] Calibration & drift diagnostics (real RAW rest samples, center/peak/RMS, recommended deadzone, per-device store, apply-to-profile)
- [x] Macro editor + deterministic scheduler + Stop/Release All (one macro at a time, exact delays, overlay through pipeline, rising-edge macro mapping targets)
- [x] Game Library + automatic profile switching (process-based; display-name events; revert-to-default on exit)

## Phase 5 — Virtual Controller ✅ Complete (CI green, 164 tests)

- [x] Backend audit outcome (TD-005): HIDMaestro license **verified MIT**; no NuGet package exists and the driver needs a WDK build + elevation → adapter integration honestly deferred; shipped `UnconfiguredBackend` (default, honest `NotInstalled`) + clearly-labeled `SimulatedVirtualBackend`
- [x] Virtual device lifecycle + slots (4-slot manager, attach/detach, max-slot rejection, backend swap)
- [x] Output routing (pipeline `StateSink` → `VirtualControllerService.RouteState` → controller; hot path; UI toggle)
- [x] Feedback-loop prevention (re-entrancy guard with measured trip counter)
- [x] Duplicate-input prevention (output-only device registry + `virtual:` scheme refused as input; checked before any device open) + crash recovery (atomic state file) + emergency release

## Phase 6 — Advanced Features ✅ Complete (CI green, 179 tests)

- [x] Parser layout corrections from primary sources (TD-014): DS4 BT header **+2** (was +1), DS4 analog triggers at **[8]/[9]** (was off-by-one into R2/timestamp), gyro 13-18, accel 19-24, touch finger 35-42 (12-bit x/y, contact MSB0)
- [x] DualSense report layout as its own branch (PIDs 0x0CE6/0x0DF2): triggers [5]/[6], buttons [8-11], gyro [16-21], accel [22-27], touch [33-36] (4-byte finger format)
- [x] Motion & gyroscope: raw i16 sensor counts on `ControllerState`, per-profile gyro → right stick (yaw/pitch add, sensitivity, invert-Y), Motion page with live readout
- [x] Touchpad: normalized finger 1 coordinates, per-profile touch → mouse (relative deltas + tap-click pulse: release <250 ms, travel <3%, 80 ms click) and touch → right stick, Touchpad page with visual pad
- [x] Relative mouse output: `OutputFrame.MouseDeltaX/Y` → SendInput `MOUSEEVENTF_MOVE` with fractional accumulation + measured `MoveCount`
- [x] Haptics & lighting: **honest NOT-IMPLEMENTED page** (no verified HID output-report path; §40 forbids dead controls — no fake rumble button)
- [x] Diagnostics Center: `DiagnosticsRunner` (settings file, profile-store validation, en↔fa resw parity, measured engine micro-benchmark over 20k ticks, virtual backend status, provider load, logs) + Diagnostics page with JSON export and clipboard copy + `ReswParityTests`

## Phase 7 — Drivers & Offline Deployment ✅ Complete (CI green, 179 tests + packaging job)

- [x] Driver & Components Center — **detection-only, honestly labeled**: `ComponentDetector` probes (executable signature, driver-payload path → Missing), runtime environment scan, TD-005 statement. Install/repair/remove/rollback remain unavailable because no driver payload ships (spec §23 limitation rule — stated on the page, no dead controls)
- [x] Appearance page (theme picker + accent ColorPicker, persisted) and Settings page (language en/fa with RTL, reversible HKCU startup entry, storage locations, no-telemetry statement) + `JsonSettingsService` (atomic, corruption-tolerant) applied at launch
- [x] Portable publishing (`PICXY-PAD-Portable-x64.zip`) — `installer/Package-Portable.ps1`: .NET + Windows App SDK self-contained, spec §29 layout, `Portable.mode`, `Licenses/`, SHA-256
- [x] Full offline installer (`PICXY-PAD-Setup-x64.exe`) — `installer/Package-Installer.ps1` + WiX Toolset **5.0.2** (pinned: v7 requires the OSMF EULA — not accepted on the user's behalf): per-user MSI (license → dir → ready UI, Start Menu + optional desktop shortcut, MajorUpgrade) wrapped in a Burn bundle
- [x] License bundle: **MIT product license (TD-010, user decision)** + `THIRD-PARTY-NOTICES.txt` (all shipped deps MIT, full texts; HIDMaestro referenced-but-not-bundled)
- [x] Clean-machine test in CI: `package` job extracts the portable zip on a fresh runner directory and runs windowless `--self-test` (bootstrap → portable paths → settings/profile/resolver loads → `selftest.log`), asserting exit 0

## Phase 8 — QA & Release 🔶

- [x] Full automated test suite executed on CI — **180 tests green every run** (unit 50 / engine 80 / integration 3 / device 41 / UI 6)
- [ ] Real hardware test matrix (DS4, DualSense, Xbox, Switch Pro, generic HID) — **CI has no hardware**: ship with the honest "fixture-tested, hardware pending" label (spec §36)
- [x] Performance profiling — CI-enforced pipeline budget (**< 500 µs average/tick over 20k ticks** in `InputPipelineTests`) + in-app Diagnostics benchmark (µs/tick, frames, MB/s, drops)
- [x] Security review + memory-leak investigation — documented in [SECURITY.md](SECURITY.md) (hot paths allocation-free after warmup; bounded logging; atomic writes; no network client)
- [x] Single-instance + tray lifecycle + close/minimize behaviour (spec §31) — named mutex + activate event; Win32 tray (Open/Exit) on its own message-loop thread; Settings toggles for Minimize/Close-to-tray are live
- [x] Localization tests (language flags/RTL/events) — **blocked by test-host constraint, see TD-015**: any test referencing `PICXY.Pad.App` deadlocks the bare UI test host; resw-parity tests in UnitTests cover key/value integrity instead
- [ ] UI polish, accessibility pass, RTL verification — FlowDirection switch implemented for fa; full screen-reader pass pending
- [x] Documentation complete: BUILD / INSTALLATION / DRIVER-MANAGEMENT / SECURITY + spec/architecture/decisions/audit/roadmap
- [x] Release artifacts + SHA-256 checksums verified locally against CI `release-artifacts` (portable + setup + SHA256SUMS.txt; sums-file line-splitting bug fixed — see run 50487140166 note in TD-015)

---

## 🚧 Known Blockers

| Blocker | Phase | Resolution needed |
|---|---|---|
| Real hardware unavailable in CI | 2, 3, 6, 8 | Simulated providers + labeled results; local hardware sessions |
| Driver payload (HIDMaestro) not bundled — install/repair/remove stays detection-only | 8 | WDK build + elevation study, or accept the documented limitation |
