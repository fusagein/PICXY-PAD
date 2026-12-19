using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PICXY.Pad.App.Services;
using PICXY.Pad.App.Views;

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

    public MainWindow()
    {
        Instance = this;
        InitializeComponent();

        _localization = App.Services.GetRequiredService<LocalizationService>();
        _localization.Initialize("en");
        _localization.LanguageChanged += (_, _) => ApplyLocalizedTitles();

        NavView.ItemInvoked += NavView_ItemInvoked;
        ContentFrame.Navigate(typeof(DashboardPage));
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
            // Remaining modules render through the parameterized module page —
            // each shows its honest phase status until implemented.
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
        ((FrameworkElement)Content).FlowDirection =
            _localization.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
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
