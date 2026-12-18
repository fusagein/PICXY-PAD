# 🗺️ PICXY PAD — Implementation Roadmap

**Status:** Phase 0 · **Last updated:** 2026-12-18
Rule: *Incremental delivery. Compile and test continuously. No giant untested dumps.*

---

## Phase 0 — Research & Architecture 🟡 In progress

- [x] Inspect repository and development environment
- [x] Verify CI runner capabilities (.NET 10 on windows-latest)
- [ ] Verify Windows versions and SDK availability
- [ ] Audit WinUI 3 deployment (unpackaged vs packaged)
- [ ] Evaluate SDL3 and GameInput (spike + record results)
- [ ] Audit HIDMaestro: SDK, license, signing, redistribution, capabilities
- [ ] Audit filtering candidate (HidHide or equivalent)
- [x] Create ARCHITECTURE.md
- [x] Create TECHNICAL-DECISIONS.md
- [x] Create DEPENDENCY-AUDIT.md
- [x] Create IMPLEMENTATION-ROADMAP.md
- [x] Create PRODUCT-SPEC.md
- [x] Create README.md

## Phase 1 — Foundation ⚪

- [ ] Solution and project structure (`PICXY-PAD.sln`, all `src/` + `tests/` projects)
- [ ] Native WinUI 3 app shell (MainWindow, navigation, page host)
- [ ] Navigation model: MAIN / ADVANCED / SYSTEM groups, working routing
- [ ] Design tokens (colors, spacing, radii, typography, animation timing)
- [ ] Theme engine: PICXY Dark / AMOLED / Light / Custom
- [ ] Localization infrastructure: EN default + Persian RTL
- [ ] Configuration service + structured logging
- [ ] Application lifecycle (startup, shutdown, single-instance, tray)
- [ ] CI build pipeline green on Heavy Runner

## Phase 2 — Device Management ⚪

- [ ] Discovery & identification (VID/PID, hardware ID, descriptors)
- [ ] USB/Bluetooth connection management + device-change notifications
- [ ] Connect/disconnect/reconnect handling
- [ ] Controllers page (list, alias, priority, slots, capabilities)
- [ ] Dashboard (status, primary controller card, battery, quick actions)
- [ ] Live input visualization + Input Monitor page

## Phase 3 — Processing Engine ⚪

- [ ] Input abstraction + device providers
- [ ] Normalization, deadzone, sensitivity stages
- [ ] Mapping pipeline (button, axis, output combination)
- [ ] Dedicated workers, timing model, cancellation, release-all guarantees
- [ ] Engine diagnostics: processing duration, frequency, missed cycles
- [ ] Engine test suite (unit + simulated providers)

## Phase 4 — Profiles & Mapping ⚪

- [ ] Mapping Studio (buttons, sticks, triggers, response-curve editor)
- [ ] Profile CRUD + versioned JSON persistence + atomic saves
- [ ] Import/export/backup/validation/migration
- [ ] Calibration & drift diagnostics
- [ ] Macro editor + deterministic scheduler + Stop/Release All
- [ ] Game Library + automatic profile switching (process-based)

## Phase 5 — Virtual Controller ⚪

- [ ] Backend adapter against verified backend (TD-005 outcome)
- [ ] Virtual device lifecycle, slots, output routing
- [ ] Feedback-loop prevention
- [ ] Duplicate-input prevention + emergency unhide + crash recovery

## Phase 6 — Advanced Features ⚪

- [ ] Motion & gyroscope (sensitivity, calibration, gyro-to-stick/mouse)
- [ ] Touchpad (mouse/stick, gestures, sensitivity)
- [ ] Haptics, lighting, adaptive triggers (supported devices only)
- [ ] Diagnostics Center (quick/full diagnosis, export, logs)

## Phase 7 — Drivers & Offline Deployment ⚪

- [ ] Driver & Components Center (detect/verify/install/repair/remove/rollback)
- [ ] Portable publishing (`PICXY-PAD-Portable-x64.zip`)
- [ ] Full offline installer (`PICXY-PAD-Setup-x64.exe`, WiX)
- [ ] Complete dependency audit + license bundle
- [ ] Clean-machine offline installation tests

## Phase 8 — QA & Release ⚪

- [ ] Full automated test suite executed on CI
- [ ] Real hardware test matrix (DS4, DualSense, Xbox, Switch Pro, generic HID)
- [ ] Performance profiling (idle/active CPU, memory, latency)
- [ ] Security review + memory-leak investigation
- [ ] UI polish, accessibility pass, RTL verification
- [ ] Documentation complete + release artifacts + SHA-256 checksums

---

## 🚧 Known Blockers

| Blocker | Phase | Resolution needed |
|---|---|---|
| HIDMaestro license/redistribution not yet verified | 0, 5 | Manual repo audit |
| Real hardware unavailable in CI | 2, 3, 8 | Simulated providers + labeled results; local hardware sessions |
| Product license undecided (TD-010) | 7 | PICXY STUDIO decision after dependency audit |
