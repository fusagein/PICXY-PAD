namespace PICXY.Pad.App;

using Microsoft.UI.Xaml;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Infrastructure.Platform;
using PICXY.Pad.Infrastructure.Settings;
using PICXY.Pad.Profiles;
using PICXY.Pad.Profiles.Storage;

/// <summary>
/// Application entry point. The normal path hands control to WinUI
/// (DISABLE_XAML_GENERATED_MAIN in the csproj); `--self-test` runs a
/// windowless clean-machine verification (spec §29/§30 packaging checks)
/// that exercises the WinAppSDK bootstrap, runtime and our JSON stores,
/// writes selftest.log next to the executable, and exits 0/1.
/// </summary>
public static class Program
{
    private const string InstanceMutexName = @"Local\PICXY_PAD_SingleInstance";
    private const string ActivateEventName = @"Local\PICXY_PAD_Activate";

    private static Mutex? _instanceMutex;

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)))
        {
            Environment.Exit(RunSelfTest());
            return;
        }

        // Single instance (spec §31): a second launch signals the first one
        // to show its window instead of opening a competing session.
        _instanceMutex = new Mutex(true, InstanceMutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            try
            {
                using var signal = EventWaitHandle.OpenExisting(ActivateEventName);
                signal.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                // First instance is mid-shutdown; just exit quietly.
            }
            _instanceMutex.Dispose();
            _instanceMutex = null;
            return;
        }

        using var activateEvent = new EventWaitHandle(
            false, EventResetMode.AutoSignal, ActivateEventName);
        ThreadPool.RegisterWaitForSingleObject(
            activateEvent,
            static (_, _) => MainWindow.Instance?.DispatcherQueue.TryEnqueue(ActivateMainWindow),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        Application.Start(_ => new App());

        _instanceMutex.Dispose();
        _instanceMutex = null;
    }

    private static void ActivateMainWindow()
    {
        var window = MainWindow.Instance;
        if (window is null) return;

        window.AppWindow.Show();
        if (window.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter &&
            presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Minimized)
        {
            presenter.Restore();
        }
        window.Activate();

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        SetForegroundWindow(hwnd);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private static int RunSelfTest()
    {
        string logPath = Path.Combine(AppContext.BaseDirectory, "selftest.log");
        var stages = new List<string>();

        void Mark(string stage)
        {
            stages.Add(stage);
            try { File.WriteAllText(logPath, string.Join(Environment.NewLine, stages)); }
            catch { /* best effort */ }
        }

        try
        {
            Mark($"start ({Environment.ProcessPath})");
            Mark($"data-dir: {AppPaths.DataDirectory} (portable={AppPaths.IsPortable})");

            var settings = new JsonSettingsService();
            settings.LoadAsync().GetAwaiter().GetResult();
            Mark($"settings: ok (theme={settings.Current.Theme}, language={settings.Current.Language})");

            var store = new JsonProfileStore(AppPaths.ProfilesDirectory);
            var profiles = store.LoadAllAsync().GetAwaiter().GetResult();
            Mark($"profiles: {profiles.Count} loaded");

            var resolver = new ProfileResolver(
                store, Path.Combine(AppPaths.ProfilesDirectory, "resolver.json"));
            resolver.LoadStateAsync().GetAwaiter().GetResult();
            Mark($"resolver: ok (active={resolver.ActiveProfile?.Name ?? "none"})");

            Mark("RESULT=OK");
            return 0;
        }
        catch (Exception ex)
        {
            Mark($"RESULT=FAIL {ex}");
            return 1;
        }
    }
}
