using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using PICXY.Pad.App.Services;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Diagnostics.Logging;
using PICXY.Pad.Infrastructure.Platform;

namespace PICXY.Pad.App;

/// <summary>
/// Application entry point. Wires dependency injection, logging, theme and
/// localization services, then activates the main window (spec §31 lifecycle).
/// </summary>
public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    public static RollingFileLogger Logger { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
        Logger = new RollingFileLogger(AppPaths.LogsDirectory);
        Services = ConfigureServices();
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // App services
        services.AddSingleton<ThemeService>();
        services.AddSingleton<LocalizationService>();

        return services.BuildServiceProvider();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Logger.Info("App", $"PICXY PAD starting (portable={AppPaths.IsPortable})");

        var window = new MainWindow();
        window.Activate();
    }
}
