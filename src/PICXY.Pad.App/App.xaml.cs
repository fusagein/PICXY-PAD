using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using PICXY.Pad.App.Services;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Devices;
using PICXY.Pad.Devices.Providers;
using PICXY.Pad.Diagnostics.Logging;
using PICXY.Pad.Engine;
using PICXY.Pad.Engine.Output;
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

        // Device layer (Phase 2): real HID + XInput providers behind one registry.
        services.AddSingleton<IDeviceManager>(_ => new DeviceManager(
            AppPaths.DataDirectory,
            new IDeviceProvider[] { new HidGamepadProvider(), new XInputProvider() }));

        // Output routing: keyboard/mouse via SendInput (virtual backend joins Phase 5).
        services.AddSingleton<IOutputRouter, WindowsSendOutputRouter>();

        // Live controller session (pipeline + scheduler + router).
        services.AddSingleton<InputSession>();

        return services.BuildServiceProvider();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Logger.Info("App", $"PICXY PAD starting (portable={AppPaths.IsPortable})");

        // Kick off the first device scan (events update the UI asynchronously).
        _ = Services.GetRequiredService<IDeviceManager>().RefreshAsync();

        var window = new MainWindow();
        window.Activate();
    }
}
