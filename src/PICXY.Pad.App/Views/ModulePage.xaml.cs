using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace PICXY.Pad.App.Views;

/// <summary>
/// Honest placeholder for modules scheduled in later phases (spec §40.19).
/// Shows exactly what is implemented vs pending — never pretends to work.
/// </summary>
public sealed partial class ModulePage : Page
{
    private static readonly Dictionary<string, (string Title, string Phase, string Status)> Modules = new()
    {
        ["Controllers"] = ("Controllers", "Phase 2",
            "USB/Bluetooth discovery, identification, reconnect handling and the device list land in Phase 2. The simulated provider is already available for tests."),
        ["Profiles"] = ("Profiles", "Phase 4",
            "Profile CRUD, import/export, validation and migration are implemented in PICXY.Pad.Profiles (backend); the UI arrives in Phase 4."),
        ["MappingStudio"] = ("Mapping Studio", "Phase 4",
            "Button/axis/trigger mapping, conflict detection and the response-curve editor arrive in Phase 4. Mapping math is already implemented and unit-tested in PICXY.Pad.Engine."),
        ["GameLibrary"] = ("Game Library", "Phase 4",
            "Process-based game detection (no injection, no memory access) is implemented in PICXY.Pad.Games; the library UI arrives in Phase 4."),
        ["Macros"] = ("Macros", "Phase 4",
            "Deterministic, cancellable macro editor and scheduler arrive in Phase 4 with guaranteed release-all."),
        ["InputMonitor"] = ("Input Monitor", "Phase 2",
            "Live input visualization arrives in Phase 2 together with device discovery."),
        ["Calibration"] = ("Calibration", "Phase 4",
            "Stick/trigger calibration, drift diagnostics and data-driven deadzone recommendations arrive in Phase 4."),
        ["Motion"] = ("Motion & Gyroscope", "Phase 6",
            "Gyro/accelerometer configuration arrives in Phase 6 for controllers that genuinely expose motion sensors."),
        ["Touchpad"] = ("Touchpad", "Phase 6",
            "Touchpad-to-mouse/stick and gestures arrive in Phase 6 for compatible devices only."),
        ["Haptics"] = ("Haptics & Lighting", "Phase 6",
            "Vibration, lighting and adaptive triggers arrive in Phase 6 — only for verified, hardware-tested protocols."),
        ["VirtualController"] = ("Virtual Controller", "Phase 5",
            "Backend audit (HIDMaestro, TD-005) is in progress. The backend abstraction exists; no virtual device is created until a backend is verified."),
        ["OutputRouting"] = ("Advanced Output Routing", "Phase 5",
            "Output routing, slot assignment and feedback-loop prevention arrive in Phase 5."),
        ["Drivers"] = ("Drivers & Components", "Phase 7",
            "Read-only component detection and signature verification are implemented; install/repair/remove with consent and rollback arrive in Phase 7."),
        ["Diagnostics"] = ("Diagnostics", "Phase 6",
            "Structured bounded logging is implemented (PICXY.Pad.Diagnostics). The full diagnostics center UI arrives in Phase 6."),
        ["Appearance"] = ("Appearance", "Phase 1",
            "Theme engine (Dark/AMOLED/Light) and design tokens are live. Accent picker and custom themes complete in Phase 1 UI polish."),
        ["Settings"] = ("Settings", "Phase 1",
            "Settings schema and persistence are implemented in Core/Infrastructure; the settings UI completes in Phase 1."),
    };

    public ModulePage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        var tag = e.Parameter as string ?? "Unknown";
        if (Modules.TryGetValue(tag, out var info))
        {
            TitleText.Text = info.Title;
            PhaseText.Text = info.Phase;
            StatusText.Text = info.Status;
        }
        else
        {
            TitleText.Text = tag;
            PhaseText.Text = "Unknown module";
            StatusText.Text = "This module is not part of the roadmap.";
        }
    }
}
