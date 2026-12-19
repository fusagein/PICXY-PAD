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
        ["Drivers"] = ("Drivers & Components", "Phase 7",
            "Read-only component detection and signature verification are implemented; install/repair/remove with consent and rollback arrive in Phase 7."),
        ["Appearance"] = ("Appearance", "Phase 7",
            "Theme engine (Dark/AMOLED/Light) and design tokens are live. The appearance UI completes in Phase 7."),
        ["Settings"] = ("Settings", "Phase 7",
            "Settings schema exists in Core; the settings UI and persistence service complete in Phase 7."),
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
