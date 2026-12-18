using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace PICXY.Pad.App.Views;

/// <summary>
/// Dashboard: real system status and measured performance (spec §8).
/// Never fabricates measurements — values come from the live process.
/// </summary>
public sealed partial class DashboardPage : Page
{
    private readonly DispatcherTimer _timer;
    private TimeSpan _lastCpuTime;
    private DateTimeOffset _lastSample;
    private double _lastCpuPercent;

    public DashboardPage()
    {
        InitializeComponent();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => SamplePerformance();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        SamplePerformance();
        _timer.Start();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _timer.Stop(); // stop sampling when the page is not visible (idle cost)
    }

    private void SamplePerformance()
    {
        var proc = Process.GetCurrentProcess();
        var now = DateTimeOffset.UtcNow;

        // CPU: delta of total processor time over wall-clock delta, across all cores.
        var cpuDelta = proc.TotalProcessorTime - _lastCpuTime;
        var wallDelta = now - _lastSample;
        if (wallDelta > TimeSpan.FromMilliseconds(100))
        {
            _lastCpuPercent = cpuDelta.TotalMilliseconds /
                              wallDelta.TotalMilliseconds /
                              Environment.ProcessorCount * 100.0;
            _lastCpuTime = proc.TotalProcessorTime;
            _lastSample = now;
        }

        var memMb = proc.WorkingSet64 / (1024.0 * 1024.0);
        PerfText.Text = $"CPU {_lastCpuPercent:F1}%  ·  Memory {memMb:F0} MB  ·  " +
                        $"Cycles {Environment.TickCount64 / 1000}s uptime";
    }

    private void GoControllers_Click(object sender, RoutedEventArgs e) => NavigateTo("Controllers");
    private void GoProfiles_Click(object sender, RoutedEventArgs e) => NavigateTo("Profiles");
    private void GoMapping_Click(object sender, RoutedEventArgs e) => NavigateTo("MappingStudio");
    private void GoMonitor_Click(object sender, RoutedEventArgs e) => NavigateTo("InputMonitor");
    private void GoDrivers_Click(object sender, RoutedEventArgs e) => NavigateTo("Drivers");
    private void GoDiagnostics_Click(object sender, RoutedEventArgs e) => NavigateTo("Diagnostics");

    private void NavigateTo(string tag) => MainWindow.Instance?.NavigateToTag(tag);
}
