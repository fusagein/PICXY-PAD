namespace PICXY.Pad.App.Views;

using System.Diagnostics;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PICXY.Pad.App.Services;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Infrastructure.Platform;

/// <summary>
/// Settings page (spec §13): language, reversible per-user startup entry,
/// storage locations and honest privacy/build info. Only controls that are
/// actually wired are shown (spec §40 — no dead buttons).
/// </summary>
public sealed partial class SettingsPage : Page
{
    private readonly ISettingsService _settings;
    private readonly LocalizationService _localization;
    private bool _loading;

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "PICXY PAD";

    public SettingsPage()
    {
        InitializeComponent();

        _settings = App.Services.GetRequiredService<ISettingsService>();
        _localization = App.Services.GetRequiredService<LocalizationService>();

        _loading = true;
        LanguageCombo.Items.Add("English");
        LanguageCombo.Items.Add("فارسی");
        LanguageCombo.SelectedIndex = _settings.Current.Language == "fa" ? 1 : 0;
        MinimizeTrayToggle.IsOn = _settings.Current.MinimizeToTray;
        CloseTrayToggle.IsOn = _settings.Current.CloseToTray;
        _loading = false;

        StartupToggle.IsOn = IsStartupRegistered();
        StorageText.Text =
            $"Mode: {(AppPaths.IsPortable ? "Portable (data beside the executable)" : "Installed (per-user LocalAppData)")} \n" +
            $"Data: {AppPaths.DataDirectory}";

        var asm = Assembly.GetExecutingAssembly().GetName();
        BuildText.Text =
            $"PICXY PAD {asm.Version?.ToString(3) ?? "1.0.0"} · " +
            $".NET {Environment.Version} · {Environment.OSVersion.VersionString} · " +
            $"{System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}";
    }

    private void Language_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        string lang = LanguageCombo.SelectedIndex == 1 ? "fa" : "en";
        _localization.SetLanguage(lang);
        _localization.ApplyResourceSystem();

        if (MainWindow.Instance?.Content is FrameworkElement root)
            root.FlowDirection = _localization.IsRightToLeft
                ? FlowDirection.RightToLeft
                : FlowDirection.LeftToRight;

        _ = PersistAsync(s => s.Language = lang, $"Language set to {lang}.");
    }

    private void Startup_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        try
        {
            if (StartupToggle.IsOn)
                RegisterStartup();
            else
                RemoveStartup();

            _ = PersistAsync(s => s.StartWithWindows = StartupToggle.IsOn,
                StartupToggle.IsOn ? "Will start with Windows (HKCU Run)." : "Startup entry removed.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Startup change failed: {ex.Message}", error: true);
        }
    }

    private static void RegisterStartup()
    {
        string? exe = Environment.ProcessPath
            ?? throw new InvalidOperationException("Executable path unavailable.");
        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKeyPath);
        key.SetValue(RunValueName, $"\"{exe}\"");
    }

    private static void RemoveStartup()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKeyPath);
        key.DeleteValue(RunValueName, throwOnMissingValue: false);
    }

    private static bool IsStartupRegistered()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(RunValueName) is not null;
        }
        catch
        {
            return false;
        }
    }

    private void MinimizeTray_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _ = PersistAsync(s => s.MinimizeToTray = MinimizeTrayToggle.IsOn,
            MinimizeTrayToggle.IsOn ? "Minimize-to-tray on." : "Minimize-to-tray off.");
    }

    private void CloseTray_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _ = PersistAsync(s => s.CloseToTray = CloseTrayToggle.IsOn,
            CloseTrayToggle.IsOn ? "Close button now hides to the tray." : "Close button now exits.");
    }

    private void OpenData_Click(object sender, RoutedEventArgs e) => OpenFolder(AppPaths.DataDirectory);

    private void OpenLogs_Click(object sender, RoutedEventArgs e) => OpenFolder(AppPaths.LogsDirectory);

    private static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            App.Logger.Warn("Settings", $"Open folder failed: {ex.Message}");
        }
    }

    private async Task PersistAsync(Action<AppSettings> mutate, string successMessage)
    {
        try
        {
            mutate(_settings.Current);
            await _settings.SaveAsync();
            ShowStatus(successMessage + " Saved.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Save failed: {ex.Message}", error: true);
        }
    }

    private void ShowStatus(string message, bool error = false)
    {
        StatusText.Text = message;
        StatusText.Opacity = error ? 1 : 0.85;
        StatusBorder.Visibility = Visibility.Visible;
    }
}
