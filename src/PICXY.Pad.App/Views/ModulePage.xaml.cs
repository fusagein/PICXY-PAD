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
