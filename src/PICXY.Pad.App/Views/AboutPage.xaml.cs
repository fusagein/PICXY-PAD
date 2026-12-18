using Microsoft.UI.Xaml.Controls;
using PICXY.Pad.Infrastructure.Platform;

namespace PICXY.Pad.App.Views;

/// <summary>About page with real version/runtime/edition data (spec §38).</summary>
public sealed partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();

        var version = typeof(AboutPage).Assembly.GetName().Version;
        VersionText.Text = $"Version {version?.ToString(3) ?? "0.1.0"} (semantic versioning)";
        RuntimeText.Text = $".NET {Environment.Version} · Windows " +
                           Environment.OSVersion.Version;
        EditionText.Text = AppPaths.IsPortable
            ? "Portable Edition — data stored beside the executable."
            : "Installer Edition — data stored in LocalAppData.";
    }
}
