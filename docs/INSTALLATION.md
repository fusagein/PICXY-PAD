# 📥 Installation

PICXY PAD ships in two editions that share the same application core. Both are **fully offline**: .NET and the Windows App SDK are bundled self-contained, no first-run downloads ever happen (spec §23/§29/§30).

## 🧳 Portable edition — `PICXY-PAD-Portable-x64.zip`

1. Extract the zip anywhere (fixed disk or removable drive).
2. Run `PICXY.Pad.exe`.
3. A `Portable.mode` marker tells the app to keep all data in `.\Data` next to the executable. If that location is read-only, the app falls back to `%LOCALAPPDATA%\PICXY PAD` and says so — your data is never silently lost (spec §27).

Layout (spec §29):

```text
PICXY-PAD-Portable/
├── PICXY.Pad.exe          ← self-contained app (runtime bundled)
├── Portable.mode          ← portable data marker
├── THIRD-PARTY-NOTICES.txt
├── Licenses/              ← LICENSE (MIT) + third-party notices
├── Profiles/ Themes/ Data/ Config/ Drivers/
└── …runtime and native libraries
```

No installation, no services, no registry changes (unless you enable “Start with Windows” in Settings).

## 📥 Installer edition — `PICXY-PAD-Setup-x64.exe`

WiX 5.0.2 Burn bundle around a per-user MSI:

1. Welcome → **License (MIT)** → install location (default `%LOCALAPPDATA%\PICXY PAD`) → optional Start Menu shortcut → optional desktop shortcut → install.
2. No admin elevation is required for the application itself (per-user scope).
3. Upgrade: running a newer setup performs a major upgrade automatically.
4. Repair / uninstall: standard Windows Installer behaviour (`Apps & features`, or run the setup again → Repair/Remove).
5. **Profiles are preserved on uninstall** (they live in app data, not the install folder). To remove user data too, delete `%LOCALAPPDATA%\PICXY PAD` yourself — the uninstaller will not touch it without consent (spec §30).

Desktop shortcut option: `PICXY-PAD-Setup-x64.exe` installs it by default; suppress with `msiexec /i PICXY-PAD-Setup-x64.msi DESKTOPSHORTCUT=0`.

## 🔐 Verify your download

```powershell
Get-FileHash .\PICXY-PAD-Portable-x64.zip -Algorithm SHA256
Get-FileHash .\PICXY-PAD-Setup-x64.exe   -Algorithm SHA256
```

Compare with `SHA256SUMS.txt` published next to the artifacts.

## 🚫 What is NOT installed

- **No virtual-controller driver payload** — see [Driver Management](DRIVER-MANAGEMENT.md) (TD-005).
- No services, no scheduled tasks, no certificates, no telemetry clients.
