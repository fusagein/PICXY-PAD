# PICXY PAD — Complete Product Architecture, UI/UX, Engineering & Implementation Prompt

**Publisher:** PICXY STUDIO  
**Product:** PICXY PAD  
**Tagline:** Your Controller. Your Rules.  
**Target:** Native Windows 10/11 desktop application  
**Distribution:** Portable Edition + Full Offline Installer Edition  
**Primary language:** English  
**Secondary language:** Persian  

---

# 1. YOUR ROLE AND MISSION

Act as a principal Windows software architect, senior C#/.NET engineer, Windows device and HID specialist, controller emulation engineer, UI/UX designer, performance engineer, security engineer, and release engineer.

Design, implement, test, optimize, and package PICXY PAD as a real, professional controller-management platform. It must not be a visual mockup, a web application, or a superficial DS4Windows reskin.

PICXY PAD should provide a refined, reliable, extensible experience for detecting, configuring, remapping, calibrating, and routing physical game-controller input to supported virtual controllers.

Priorities, in order:
1. Correct and reliable functionality.
2. Low input latency and deterministic processing.
3. Low idle CPU and memory consumption.
4. Accurate device detection and reconnection.
5. Safe driver installation and removal.
6. Native Windows integration.
7. Premium visual design and usability.
8. Fully offline-capable distribution.
9. Maintainable, modular architecture.
10. Automated testing and honest compatibility reporting.

Do not claim that a feature works unless it has been implemented and tested. Keep a clear distinction between implemented, simulated, untested, and unsupported functionality.

# 2. PRODUCT SCOPE

PICXY PAD is a next-generation controller manager inspired by the practical functionality of DS4Windows, with a more modern interface and a broader architecture.

Core capabilities:
- Physical controller discovery and identification.
- USB and Bluetooth connection management.
- Multiple simultaneous controllers.
- Button and axis remapping.
- Analog stick and trigger tuning.
- Profile creation, assignment, import, and export.
- Game detection and automatic profile switching.
- Macro and button-combination creation.
- Live input monitoring and visualization.
- Calibration and drift diagnostics.
- Gyroscope, accelerometer, and touchpad configuration when supported.
- Vibration, lighting, and adaptive-trigger configuration when supported.
- Virtual controller output through a verified backend.
- Safe duplicate-input prevention.
- Driver and dependency management.
- Diagnostics, recovery, logging, and performance monitoring.

Target device families:
- Sony DualShock 4.
- Sony DualSense.
- Sony DualSense Edge.
- Microsoft Xbox One and Xbox Series controllers.
- Xbox Elite controllers where supported.
- Nintendo Switch Pro Controller.
- Nintendo Joy-Con where supported.
- Compatible generic HID and third-party controllers.

Maintain a compatibility matrix documenting detection, standard input, analog input, battery reporting, vibration, gyro, touchpad, lighting, adaptive triggers, and virtual output. Do not equate basic HID detection with full feature support.

# 3. REQUIRED TECHNOLOGY STACK

Use a native Windows technology stack:
- C#.
- A currently supported .NET LTS release, preferably .NET 10 LTS if verified stable and supported at project start.
- WinUI 3 and Windows App SDK.
- XAML for all application UI.
- MVVM architecture.
- CommunityToolkit.Mvvm where appropriate.
- Dependency injection.
- Windows native APIs through supported .NET bindings and carefully scoped P/Invoke.
- Native libraries only where required for hardware access or performance.

The main UI must be genuinely native WinUI 3. Electron, HTML/CSS application shells, browser-based UI, and WebView-based UI are prohibited.

Controller input integrations:
- Evaluate SDL3 as a general controller-input backend.
- Evaluate Microsoft GameInput where appropriate.
- Use Windows HID APIs for device enumeration and supported low-level operations.
- Use Raw Input where it is appropriate for diagnostics or supported input paths.
- Implement vendor-specific protocols only when documented or reliably reverse-engineered and tested.

Do not assume one API exposes every device-specific capability. Separate generic controller input from vendor-specific features.

## Virtual controller backend research

Investigate maintained, legally distributable virtual-controller solutions. Evaluate HIDMaestro as a candidate:
https://github.com/hifihedgehog/HIDMaestro

Before integration, verify its current SDK/API, license, redistribution conditions, signing requirements, supported Windows versions, architectures, and actual device capabilities. Pin a tested release or commit and include required license notices.

Build a replaceable backend abstraction so the application is not permanently coupled to one implementation.

Do not build the product around retired ViGEmBus. Do not silently bundle obsolete, unsigned, unmaintained, or legally non-redistributable drivers.

Evaluate HidHide or an equivalent maintained filtering solution only after verifying its current license, API, compatibility, security behavior, installation requirements, and recovery behavior.

# 4. SOLUTION ARCHITECTURE

Use a modular solution with clear separation between the UI, core domain, input engine, hardware providers, virtual output, profiles, drivers, and infrastructure.

Suggested solution structure:

```text
PICXY-PAD/
├── PICXY-PAD.sln
├── src/
│   ├── PICXY.Pad.App/
│   │   ├── App.xaml
│   │   ├── MainWindow.xaml
│   │   ├── Views/
│   │   ├── ViewModels/
│   │   ├── Controls/
│   │   ├── Navigation/
│   │   ├── Themes/
│   │   ├── Assets/
│   │   ├── Localization/
│   │   └── Resources/
│   ├── PICXY.Pad.Core/
│   │   ├── Models/
│   │   ├── Interfaces/
│   │   ├── Events/
│   │   ├── Services/
│   │   ├── Configuration/
│   │   └── Exceptions/
│   ├── PICXY.Pad.Engine/
│   │   ├── Input/
│   │   ├── Processing/
│   │   ├── Mapping/
│   │   ├── Filtering/
│   │   ├── Macros/
│   │   ├── Scheduling/
│   │   └── Output/
│   ├── PICXY.Pad.Devices/
│   │   ├── Discovery/
│   │   ├── Enumeration/
│   │   ├── Identification/
│   │   ├── HID/
│   │   ├── Bluetooth/
│   │   ├── USB/
│   │   ├── Controllers/
│   │   └── Providers/
│   ├── PICXY.Pad.Virtual/
│   │   ├── Backends/
│   │   ├── VirtualDevices/
│   │   ├── OutputRouting/
│   │   └── DeviceFiltering/
│   ├── PICXY.Pad.Profiles/
│   │   ├── Models/
│   │   ├── Storage/
│   │   ├── ImportExport/
│   │   ├── Validation/
│   │   └── Migration/
│   ├── PICXY.Pad.Games/
│   │   ├── Detection/
│   │   ├── ProcessMonitoring/
│   │   ├── GameLibrary/
│   │   └── AutoProfiles/
│   ├── PICXY.Pad.Drivers/
│   │   ├── Detection/
│   │   ├── Installation/
│   │   ├── Removal/
│   │   ├── Verification/
│   │   └── Recovery/
│   ├── PICXY.Pad.Diagnostics/
│   │   ├── HealthChecks/
│   │   ├── Logging/
│   │   ├── Reports/
│   │   └── Performance/
│   └── PICXY.Pad.Infrastructure/
│       ├── Persistence/
│       ├── IPC/
│       ├── Security/
│       └── Platform/
├── tests/
│   ├── PICXY.Pad.UnitTests/
│   ├── PICXY.Pad.IntegrationTests/
│   ├── PICXY.Pad.EngineTests/
│   ├── PICXY.Pad.DeviceTests/
│   └── PICXY.Pad.UI.Tests/
├── installer/
│   ├── WiX/
│   ├── Portable/
│   └── OfflinePayload/
├── scripts/
│   ├── Build.ps1
│   ├── Publish.ps1
│   ├── Package-Portable.ps1
│   ├── Package-Installer.ps1
│   ├── Verify-Dependencies.ps1
│   └── Run-Tests.ps1
├── docs/
│   ├── ARCHITECTURE.md
│   ├── BUILD.md
│   ├── INSTALLATION.md
│   ├── DRIVER-MANAGEMENT.md
│   ├── PERFORMANCE.md
│   ├── SECURITY.md
│   └── SUPPORTED-DEVICES.md
├── Directory.Build.props
├── Directory.Packages.props
├── global.json
└── README.md
```

Treat this as a starting point. Improve the structure when justified; do not create needless projects or abstractions.

Architectural requirements:
- Strict dependency direction.
- Interface-driven hardware backends.
- UI must never call low-level controller APIs directly.
- Dedicated processing workers, separate from the UI thread.
- Cancellation-aware asynchronous operations.
- Deterministic lifecycle and disposal.
- Versioned persistence models.
- Structured logging and centralized error handling.
- Dependency injection and testable services.
- Optional backends must fail gracefully without crashing the whole application.

# 5. BRAND IDENTITY AND VISUAL DESIGN

Create a premium, modern, minimal dark interface that combines refined Fluent Design, restrained glass-like surfaces, and polished gaming utility aesthetics.

The UI should feel sophisticated, confident, and exceptionally well-finished. Avoid clutter, aggressive RGB styling, excessive neon, glowing outlines, noisy gradients, and constant visual effects.

## Exact default palette

| Usage | Hex |
|---|---|
| Primary Background | `#080808` |
| Secondary Background | `#151515` |
| Cards and Panels | `#1B1B1B` |
| Internal Surfaces | `#202020` |
| Primary White | `#F4F4F0` |
| Secondary White | `#EDEDE8` |
| Soft White | `#E3E3DC` |
| Default Accent | `#8B5CF6` |

Default accent: Violet `#8B5CF6`.

Use violet selectively for selected navigation, primary actions, focus indicators, selected controls, progress indicators, and live controller highlights. Do not tint every surface violet.

Use Inter as the primary typeface, with robust system fallbacks. Do not make the application depend on a separately installed font.

Create centralized design tokens for colors, spacing, radii, typography, borders, shadows, and animation timing. Never hardcode the default accent throughout the codebase.

# 6. COMPLETE APPEARANCE STUDIO

Appearance customization is a core feature, not a cosmetic extra.

Built-in themes:
1. PICXY Dark.
2. PICXY AMOLED.
3. PICXY Light.
4. PICXY Custom.

Provide:
- Accent color picker with HEX, RGB, and HSV input.
- Preset and custom saved accent colors.
- Accent intensity and derived hover/pressed/subtle variants.
- Independent customization of main background, secondary background, cards, inner surfaces, text, borders, and window surfaces.
- Custom theme creation, rename, duplicate, delete, import, and export.
- Compact, Standard, and Comfortable density.
- Adjustable corner radius and font scaling.
- Sidebar width setting.
- Animation intensity and reduced-motion mode.
- Optional restrained transparency where supported.
- Reset-to-default action.

Theme changes must update the entire application consistently and must never affect controller processing.

# 7. MAIN WINDOW AND NAVIGATION

Use a desktop-first layout with a persistent left sidebar, compact top bar, and dynamic content area. Keep spacing intentional and avoid excessive unused space.

Navigation groups:

MAIN:
- Dashboard.
- Controllers.
- Profiles.
- Mapping Studio.
- Game Library.
- Macros.
- Input Monitor.

ADVANCED:
- Calibration.
- Motion & Gyroscope.
- Touchpad.
- Haptics & Lighting.
- Virtual Controller.
- Advanced Output Routing.

SYSTEM:
- Drivers & Components.
- Diagnostics.
- Appearance.
- Settings.
- About PICXY PAD.

Every page must be implemented as a functional module with appropriate loading, empty, error, and success states. Navigation controls must work.

# 8. DASHBOARD

Build a polished dashboard that provides a clear view of the application and connected devices.

Include:
- Application and system status.
- Connected controller count.
- Primary controller card.
- Controller model and connection type.
- Battery percentage and charging state when available.
- Active profile.
- Virtual output status.
- Live controller schematic.
- Live button highlights.
- Analog-stick position visualization.
- Trigger pressure when available.
- Engine status and processing rate.
- Measured CPU and memory usage.
- Quick actions: Add Controller, Create Profile, Mapping Studio, Input Monitor, Install Components, Run Diagnostics.

Do not fabricate measurements. Clearly label estimates and measured values.

# 9. CONTROLLER MANAGEMENT

Implement:
- Automatic USB and Bluetooth discovery.
- Device-change notifications where appropriate.
- Device identification by vendor ID, product ID, hardware ID, and supported descriptors.
- Connection type and state.
- Display name and optional user alias.
- Battery and charging data where supported.
- Multiple simultaneous devices.
- Reconnection and disconnect handling.
- Device priority and virtual slot assignment.
- Device-specific capabilities.
- Physical-versus-virtual device classification.

Create a device capability model so unsupported vendor-specific controls are hidden or clearly marked unsupported rather than presented as working controls.

# 10. INPUT PROCESSING ENGINE

The processing engine is the critical path and must be independent of all UI rendering.

Recommended pipeline:

```text
Physical Controller
  -> Device Provider
  -> Raw Input State
  -> Normalization
  -> Deadzone and Sensitivity
  -> Button Mapping
  -> Macro Evaluation
  -> Profile Rules
  -> Output Combination
  -> Virtual Controller Backend
```

Requirements:
- Dedicated input processing workers.
- No UI-thread polling.
- No blocking file or network I/O in the input loop.
- No unbounded queues.
- Avoid unnecessary allocations per processing cycle.
- Avoid busy-wait loops.
- Use appropriate high-resolution timing only where justified.
- Avoid excessive locking.
- Handle device loss and cancellation safely.
- Guarantee button-release state on cancellation and disconnect.
- Prevent feedback loops from virtual devices.

Allow configurable processing frequencies such. 125, 250, 500, and 1000 Hz only when the chosen backend and scheduling model genuinely support them. Do not promise or force rates that cannot be sustained.

Expose measured processing duration, update frequency, missed cycles, and reconnect events.

# 11. MAPPING STUDIO

Create an advanced visual mapping editor.

Button mapping must support:
- Physical button to virtual button.
- Physical button to keyboard key.
- Supported mouse actions.
- Button combinations and modifiers.
- Hold, toggle, tap, and long-press actions.
- Activation thresholds.
- Repeated actions.
- Clear and reset mapping.
- Conflict detection and clear explanations.

Analog stick features:
- Left and right stick settings independently.
- Deadzone and anti-deadzone.
- Maximum zone.
- Sensitivity and output scaling.
- Axis inversion and swapping.
- Radial, circular, and square deadzones where mathematically appropriate.
- Response curves.
- Smoothing.
- Live before/after visualization.

Create an interactive response-curve editor with movable, addable, and removable points, reset functionality, and validation against invalid or unstable curves.

Trigger features:
- Deadzone.
- Threshold.
- Sensitivity.
- Inversion.
- Trigger-to-button and trigger-to-axis mapping.
- Response curve.

# 12. PROFILE MANAGER

Profiles are a first-class product feature.

Support:
- Create, rename, duplicate, delete.
- Import and export.
- Backup and restore.
- Global default profile.
- Per-controller profile assignment.
- Per-game profile assignment.
- Device-type assignment.
- Manual switching and hotkey switching.

A profile can contain button maps, analog settings, trigger settings, motion settings, touchpad settings, haptics, lighting, macros, virtual controller type, output routing, and game rules.

Use versioned JSON profile files with strict schema validation. Do not execute code from imported profiles. Implement migration between profile versions and atomic saves.

# 13. GAME LIBRARY AND AUTOMATIC PROFILES

Implement a safe, process-based game library.

Features:
- Add games manually.
- Select executable paths.
- Support multiple executable paths per game.
- Detect active process.
- Switch to assigned profile when a game starts.
- Restore the previous/default profile when the game exits.
- Ignore selected applications.
- Configure profile priority and launch rules.
- Show the active game/profile clearly.

Do not inject into games, modify game executables or memory, or bypass anti-cheat systems.

# 14. MACRO AND AUTOMATION ENGINE

Implement a deterministic, cancellable macro editor and scheduler.

Features:
- Record supported input sequences.
- Add actions manually.
- Insert delays.
- Repeat sequences.
- Hold and release actions.
- Toggle and activation conditions.
- Assign macros to physical inputs.
- Assign macros to supported virtual output actions.
- Save reusable templates.
- Immediate Stop All and Release All functions.

Ensure cancellation, disconnection, application shutdown, and failures cannot leave virtual buttons stuck in a pressed state. Do not implement game-memory manipulation or anti-cheat bypasses.

# 15. LIVE INPUT MONITOR

Display real-time:
- Button states.
- D-pad states.
- Analog axes and normalized values.
- Trigger values.
- Gyroscope and accelerometer data where available.
- Touchpad state where available.
- Update timestamps.
- Input processing frequency.
- Raw versus transformed values.

Use efficient rendering and bounded history. Allow pausing the visualization without stopping actual controller processing.

# 16. CALIBRATION AND TUNING

Provide:
- Stick center and range calibration.
- Drift/noise detection.
- Data-driven deadzone recommendations.
- Trigger range and threshold calibration.
- Axis inversion.
- Motion-sensor calibration where available.
- Calibration save, restore, and reset.

Never silently apply irreversible changes. Explain each calibration step and distinguish measured results from recommendations.

# 17. MOTION AND GYROSCOPE

For controllers that genuinely expose motion sensors, support:
- Gyroscope and accelerometer reading.
- Sensitivity and smoothing.
- Axis orientation.
- Motion deadzone.
- Sensor-center calibration.
- Gyro-to-stick mapping.
- Gyro-to-mouse mapping where supported.
- Hold/toggle activation.
- Live motion visualization.

Clearly distinguish unsupported sensors from supported but currently inactive sensors.

# 18. TOUCHPAD

For compatible devices, support:
- Touchpad-to-mouse.
- Touchpad-to-stick.
- Click and tap mapping.
- Swipe gestures where exposed by the device/provider.
- Multi-touch when available.
- Sensitivity, acceleration, and deadzone.
- Custom gestures.

Document device-specific limitations.

# 19. HAPTICS, VIBRATION, LIGHTING, AND ADAPTIVE TRIGGERS

For supported controllers, provide:

Vibration:
- Enable/disable.
- Low/high-frequency motor strength where supported.
- Individual motor control when available.
- Test vibration.
- Custom intensity curves.

Lighting:
- Lightbar or RGB color where supported.
- Brightness.
- Static and supported effects.
- Battery indication where supported.

Adaptive triggers:
- Supported effect modes.
- Resistance and range parameters.
- Intensity and test controls where the protocol and backend support them.

Do not show nonfunctional controls. Implement vendor-specific protocols only with evidence and hardware testing.

# 20. VIRTUAL CONTROLLER SYSTEM

Create an independent virtual-controller module using a verified backend.

Features, subject to backend capabilities:
- Create and remove virtual devices.
- Select supported output identity/type.
- Select physical source.
- Configure output mapping.
- Configure controller slots.
- Inspect output state.
- Reconnect and reset.
- Prevent input feedback loops.
- Support multiple virtual devices only when the backend allows it.

Do not claim that identity spoofing reproduces proprietary firmware, authentication chips, or vendor services.

Use a backend abstraction similar to:

```csharp
public interface IVirtualControllerBackend
{
    Task<BackendStatus> GetStatusAsync(CancellationToken cancellationToken);
    Task InitializeAsync(CancellationToken cancellationToken);
    Task<IVirtualController> CreateAsync(
        VirtualControllerConfiguration configuration,
        CancellationToken cancellationToken);
    Task RemoveAsync(Guid controllerId, CancellationToken cancellationToken);
    Task ShutdownAsync(CancellationToken cancellationToken);
}
```

Improve the exact interface if needed, but keep the application independent of a single vendor SDK.

# 21. DUPLICATE INPUT PREVENTION

Provide optional per-device physical-input hiding/filtering when supported by a verified filtering component.

Requirements:
- Distinguish physical and PICXY virtual devices.
- Filter only the selected physical device.
- Never hide all HID devices globally.
- Keep PICXY PAD access to the physical source.
- Do not enable filtering until virtual output initialization succeeds.
- Provide an emergency unhide action.
- Restore previous state on normal shutdown.
- Recover safely after unexpected termination.
- Preserve unrelated third-party filtering configurations.
- Never silently uninstall or alter another application's driver.

If a reliable recovery path cannot be implemented, do not enable filtering by default.

# 22. DRIVER AND COMPONENT MANAGER

Create a Driver & Components Center.

Detect and report:
- Virtual-controller backend presence and version.
- Filtering component presence and version.
- Runtime components.
- Driver health.
- Digital signature status.
- OS compatibility.
- Architecture compatibility.

Use accurate states:
- Installed.
- Missing.
- Outdated.
- Unsupported.
- Repair required.
- Requires elevation.
- Verification failed.

Operations:
- Install.
- Repair.
- Update.
- Verify.
- Remove.
- View details.
- View logs.

Safety requirements:
- Never disable Secure Boot.
- Never enable test-signing mode.
- Never disable driver signature enforcement.
- Never install unsigned drivers.
- Never silently install trusted certificates.
- Never overwrite unrelated drivers.
- Never uninstall components belonging to other applications without explicit consent.
- Verify publisher, signature, hash, architecture, and OS compatibility.
- Use least-privilege elevation.
- Request Administrator permission only for operations that require it.
- Explain reboot requirements and security implications.
- Provide a recovery/rollback path wherever technically possible.

The regular UI and input engine must not run permanently as Administrator.

# 23. FULL OFFLINE DEPENDENCY BUNDLE

The product must not require users to download separate prerequisites manually.

Audit every dependency used by the final build. Potential dependencies include:
- .NET runtime.
- Windows App SDK runtime components.
- SDL3.
- GameInput redistributables where required.
- Virtual-controller SDK and driver payload.
- Optional filtering components.
- Native runtime libraries.
- Other third-party dependencies.

For every dependency:
1. Identify exact version and source.
2. Verify license and redistribution rights.
3. Verify architecture and Windows support.
4. Include it in the package when legally permitted.
5. Include required notices and license texts.
6. Record hashes and signature information.
7. Test deployment without internet.

Configure .NET self-contained deployment and Windows App SDK self-contained deployment correctly. Do not assume one automatically bundles every native or driver dependency.

If Windows itself provides a required system component, document the minimum OS requirement. If a third-party driver cannot legally or technically be bundled, state the exact limitation. Do not claim a fully offline installer if any mandatory payload is missing.

No mandatory dependency download may occur during first launch or normal application operation.

# 24. DIAGNOSTICS CENTER

Provide:
- Windows version and architecture.
- Controller enumeration results.
- Device IDs with privacy-conscious redaction.
- Input backend status.
- Virtual backend status.
- Driver health and signature status.
- Filtering state.
- Profile validation.
- Engine status.
- CPU and memory measurements.
- Reconnect and error history.

Actions:
- Quick Diagnosis.
- Full Diagnosis.
- Export Report.
- Copy Technical Information.
- View Logs.
- Clear Logs.

Never log unnecessary personal information. Redact serial numbers and sensitive system details in exported reports by default.

# 25. PERFORMANCE AND RESOURCE MANAGEMENT

Keep idle CPU consumption minimal. Avoid unnecessary polling and device rescans; use device notifications where appropriate. Separate visual refresh from input updates. Bound logs and caches. Dispose native handles and controller objects deterministically. Avoid large temporary allocations in high-frequency loops.

Support:
- Minimize to tray.
- Optional close-to-tray.
- Background controller processing when explicitly enabled.
- Optional launch at Windows startup.
- Pause/resume processing.
- Graceful shutdown.

Do not install an always-running Windows service merely to avoid designing a proper user-session lifecycle. If UI and engine are separate processes, use secured IPC with explicit lifecycle management.

Measure and display real CPU usage, memory, processing frequency, processing duration, missed cycles, and reconnect events. Never invent benchmark values.

# 26. SETTINGS

General:
- Language.
- Start with Windows.
- Minimize to tray.
- Close to tray.
- Startup behavior.
- Default controller.
- Global profile.

Input Engine:
- Processing frequency where supported.
- Background processing.
- Backend selection where applicable.
- Diagnostic verbosity.
- Low-resource mode.

Controller:
- Default virtual controller.
- Automatic discovery.
- Reconnection behavior.
- Slot assignment.

Profiles:
- Profile storage location.
- Automatic backup.
- Import/export preferences.
- Migration behavior.

Notifications:
- Connection alerts.
- Battery alerts.
- Driver alerts.
- Profile-switch notifications.

Privacy:
- Telemetry off by default.
- No mandatory account.
- No mandatory cloud connection.
- Local-first configuration.
- Optional diagnostics sharing.

Updates:
- Manual check.
- Optional notifications.
- Update channel.
- Signature verification.

The application must remain fully functional offline. Updates are optional.

# 27. LOCAL STORAGE

Use JSON for portable configuration and profiles. Use SQLite only when relational data materially benefits game-library or device-management requirements.

Implement:
- Versioned schemas.
- Atomic writes.
- Automatic backups.
- Corruption detection.
- Safe migration.
- Strict profile validation.

Portable Edition stores data beside the executable by default. Installer Edition uses an appropriate per-user local application-data directory.

Portable mode must not depend on Installer Edition paths. If the portable directory is read-only, explain the fallback and never silently lose user data.

# 28. SECURITY AND RELIABILITY

Implement:
- Strict input and file validation.
- Safe JSON deserialization.
- Secure IPC permissions.
- Least privilege.
- Secure driver verification.
- Dependency auditing.
- Controlled logging.
- Crash recovery.
- Deterministic device cleanup.
- Safe installer and uninstaller behavior.

Never inject DLLs into games, modify game memory, bypass anti-cheat systems, alter protected Windows files, disable antivirus, change boot security settings, or silently install certificates.

# 29. PORTABLE EDITION

Produce:
`PICXY-PAD-Portable-x64.zip`

Expected layout (adapt to actual deployment output):

```text
PICXY-PAD-Portable/
├── PICXY.Pad.exe
├── Runtime/
├── Native/
├── Drivers/
├── Profiles/
├── Themes/
├── Assets/
├── Data/
├── Licenses/
├── Config/
└── Portable.mode
```

Requirements:
- No conventional application installation.
- Self-contained application runtime.
- Required redistributable native libraries included.
- No internet required for initial operation.
- Configuration stored locally.
- Profiles and themes included.
- Driver payload included when legally permitted.
- Removable-drive support.
- No silent system modifications.
- No mandatory service.
- Reversible optional startup registration.
- Elevation only for operations that need it.

Portable does not mean drivers can load without Windows installation, authorization, or elevation.

# 30. FULL OFFLINE INSTALLER

Produce:
`PICXY-PAD-Setup-x64.exe`

Use a maintained Windows installer technology such as WiX Toolset after verifying its current supported version.

Installer workflow:
1. Welcome.
2. License and privacy information.
3. Install location.
4. Installation mode/options.
5. Optional desktop shortcut.
6. Optional Start Menu shortcut.
7. Optional startup registration.
8. Dependency and driver checks.
9. Offline prerequisite installation.
10. Driver installation with informed consent.
11. Application deployment.
12. Verification.
13. Finish.

Features:
- Custom install directory.
- Upgrade support.
- Repair.
- Safe rollback.
- Architecture detection.
- Offline deployment.
- Driver component management.
- Proper file permissions.
- Shortcuts.
- Registry registration.
- Complete uninstaller.

Uninstaller must remove application-owned files and shortcuts, remove its own startup registration, preserve profiles by default, optionally delete user data with explicit consent, and remove only driver packages installed and owned by PICXY PAD. Restore prior filtering configuration and never remove unrelated third-party drivers.

# 31. APPLICATION LIFECYCLE

Implement:
- Single-instance behavior where appropriate.
- Safe startup.
- Device discovery.
- Engine initialization.
- Driver health checks.
- Tray lifecycle.
- Minimize/close behavior.
- Clean virtual-device shutdown.
- Release-all-input behavior.
- Temporary-file cleanup.
- Recovery after unexpected restart.

If the background engine stops unexpectedly, show useful diagnostics and offer safe recovery.

# 32. ANIMATIONS AND MICROINTERACTIONS

Use restrained, polished transitions:
- Smooth page transitions.
- Subtle navigation feedback.
- Responsive button states.
- Live controller button animations.
- Smooth analog visualization.
- Lightweight progress indicators.
- Dialog transitions.
- Clear focus and hover states.

All animation must be independent from controller input processing. Support reduced motion. Avoid expensive continuous blur or unnecessary animation.

# 33. ICONS AND ASSETS

Use a coherent icon system such as Fluent System Icons, native vector assets, and carefully designed SVGs. Create original PICXY PAD branding and accurate controller schematics. Do not use emojis as primary application icons. Ensure all assets are bundled and licensed appropriately.

# 34. LOCALIZATION AND RTL

Initial languages:
- English (default).
- Persian.

Use resource files, not hardcoded UI strings. Support Persian RTL layout, correct alignment, proper font fallbacks, mixed Persian/English technical labels, localized dialogs, and language switching without reinstalling. Ensure mirroring is intentional and does not distort controller diagrams or technical values.

# 35. ACCESSIBILITY

Implement keyboard navigation, screen-reader labels, predictable focus order, scalable typography, high-contrast compatibility, tooltips, accessible dialogs, clear errors, useful empty/loading states, and reset/undo options for important changes.

# 36. TESTING STRATEGY

Unit tests:
- Deadzone calculations.
- Analog transformations.
- Axis normalization.
- Button mapping.
- Trigger mapping.
- Macro scheduling and cancellation.
- Output-state combination.
- Profile serialization and migration.
- Import validation.
- Cleanup and release-all behavior.

Integration tests:
- Device enumeration.
- Connect/disconnect/reconnect.
- Virtual-device lifecycle.
- Profile activation.
- Game detection.
- Filtering and recovery.
- Driver detection and verification.
- Background processing.

Hardware test matrix:
- DualShock 4.
- DualSense.
- Xbox controller.
- Nintendo Switch Pro.
- Generic HID controller.

When hardware is unavailable, create simulated providers for automated tests. Clearly label simulated test results; never present them as real hardware verification.

Installation tests:
- Fresh portable deployment.
- Fresh offline installer deployment.
- Clean machine without internet.
- Upgrade.
- Repair.
- Uninstall.
- Profile preservation.
- Missing optional component.
- Driver installation failure.
- Driver rollback/recovery.

Performance tests:
- Idle CPU.
- Active CPU.
- Memory use.
- Processing duration.
- Input rate.
- Reconnect overhead.
- UI responsiveness.

Record the test hardware, operating system, methodology, and actual results.

# 37. BUILD AND RELEASE PIPELINE

Create reproducible PowerShell build scripts and a release pipeline.

Expected output:

```text
release/
├── PICXY-PAD-Portable-x64.zip
├── PICXY-PAD-Setup-x64.exe
├── Documentation/
│   ├── README.md
│   ├── BUILD.md
│   ├── INSTALLATION.md
│   ├── DRIVER-MANAGEMENT.md
│   └── LICENSES.md
└── Checksums/
    └── SHA256SUMS.txt
```

Requirements:
- Release configuration.
- x64 support.
- ARM64 only when all required components are supported and tested.
- Dependency verification.
- Static analysis.
- Automated tests.
- Package integrity checks.
- Offline deployment validation.
- Version stamping.
- Changelog.
- SHA-256 checksums.
- Release signing when valid signing credentials are available.

Use semantic versioning.

# 38. DOCUMENTATION

Create complete documentation:
- README: purpose, features, compatibility, installation, portable usage, screenshots, troubleshooting.
- ARCHITECTURE: modules, processing flow, providers, virtual backend, data flow, drivers, persistence.
- BUILD: development environment and reproducible builds.
- INSTALLATION: portable and offline installer behavior.
- DRIVER-MANAGEMENT: supported components, security, install, repair, removal, recovery.
- SECURITY: permissions, signing, threat model, dependencies.
- SUPPORTED-DEVICES: accurate compatibility matrix.
- CHANGELOG: release history.

# 39. IMPLEMENTATION PHASES

Work incrementally. Compile and test continuously. Do not dump a giant untested codebase.

Phase 0 — Research and Architecture:
- Inspect repository and development environment.
- Verify Windows versions and SDK availability.
- Audit WinUI 3 deployment.
- Evaluate SDL3 and GameInput.
- Audit HIDMaestro and filtering candidates.
- Verify licenses, signing, redistribution, and compatibility.
- Create ARCHITECTURE.md, TECHNICAL-DECISIONS.md, DEPENDENCY-AUDIT.md, and IMPLEMENTATION-ROADMAP.md.

Phase 1 — Foundation:
- Solution and project structure.
- Native WinUI app.
- Navigation and page shell.
- Design tokens and themes.
- Localization and RTL foundations.
- Configuration and logging.
- Lifecycle management.

Phase 2 — Device Management:
- Discovery and identification.
- Connect/disconnect handling.
- Controllers page.
- Dashboard.
- Live input visualization.
- Input Monitor.

Phase 3 — Processing Engine:
- Input abstraction.
- Normalization.
- Deadzone and sensitivity.
- Mapping pipeline.
- Output state.
- Timing and diagnostics.

Phase 4 — Profiles and Mapping:
- Mapping Studio.
- Profile CRUD and persistence.
- Import/export and migration.
- Calibration.
- Macros.
- Game Library and automatic profiles.

Phase 5 — Virtual Controller:
- Verified backend adapter.
- Virtual device lifecycle.
- Output routing.
- Slot management.
- Feedback routing.
- Duplicate-input prevention and recovery.

Phase 6 — Advanced Features:
- Motion.
- Gyroscope.
- Touchpad.
- Haptics.
- Lighting.
- Adaptive triggers where supported.
- Diagnostics.

Phase 7 — Drivers and Offline Deployment:
- Component catalog and verification.
- Driver install/repair/remove.
- Portable publishing.
- Full offline installer.
- Dependency audit.
- Clean-machine offline tests.

Phase 8 — QA and Release:
- Full test suite.
- Real hardware tests where available.
- Performance profiling.
- Security review.
- Memory leak investigation.
- UI polish.
- Documentation and release artifacts.

# 40. STRICT ENGINEERING RULES

1. Do not stop after writing a plan or creating mockups.
2. Do not leave essential features as inert placeholders.
3. Do not use fake input data in production mode.
4. Do not create buttons that do nothing.
5. Do not hardcode accent colors across the UI.
6. Do not mix hardware processing with ViewModels.
7. Do not block the UI thread.
8. Do not add unnecessary dependencies.
9. Do not bundle dependencies without license checks.
10. Do not rely on retired or abandoned drivers as the default architecture.
11. Do not disable Windows security features.
12. Do not require internet for normal operation.
13. Do not perform destructive driver operations without explicit consent.
14. Do not claim untested hardware support.
15. Do not report tests as passed unless they were actually run.
16. Do not leave broken configurations or unused dependencies.
17. Do not duplicate functionality unnecessarily.
18. Do not sacrifice input reliability for animation.
19. Keep a clear record of blockers and incomplete work.
20. Preserve useful existing code when working in an existing repository.

If a feature requires unavailable hardware, create a proper simulated test provider and document the limitation. If a component cannot legally or technically be bundled, report exactly why and implement a safe fallback where possible.

# 41. ACCEPTANCE CRITERIA

The project is not ready until:

Application:
- Native WinUI 3 interface.
- No Electron or WebView UI.
- Functional navigation and pages.
- Persistent settings.
- English and Persian localization.

Appearance:
- Exact default palette.
- Violet default accent.
- Working accent picker.
- Dark, AMOLED, Light, and Custom themes.
- Custom theme persistence and import/export.

Controller:
- Actual device enumeration.
- Reliable reconnect behavior.
- Live input monitor.
- Actual button and analog mapping.
- Functional profiles.
- Automatic profile switching.
- Functional, cancellable macros.
- Virtual output through a verified backend.

Performance:
- Independent processing engine.
- Low idle overhead.
- No unnecessary busy-waiting.
- Correct native resource disposal.
- Measured diagnostics.

Deployment:
- Portable package.
- Full offline installer.
- Self-contained application runtime.
- All legally redistributable mandatory dependencies bundled.
- No mandatory first-run download.
- Repair and uninstall tested.
- Clean-machine offline installation tested.

Quality:
- Successful Release build.
- Automated tests executed.
- Hardware testing accurately reported.
- No known critical defects.
- Documentation complete.
- Unsupported features documented.

# 42. FIRST-LAUNCH EXPERIENCE

Create a premium onboarding flow:
1. Welcome to PICXY PAD.
2. System compatibility check.
3. Controller discovery.
4. Driver/component verification.
5. Optional virtual-controller setup.
6. Default profile selection.
7. Appearance selection.
8. Dashboard.

Allow advanced users to skip onboarding. Never install optional drivers silently. Explain why a component is required before asking permission.

# 43. FINAL PRODUCT QUALITY

Every part of PICXY PAD must feel like one coherent premium Windows application. Share one design system, navigation model, error-handling style, theme engine, and data architecture.

The UI must remain polished while the input engine remains isolated and efficient. Driver operations must be safe, transparent, and reversible wherever possible. Portable and Installer distributions must share the same application core and features; they are not separate products.

# 44. REQUIRED FINAL REPORT

At completion, provide:

## Project Status
- Completed features.
- Partially completed features.
- Unsupported features.
- Known limitations.

## Technical Information
- Technology stack.
- Architecture summary.
- Dependencies and licenses.
- Virtual-controller backend.
- Supported Windows versions and architectures.

## Performance
- Actual measured CPU and memory.
- Input processing measurements.
- Test conditions and hardware.

## Testing
- Tests executed.
- Pass/fail results.
- Real hardware tested.
- Simulated tests clearly identified.
- Offline deployment verification.

## Release Artifacts
- Exact portable package path.
- Exact installer path.
- Checksums.
- Documentation paths.

## Remaining Work
- Exact outstanding tasks.
- Reasons for incomplete features.
- Required hardware, credentials, or external dependencies, if any.

Be completely honest about what was and was not verified.

# FINAL INSTRUCTION

Build **PICXY PAD** as a real, professional, native Windows controller-management product by PICXY STUDIO.

Make sound engineering decisions independently. Inspect the repository and environment before changing anything. Use current official documentation and verify all third-party dependencies before integration. Preserve and improve useful existing code.

Proceed through the implementation phases, compiling and testing continuously. Do not stop after architecture documents or the first visual screen.

The final deliverable must include:
1. A fully self-contained Portable Edition.
2. A complete self-contained Offline Installer Edition.

**PICXY PAD — Your Controller. Your Rules.**
