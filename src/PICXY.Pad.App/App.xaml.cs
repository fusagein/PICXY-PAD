using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using PICXY.Pad.App.Services;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Devices;
using PICXY.Pad.Drivers.Detection;
using PICXY.Pad.Devices.Providers;
using PICXY.Pad.Diagnostics.Logging;
using PICXY.Pad.Engine;
using PICXY.Pad.Engine.Output;
using PICXY.Pad.Games;
using PICXY.Pad.Games.Detection;
using PICXY.Pad.Infrastructure.Platform;
using PICXY.Pad.Infrastructure.Settings;
using PICXY.Pad.Profiles;
using PICXY.Pad.Profiles.Calibration;
using PICXY.Pad.Profiles.Macros;
using PICXY.Pad.Profiles.Storage;
using PICXY.Pad.Virtual;
using PICXY.Pad.Virtual.Backends;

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

        // Settings (Phase 7): JSON-backed, atomic writes, corruption-tolerant.
        services.AddSingleton<ISettingsService>(_ => new JsonSettingsService());

        // Drivers & Components (Phase 7): read-only detection probes (spec §23).
        services.AddSingleton<IComponentDetector>(_ => new ComponentDetector(
        [
            new ComponentProbe
            {
                Name = "PICXY PAD executable",
                ExpectedPath = Environment.ProcessPath
                    ?? Path.Combine(AppContext.BaseDirectory, "PICXY.Pad.exe"),
                RequiresSignature = false, // dev builds are unsigned; releases sign
            },
            new ComponentProbe
            {
                Name = "Virtual-controller driver payload (HIDMaestro)",
                ExpectedPath = Path.Combine(AppContext.BaseDirectory, "Drivers", "hidmaestro.sys"),
                RequiresSignature = true,
            },
        ]));

        // Profiles (Phase 4): store, resolver, calibration, macros, game library.
        var dataDir = AppPaths.DataDirectory;
        services.AddSingleton<IProfileStore>(_ =>
            new JsonProfileStore(Path.Combine(dataDir, "profiles")));
        services.AddSingleton<IProfileResolver>(sp => new ProfileResolver(
            sp.GetRequiredService<IProfileStore>(),
            Path.Combine(dataDir, "profiles", "resolver.json")));
        services.AddSingleton<ICalibrationService>(_ =>
            new CalibrationService(Path.Combine(dataDir, "calibration")));

        services.AddSingleton<JsonMacroStore>(_ =>
            new JsonMacroStore(Path.Combine(dataDir, "macros")));
        services.AddSingleton(sp => new MacroPlayer(
            sp.GetRequiredService<InputSession>()));
        services.AddSingleton<IMacroService>(sp => new MacroService(
            sp.GetRequiredService<JsonMacroStore>(),
            sp.GetRequiredService<MacroPlayer>()));

        services.AddSingleton<IGameLibraryStore>(_ =>
            new GameLibraryStore(Path.Combine(dataDir, "games.json")));
        services.AddSingleton<ProcessGameDetectionService>();
        services.AddSingleton<GameProfileSwitchingService>();

        // Virtual controller (Phase 5): honest unconfigured backend until a
        // verified driver backend is integrated (TD-005); UI can enable the
        // clearly-labeled simulated backend for testing.
        services.AddSingleton(_ => new VirtualControllerService(
            new UnconfiguredBackend(),
            Path.Combine(dataDir, "virtual-controllers.json")));

        return services.BuildServiceProvider();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Logger.Info("App", $"PICXY PAD starting (portable={AppPaths.IsPortable})");

        // Phase 7: `--self-test` verifies a clean-machine launch end-to-end
        // (settings + profile store + services) and exits with a code the CI
        // packaging job asserts on. No window is shown.
        if (args.Arguments?.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)) == true)
        {
            RunSelfTest();
            return;
        }

        // Phase 7: load persisted settings and apply theme/accent/language
        // before the window shows (file read is local and fast).
        ApplyPersistedSettings();

        // Kick off the first device scan (events update the UI asynchronously).
        _ = Services.GetRequiredService<IDeviceManager>().RefreshAsync();

        // Phase 4: restore profile selection, then follow game detection.
        var resolver = Services.GetRequiredService<IProfileResolver>();
        _ = RestoreStateAsync(resolver);

        var window = new MainWindow();
        window.Activate();
    }

    private void RunSelfTest()
    {
        int exitCode = 0;
        try
        {
            var settingsService = Services.GetRequiredService<ISettingsService>();
            settingsService.LoadAsync().GetAwaiter().GetResult();

            var profiles = Services.GetRequiredService<IProfileStore>();
            profiles.LoadAllAsync().GetAwaiter().GetResult();

            var resolver = Services.GetRequiredService<IProfileResolver>();
            if (resolver is ProfileResolver concrete)
                concrete.LoadStateAsync().GetAwaiter().GetResult();

            Logger.Info("SelfTest",
                $"OK (portable={AppPaths.IsPortable}, profiles loaded, settings loaded).");
        }
        catch (Exception ex)
        {
            Logger.Error("SelfTest", "FAILED", ex);
            exitCode = 1;
        }
        finally
        {
            Environment.Exit(exitCode);
        }
    }

    private void ApplyPersistedSettings()
    {
        try
        {
            var settingsService = Services.GetRequiredService<ISettingsService>();
            settingsService.LoadAsync().GetAwaiter().GetResult();
            var settings = settingsService.Current;

            Services.GetRequiredService<ThemeService>().Apply(settings.Theme);
            Services.GetRequiredService<ThemeService>().ApplyAccent(settings.AccentColor);
            Services.GetRequiredService<LocalizationService>().Initialize(settings.Language);

            Logger.Info("App",
                $"Settings loaded (theme={settings.Theme}, language={settings.Language}).");
        }
        catch (Exception ex)
        {
            Logger.Error("App", "Settings apply failed — continuing with defaults", ex);
        }
    }

    private async Task RestoreStateAsync(IProfileResolver resolver)
    {
        try
        {
            if (resolver is ProfileResolver concrete)
                await concrete.LoadStateAsync().ConfigureAwait(false);

            // Keep the live session in sync with profile switches (hot-swap).
            var session = Services.GetRequiredService<InputSession>();
            resolver.ActiveProfileChanged += (_, e) =>
            {
                if (e.Profile is not null && session.IsActive)
                    session.UpdateProfile(e.Profile);
            };

            // Process-based auto profile switching (2 s scan — no injection).
            var switching = Services.GetRequiredService<GameProfileSwitchingService>();
            await switching.ReloadAsync().ConfigureAwait(false);
            switching.StartBackgroundScan(TimeSpan.FromSeconds(2));

            // Virtual controller: recover slots from a previous run and route
            // engine output (no-op while no controller is attached).
            var virtualService = Services.GetRequiredService<VirtualControllerService>();
            await virtualService.RecoverAsync().ConfigureAwait(false);
            session.SetStateSink(virtualService.RouteState);

            Logger.Info("App", "Profile resolver + game switching restored.");
        }
        catch (Exception ex)
        {
            Logger.Error("App", "State restore failed", ex);
        }
    }
}
