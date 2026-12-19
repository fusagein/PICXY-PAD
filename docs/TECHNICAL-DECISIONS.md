# 🧭 PICXY PAD — Technical Decisions

**Status:** Phase 0 · **Last updated:** 2026-12-18
Legend: ✅ Decided · 🔍 Under evaluation · ⏳ Pending

---

## TD-001 — UI framework ✅

**Decision:** WinUI 3 + Windows App SDK, native XAML, MVVM with `CommunityToolkit.Mvvm`.

**Why:** Requirement — genuinely native Windows UI. Electron/HTML/WebView shells are prohibited. WinUI 3 is the current Microsoft-recommended native desktop stack with Fluent Design support.

**Rejected:** Electron, WebView2-hosted UI, WPF (older visual model), MAUI (not desktop-first for this use case).

---

## TD-002 — Runtime ✅

**Decision:** C# on .NET 10 LTS (verify exact GA/support status at implementation start; fall back to .NET 9 LTS if .NET 10 is not yet verified stable).

**Why:** Requirement prefers .NET 10 LTS. CI already provisions `10.0.x`.

---

## TD-003 — Architecture pattern ✅

**Decision:** Modular multi-project solution, strict inward dependency direction, interface-driven hardware backends, DI throughout, dedicated input worker threads.

**Details:** See [ARCHITECTURE.md](ARCHITECTURE.md).

---

## TD-004 — General controller input backend 🔍

**Candidates:**
1. **SDL3** — broad device coverage, active maintenance; evaluate license (zlib/libpng), Windows HID behavior, size.
2. **Microsoft GameInput** — native Windows API, modern; evaluate coverage of DualShock/DualSense/Switch devices and redistribution terms.
3. **Windows HID APIs** — mandatory baseline for enumeration and vendor-specific reports.
4. **Raw Input** — diagnostics and appropriate input paths only.

**Approach:** Generic input and vendor-specific features are **separate providers** behind one abstraction. Decision recorded after Phase 0 spike tests on real hardware.

---

## TD-005 — Virtual controller backend ✅ Audited (Phase 5)

**Retired:** ViGEmBus — retired, do not build around it.

**Candidate:** [HIDMaestro](https://github.com/hifihedgehog/HIDMaestro) — evaluation results (2026-12-19):
- [x] Current SDK/API surface — documented: `HMContext` → `CreateController(profile)` → `SubmitState(HMGamepadState)`; .NET 10 SDK, 344 device profiles
- [x] License & redistribution conditions — **MIT verified** from the repository `LICENSE` file (GitHub reports `NOASSERTION` only because of an added epigraph; the grant text is standard MIT). Redistribution requires keeping the copyright + permission notice.
- [ ] Signing requirements — x64: UMDF2 driver signed with a locally trusted self-signed certificate (no EV, no testsigning); ARM64: usbip-win2 kernel driver. Not verifiable on CI.
- [ ] Supported Windows versions & architectures — claims x64 + ARM64; not machine-verified in this environment.
- [x] Actual device capabilities exposed — gamepad/keyboard/mouse/touchpad HID with VID/PID cloning, XInput/DirectInput/WGI visibility.
- [ ] Pin tested release/commit + include license notices — deferred to integration; MIT notice is mandatory in any bundle.

**Integration outcome (Phase 5):** no NuGet package exists; building the SDK needs the VS2022+WDK native toolchain and the driver must be installed with elevation on the target machine — neither can be honestly verified on CI, and the spec forbids claiming untested features. Shipped instead:
- Full app-side `VirtualControllerService` (slots ×4, lifecycle, engine→virtual routing, feedback-loop guard, duplicate-input prevention, atomic crash recovery, emergency release) — unit-tested.
- `SimulatedVirtualBackend` — deterministic, clearly labeled simulation (never a real Windows device).
- `UnconfiguredBackend` remains the honest default: status `NotInstalled`, attach refused with an explanation.
- Adapter integration stays pending a signed-install design; the `IVirtualControllerBackend` abstraction keeps the app decoupled from any SDK.

**Constraint:** `IVirtualControllerBackend` abstraction keeps the app replaceable — no permanent coupling to one SDK.

---

## TD-006 — Duplicate-input filtering 🔍

**Candidate:** HidHide or equivalent maintained filtering solution.

**Evaluate:** current license, API, compatibility, security behavior, install requirements, recovery behavior.

**Safety gate:** If a reliable recovery path cannot be implemented → filtering stays **disabled by default**. Filtering never activates before virtual output initializes successfully.

---

## TD-007 — Persistence ✅

**Decision:** Versioned JSON for configuration, profiles, and themes. SQLite only if game-library queries materially benefit (revisit in Phase 4).

**Rules:** Strict schema validation, atomic writes, automatic backups, corruption detection, safe migration. Portable mode stores data beside the executable.

---

## TD-008 — Installer technology ✅

**Decision:** WiX Toolset **5.0.2** (pinned) via `dotnet tool`, built on the CI Heavy Runner by `installer/Package-Installer.ps1`: per-user MSI (WixUI_InstallDir: license → directory → ready) wrapped in a Burn bootstrapper producing `PICXY-PAD-Setup-x64.exe`. Extensions (`WixToolset.UI.wixext`, `WixToolset.BootstrapperApplications.wixext`) pinned to the same version.

**Why not v7:** WiX v7 requires accepting the Open Source Maintenance Fee EULA (WIX7015) — we do not accept legal terms on the user's behalf. v5 is the current supported pre-OSMF line. Fallback considered: MSIX (rejected — spec asks for a classic setup workflow with license/shortcuts/startup options).

---

## TD-009 — Localization ✅

**Decision:** Resource files, English default + Persian RTL. No hardcoded UI strings. Mirroring must not distort controller diagrams or technical values.

---

## TD-010 — Licensing (product) ✅

**Decision:** **MIT**, Copyright (c) 2026 PICXY STUDIO — chosen by PICXY STUDIO after the dependency audit (TD-011): every bundled component (.NET, Windows App SDK, DI, CommunityToolkit.Mvvm) is MIT, so redistribution is unencumbered. Shown in `LICENSE`, the installer license step (RTF generated from LICENSE at build time), and the Portable edition's `Licenses/` folder. `THIRD-PARTY-NOTICES.txt` carries the component texts.

---

## TD-011 — Dependency policy ✅

Every bundled dependency must pass: exact version identified · license permits redistribution · architecture/OS verified · notices included · hashes recorded · offline deployment tested. No mandatory download at first launch or during normal operation.

See [DEPENDENCY-AUDIT.md](DEPENDENCY-AUDIT.md).

---

## TD-012 — Anti-cheat / game integrity ✅

**Decision:** Process-based game detection only. No DLL injection, no memory reading/writing, no executable modification, no anti-cheat bypass — ever.

---

## TD-013 — Elevation model ✅

**Decision:** Normal UI/engine runs as standard user. Administrator elevation requested only per-operation (driver install/repair/remove), never as a permanent service.

---

## TD-014 — Input-report layouts & motion/touch handling (Phase 6) ✅

**Decision:** Sony layouts are parsed from primary community/kernel sources, stored as **raw counts**, and labelled fixture-tested-but-not-hardware-verified:

- **DualShock 4**: Bluetooth header is **+2** (Linux hid-sony: "header is 2 bytes longer"; Swift ds4mac `bluetoothOffset = 2`). Analog triggers read bytes **[8]/[9]** (ds4drv real-hardware + hid-playstation documentation) — the previous parser was off-by-one and read R2/timestamp. Gyro **13-18**, accel **19-24** (i16 LE, ViGEmBus dump confirms gyro X at 13). Touch finger 1 at **35-42**: contact byte MSB **0 = touching**, 12-bit packed x/y, pad space 1920×942.
- **DualSense/Edge (PIDs 0x0CE6/0x0DF2)**: own branch — triggers [5]/[6], buttons [8]-[11], gyro [16]-[21], accel [22]-[27], touch [33]-[36] (4-byte finger: contact/id, x lo, x-hi|y-lo, y-hi; pad space 1920×1080). Bluetooth +1 header (report 0x31). Scales (documented on `ControllerState`): DualSense 1024 counts/(°/s), 8192 counts/g; DS4 ≈16.384 counts/(°/s) — **parsed as raw counts**, no scaling in the parser.
- **Gyro → stick** adds yaw (Z) and pitch (X) to the right stick after mapping; **touch → mouse** emits per-tick relative deltas with tap-click (release <250 ms, travel <3% of pad → 80 ms left-click pulse); touch → right stick overrides while a finger is down.
- **Haptics**: no verified HID output-report path exists in this build → honest NOT-IMPLEMENTED page, no test-rumble button (§40: no dead controls).

**Why:** the original parser offsets were self-consistent with synthetic fixtures but disagreed with every hardware-derived source; raw counts avoid inventing scale factors we cannot verify without devices.

**Alternatives considered:** parse scaled °/s directly (rejected — DS4 scale not verified); single layout for both Sony families (rejected — hid-playstation documents different bodies); ship a rumble test button anyway (rejected — would be fake).

## TD-015 — Release engineering: windowless self-test & test-host constraint (Phase 8) ✅

**Decision:**

1. **`--self-test` runs windowless through a custom `Program.Main`** (`DISABLE_XAML_GENERATED_MAIN`). The self-test performs bootstrap → portable-path detection → settings/profile/resolver loads, writes `selftest.log`, exits 0/1. The in-App `--self-test` path was removed after it crashed with `0xC00000FD` (stack overflow) inside the WinUI launch path on the CI runner. CI extracts the portable zip on a clean directory and asserts exit 0 before the installer is built.
2. **WiX Toolset stays pinned to 5.0.2** — v7 triggers the OSMF EULA prompt (WIX7015), which we must not accept on the user's behalf; extensions pinned to the same version, plain `5.0.2` (metadata suffix breaks restore).
3. **UI tests must not reference `PICXY.Pad.App` types.** Any test whose signature loads the App assembly triggers the WinAppSDK module initializer inside the bare `dotnet test` host, which deadlocks test startup (observed: three consecutive 28-minute UI-step hangs; removing the referencing test fixed it immediately — run 50487140166). UI.Tests therefore stays a pure static-analysis suite (theme XML, resw parity); behavioural tests live in Unit/Engine/Integration/Device projects. Language-switch behaviour needs a WinAppSDK-aware host before it can be tested at UI level (follow-up).
4. **`SHA256SUMS.txt` assembly casts `Get-Content` to an array** — a single-line file yields a bare string and `+` concatenates instead of appending a line (produced a merged sums file in run 50487140166; fixed in both packaging scripts, values verified manually).

**Why:** honest, CI-enforceable release gates beat in-app self-tests that depend on the UI stack; the test-host rule is empirical (three hangs + one clean control run).

**Alternatives considered:** self-test inside the running app (rejected — crashes in WinUI path on runner); accept WiX 7 EULA (rejected — TD-004/TD-008, consent required); give UI tests a XAML test host (follow-up, not blocking release).
