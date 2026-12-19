# 🔌 Driver Management

## ✅ What this build does

The **Drivers & Components** page is a **read-only detection center** (spec §23) built on `ComponentDetector`:

- **Component probes** — verifies the running executable (path, version, Authenticode signature when present) and the virtual-controller driver payload path (`Drivers\hidmaestro.sys`). Missing payloads are reported as `Missing`, hash mismatches as `VerificationFailed`.
- **Runtime environment** — Windows version/architecture, .NET runtime, Windows App SDK assembly, HID and XInput provider load status, virtual-backend status.
- **Signature report** — states plainly when the executable is unsigned (development builds) and that release artifacts must be Authenticode-signed before distribution.
- **Copy report** — puts the full text on the clipboard for support tickets.

Everything shown is what the detector actually observed. Nothing is simulated.

## ❌ What this build does NOT do (honest limitation)

**Install / repair / remove / rollback of driver payloads are unavailable** because no driver payload ships with PICXY PAD:

- The candidate virtual-controller driver (HIDMaestro) is **MIT-licensed and verified**, but integration is **deferred** (decision [TD-005](TECHNICAL-DECISIONS.md), audit row in [DEPENDENCY-AUDIT.md](DEPENDENCY-AUDIT.md)): the driver needs a WDK build, elevation, and a hardware-verification pass we will not fake.
- The Drivers page states this limitation on-screen. It offers **no buttons** that would pretend to install anything (spec §40: no dead controls).
- Spec §23 rule applied: *“If a third-party driver cannot legally or technically be bundled, state the exact limitation.”*

## 🛣️ Path to full driver management

1. Build HIDMaestro from source with the WDK; verify on real hardware.
2. Add consent-first install/repair/remove with elevation only per-operation (TD-013), rollback, and signature checks (`ComponentProbe.ExpectedSha256` already exists).
3. Only then enable the corresponding UI — each step gated by hardware-verified tests.

## 🧰 What works today without drivers

- Full input processing, profiles, mapping, macros, calibration
- Keyboard/mouse output (SendInput)
- Clearly-labeled **Simulated** virtual backend for testing (UI toggle; default backend honestly reports `NotInstalled`)
