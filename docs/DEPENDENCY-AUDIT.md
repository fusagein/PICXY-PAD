# 🔍 PICXY PAD — Dependency Audit

**Status:** Phase 0 · **Last updated:** 2026-12-18
Rule: *No dependency ships without verified license, version, architecture, hash, and offline test.*

---

## 1. Runtime & Framework

| Dependency | Version | License | Redistribution | Status |
|---|---|---|---|---|
| .NET SDK / Runtime (self-contained) | 10.0.x LTS | MIT (runtime) | ✅ Yes | 🔍 Verify GA at build start |
| Windows App SDK (self-contained) | current stable | MIT | ✅ Yes | 🔍 Verify version pinning |

## 2. Input & Device Libraries

| Dependency | Purpose | License | Redistribution | Status |
|---|---|---|---|---|
| SDL3 | General controller input backend | zlib/libpng (verify) | ✅ Likely yes | 🔍 Evaluate (TD-004) |
| Microsoft GameInput | Native Windows input | Microsoft terms (verify redistributable) | ❓ | 🔍 Evaluate (TD-004) |
| Windows HID / Raw Input | Enumeration, low-level ops | OS-provided | N/A (system API) | ✅ Baseline |

## 3. Virtual Output & Filtering

| Dependency | Purpose | License | Redistribution | Status |
|---|---|---|---|---|
| HIDMaestro | Virtual controller backend | **MIT** (verified 2026-12-19 from repo LICENSE) | ✅ | ⏸️ Integration deferred — no NuGet package; driver needs WDK build + elevation (TD-005). Shipped: tested service + labeled simulated backend + honest unconfigured default. |
| ViGEmBus | *(retired — excluded)* | — | ❌ Do not bundle | ❌ Excluded |
| HidHide (or equivalent) | Duplicate-input filtering | Verify | ❓ | 🔍 Under evaluation (TD-006) |

**Evaluation checklist for HIDMaestro:** SDK/API surface · license & redistribution · signing requirements · supported Windows versions/architectures · actual device capabilities · pin tested commit · include license notices.

## 4. Build & Packaging Tools

| Dependency | Purpose | License | Status |
|---|---|---|---|
| WiX Toolset | Offline installer | MS-RL / Apache-2.0 (verify current) | ⏳ Phase 7 |
| PowerShell 7 | Build scripts | MIT | ✅ |
| GitHub Actions (Heavy Runner) | CI build/test | N/A (service) | ✅ In use |

## 5. UI Libraries

| Dependency | Purpose | License | Status |
|---|---|---|---|
| CommunityToolkit.Mvvm | MVVM source generators | MIT | ✅ Selected |
| Inter font | Primary typeface | OFL 1.1 | ✅ Bundle + notice required |

*No separately installed font dependency — Inter ships with the app with robust system fallbacks.*

## 6. Audit Procedure (per dependency)

1. Identify exact version and source (official channel only).
2. Verify license text and redistribution rights.
3. Verify architecture (x64/ARM64) and Windows version support.
4. Record SHA-256 hash + signature/publisher info.
5. Bundle with required notices into `Licenses/`.
6. Test deployment on a clean machine **without internet**.
7. Record result in this table; update [README.md](../README.md) status.

## 7. Hard Exclusions

- ❌ Retired, unsigned, unmaintained, or legally non-redistributable drivers.
- ❌ Any dependency requiring a mandatory download at first launch.
- ❌ Components that would force disabling Windows security features.
