namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Virtual;

namespace PICXY.Pad.App.Views;

/// <summary>
/// Output Routing page (spec §18): engine→virtual routing switch, feedback-loop
/// guard and duplicate-input prevention status, live measured counters, and the
/// emergency release/unhide action (Phase 5).
/// </summary>
public sealed partial class OutputRoutingPage : Page
{
    private readonly VirtualControllerService _service;
    private readonly DispatcherTimer _timer;
    private bool _loading;

    public OutputRoutingPage()
    {
        InitializeComponent();
        _service = App.Services.GetRequiredService<VirtualControllerService>();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Render();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _loading = true;
        RoutingBox.IsChecked = _service.RoutingEnabled;
        _loading = false;
        Render();
        _timer.Start();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _timer.Stop();
    }

    private void Render()
    {
        var slots = _service.GetSlots();
        int attached = slots.Count(s => s.Occupied);

        RouteStateText.Text = attached == 0
            ? "routing: idle (no virtual controller)"
            : $"routing: → {attached} controller(s)";

        ProtectionText.Text =
            $"Feedback-loop guard trips: {_service.FeedbackGuardTrips}  ·  " +
            $"Duplicate-input blocks: {_service.DuplicateInputBlocks}";

        var outputIds = slots.Where(s => s.Occupied)
            .Select(s => s.VirtualDeviceId)
            .Where(id => id is not null)
            .ToList();
        ProtectionDetailText.Text = outputIds.Count == 0
            ? "No output devices registered. When attached, virtual device ids are " +
              "marked output-only and refused as input sources (the app checks before " +
              "opening any device)."
            : "Registered output-only devices: " + string.Join(", ", outputIds);

        CountersText.Text =
            $"States routed to virtual controller: {_service.TotalRoutedStates}";
    }

    private void Routing_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _service.RoutingEnabled = RoutingBox.IsChecked == true;
        ShowStatus(_service.RoutingEnabled
            ? "Output routing ENABLED."
            : "Output routing DISABLED — engine output will not reach virtual controllers.");
        Render();
    }

    private async void Unhide_Click(object sender, RoutedEventArgs e)
    {
        await _service.EmergencyStopAsync();
        ShowStatus("Emergency release done: all virtual controllers detached, recovery " +
                   "state cleared, output route idle. (Physical-device unhide lands with " +
                   "the filtering component in Phase 7.)");
        Render();
    }

    private void ShowStatus(string? message, bool error = false)
    {
        StatusBorder.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        StatusText.Text = message ?? "";
        StatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            error ? "AccentBrush" : "SoftTextBrush"];
    }
}
