# 🛡️ Security

PICXY PAD handles raw input next to games and anti-cheat software. This document records the review posture for the Phase 8 release (spec §28).

## 🚫 Hard prohibitions (enforced by design)

- **No DLL injection**, no game-memory reads/writes, no executable modification — ever (TD-012).
- **No anti-cheat bypass**, no boot-security changes, no antivirus disabling, no silent certificate installation.
- **No security-feature disabling** of any kind; no ViGEmBus dependency (virtual backend is self-owned, TD-005).
- **No telemetry**: there is no network client in the app. Settings → Privacy states this; nothing can be “opted in” to.
- Offline operation: no mandatory download at first launch or during normal use (verified by the CI clean-machine self-test).

## ✅ Controls in place

| Area | Control |
|---|---|
| Input validation | Parsers bounds-check every report index; malformed/short reports are rejected, never guessed (DeviceTests cover the layouts) |
| File I/O | Versioned JSON schemas, **atomic writes** (tmp + replace), corruption-tolerant loads (settings/profiles fall back to defaults instead of crashing), strict profile validation before apply |
| Injection surfaces | Output goes through `SendInput` only (keyboard/mouse transitions) and the owned virtual backend; the input path refuses `virtual:` devices (duplicate-input guard) |
| Least privilege | Per-user scope everywhere: data in `%LOCALAPPDATA%` or beside a portable exe, HKCU Run entry only when the user enables startup, installer is per-user (no elevation for the app) |
| Driver posture | Read-only detection; no payload shipped; signature checks report honestly (Driver Management doc) |
| Logging | Bounded rolling files in the app data dir; exported diagnostics contain no serial numbers (spec §24 privacy redaction) |
| Release integrity | CI publishes SHA-256 checksums with every artifact pair; release artifacts should be Authenticode-signed (the Drivers page verifies and reports this) |

## ⚠️ Known residual risks / follow-ups

- **Unsigned release binaries** until a code-signing certificate is provisioned — users should verify SHA-256 sums.
- **Input injection is powerful by nature**: a malicious profile could type arbitrary keys while a game runs. Mitigation: profiles are plain local JSON the user controls; no profile download/import channel exists.
- **Single-instance mutex + activate event** are process-local (`Local\` session namespace) — adequate for a per-user app.
- Memory-leak investigation: hot paths avoid per-tick allocation after warmup (reused `OutputFrame`, struct copies); the performance-budget test in CI exercises 20k ticks per run as a stability tripwire.

## 📬 Reporting

Security issues: open a private advisory on `fusagein/PICXY-PAD` (or contact PICXY STUDIO). Please do not file public issues for vulnerabilities.
