using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PICXY.Pad.App.Services;
using PICXY.Pad.App.Views;
using PICXY.Pad.Core.Interfaces;

namespace PICXY.Pad.App;

/// <summary>
/// Main window: navigation shell only. Pages own their content; the engine is
/// never touched from here beyond service calls (spec §7, §40.6).
/// </summary>
public sealed partial class MainWindow : Window
{
    /// <summary>Single main window instance for cross-page navigation requests.</summary>
    public static MainWindow? Instance { get; private set; }

    private readonly LocalizationService _localization;
    private readonly ISettingsService _settings;
    private readonly TrayIcon _tray;
    private bool _forceExit;

    public MainWindow()
    {
        Instance = this;
        InitializeComponent();

        _localization = App.Services.GetRequiredService<LocalizationService>();
        // Phase 7: honour the persisted language (App loaded settings first).
        _settings = App.Services.GetRequiredService<ISettingsService>();
        _localization.Initialize(_settings.Current.Language);
        _localization.LanguageChanged += (_, _) => ApplyLocalizedTitles();
        ((FrameworkElement)Content).FlowDirection = _localization.IsRightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;

        // Phase 8: tray lifecycle (spec §31) — honour MinimizeToTray /
        // CloseToTray from settings, read live at each event.
        _tray = new TrayIcon(
            onOpen: () => DispatcherQueue.TryEnqueue(ShowFromTray),
            onExit: () => DispatcherQueue.TryEnqueue(() =>
            {
                _forceExit = true;
                Close();
            }));
        AppWindow.Closing += (_, e) =>
        {
            if (_forceExit) return;
            if (_settings.Current.CloseToTray)
            {
                e.Cancel = true;
                AppWindow.Hide();
            }
        };
        AppWindow.Changed += (_, _) =>
        {
            if (_forceExit) return;
            if (_settings.Current.MinimizeToTray &&
                AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter &&
                presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Minimized)
            {
                AppWindow.Hide();
            }
        };

        NavView.ItemInvoked += NavView_ItemInvoked;
        ContentFrame.Navigate(typeof(DashboardPage));
    }

    private void ShowFromTray()
    {
        AppWindow.Show();
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter &&
            presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Minimized)
        {
            presenter.Restore();
        }
        Activate();
    }

    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer is not NavigationViewItem item ||
            item.Tag is not string tag)
            return;

        NavigateToTag(tag);
    }

    /// <summary>Navigate the content frame to a module tag and update the breadcrumb.</summary>
    public void NavigateToTag(string tag)
    {
        Type pageType = tag switch
        {
            "Dashboard" => typeof(DashboardPage),
            "Controllers" => typeof(ControllersPage),
            "InputMonitor" => typeof(InputMonitorPage),
            "About" => typeof(AboutPage),
            // Phase 4: profiles & mapping modules are fully implemented.
            "Profiles" => typeof(ProfilesPage),
            "MappingStudio" => typeof(MappingStudioPage),
            "Calibration" => typeof(CalibrationPage),
            "Macros" => typeof(MacrosPage),
            "GameLibrary" => typeof(GameLibraryPage),
            // Phase 5: virtual controller + output routing.
            "VirtualController" => typeof(VirtualControllerPage),
            "OutputRouting" => typeof(OutputRoutingPage),
            // Phase 6: motion, touchpad, haptics (honest status), diagnostics.
            "Motion" => typeof(MotionPage),
            "Touchpad" => typeof(TouchpadPage),
            "Haptics" => typeof(HapticsPage),
            "Diagnostics" => typeof(DiagnosticsPage),
            // Phase 7: drivers (read-only detection), appearance, settings.
            "Drivers" => typeof(DriversPage),
            "Appearance" => typeof(AppearancePage),
            "Settings" => typeof(SettingsPage),
            // Unknown tags fall through to the honest placeholder page.
            _ => typeof(ModulePage),
        };

        if (pageType == typeof(ModulePage))
            ContentFrame.Navigate(pageType, tag);
        else
            ContentFrame.Navigate(pageType);

        // Keep sidebar selection in sync (programmatic set does not re-raise ItemInvoked).
        foreach (var obj in NavView.MenuItems)
        {
            if (obj is NavigationViewItem navItem && navItem.Tag is string t && t == tag)
            {
                NavView.SelectedItem = navItem;
                BreadcrumbText.Text = navItem.Content?.ToString() ?? tag;
                return;
            }
        }
        BreadcrumbText.Text = tag;
    }

    private void LanguageButton_Click(object sender, RoutedEventArgs e)
    {
        _localization.SetLanguage(_localization.CurrentLanguage == "en" ? "fa" : "en");
        _localization.ApplyResourceSystem();
        ((FrameworkElement)Content).FlowDirection =
            _localization.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        // Persist the choice (Phase 7).
        _ = PersistLanguageAsync(_localization.CurrentLanguage);
    }

    private static async Task PersistLanguageAsync(string language)
    {
        try
        {
            var settings = App.Services.GetRequiredService<ISettingsService>();
            settings.Current.Language = language;
            await settings.SaveAsync();
        }
        catch (Exception ex)
        {
            App.Logger.Warn("App", $"Language persistence failed: {ex.Message}");
        }
    }

    private void ApplyLocalizedTitles()
    {
        // Re-translate visible navigation items without rebuilding the shell.
        foreach (var obj in NavView.MenuItems)
        {
            if (obj is NavigationViewItem navItem && navItem.Tag is string tag)
                navItem.Content = _localization.GetString($"Nav_{tag}");
        }
        BreadcrumbText.Text = _localization.GetString(
            $"Nav_{ContentFrame.CurrentSourcePageType?.Name.Replace("Page", "") ?? "Dashboard"}");
    }
}
