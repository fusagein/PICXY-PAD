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

## TD-005 — Virtual controller backend 🔍

**Retired:** ViGEmBus — retired, do not build around it.

**Candidate:** [HIDMaestro](https://github.com/hifihedgehog/HIDMaestro) — evaluate before integration:
- [ ] Current SDK/API surface
- [ ] License & redistribution conditions
- [ ] Signing requirements
- [ ] Supported Windows versions & architectures
- [ ] Actual device capabilities exposed
- [ ] Pin tested release/commit + include license notices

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

## TD-008 — Installer technology ⏳

**Candidate:** WiX Toolset (verify current supported version at Phase 7). Fallback: MSIX/appx packaging if WiX constraints conflict with driver payload requirements.

---

## TD-009 — Localization ✅

**Decision:** Resource files, English default + Persian RTL. No hardcoded UI strings. Mirroring must not distort controller diagrams or technical values.

---

## TD-010 — Licensing (product) ⏳

**Decision pending.** Reference: other PICXY STUDIO repositories use GPL-3.0 / MIT / proprietary mixes. Choose after dependency audit (TD-011) so the product license is compatible with all bundled components.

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
