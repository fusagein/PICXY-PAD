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
        // Every roadmap module now has a real page (Phases 0–7). This
        // placeholder remains only for unknown navigation tags.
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
