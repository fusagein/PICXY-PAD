using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;

namespace PICXY.Pad.App.Views;

/// <summary>
/// Dashboard: real system status, live device state and measured performance
/// (spec §8). Never fabricates measurements — values come from the live process,
/// the device registry and the active session.
/// </summary>
public sealed partial class DashboardPage : Page
{
    private readonly DispatcherTimer _timer;
    private readonly IDeviceManager _deviceManager;
    private readonly InputSession _session;
    private bool _deviceSubscribed;
    private TimeSpan _lastCpuTime;
    private DateTimeOffset _lastSample;
    private double _lastCpuPercent;

    public DashboardPage()
    {
        InitializeComponent();

        _deviceManager = App.Services.GetRequiredService<IDeviceManager>();
        _session = App.Services.GetRequiredService<InputSession>();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) =>
        {
            SamplePerformance();
            UpdateDeviceStatus();
        };
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (!_deviceSubscribed)
        {
            _deviceManager.DeviceChanged += OnDeviceChanged;
            _deviceSubscribed = true;
        }
        SamplePerformance();
        UpdateDeviceStatus();
        _timer.Start();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        if (_deviceSubscribed)
        {
            _deviceManager.DeviceChanged -= OnDeviceChanged;
            _deviceSubscribed = false;
        }
        _timer.Stop(); // stop sampling when the page is not visible (idle cost)
    }

    private void OnDeviceChanged(object? sender, DevicesChangedEventArgs e)
        => DispatcherQueue.TryEnqueue(UpdateDeviceStatus);

    /// <summary>Live controller count, primary card, engine and battery state.</summary>
    private void UpdateDeviceStatus()
    {
        var devices = _deviceManager.Devices;

        ControllerCountText.Text = devices.Count.ToString();
        ControllerDetailText.Text = devices.Count switch
        {
            0 => "Connect via USB or Bluetooth",
            1 => "1 device detected",
            _ => $"{devices.Count} devices detected",
        };

        // Engine status from the real session.
        if (_session.IsActive)
        {
            EngineStatusText.Text = "Running";
            EngineDetailText.Text =
                $"{_session.MeasuredHz:F0} Hz measured · {_session.CycleCount} cycles";
        }
        else
        {
            EngineStatusText.Text = "Stopped";
            EngineDetailText.Text = "Start a session from Controllers";
        }

        // Primary controller card.
        if (devices.Count == 0)
        {
            PrimaryControllerText.Text =
                "No controller connected. Connect a controller via USB or Bluetooth to begin.";
            BatteryBar.Visibility = Visibility.Collapsed;
            BatteryText.Visibility = Visibility.Collapsed;
            return;
        }

        var primary = devices[0];
        string transport = primary.Connection switch
        {
            ConnectionType.Usb => "USB",
            ConnectionType.Bluetooth => "Bluetooth",
            ConnectionType.Virtual => "Virtual",
            _ => "Unknown transport",
        };
        PrimaryControllerText.Text =
            $"{(primary.UserAlias ?? primary.DisplayName)}  ·  {transport}  ·  " +
            $"VID_{primary.VendorId:X4} PID_{primary.ProductId:X4}" +
            (primary.IsSimulated ? "  ·  SIMULATED" : "") +
            (_session.IsActive && _session.DeviceId == primary.DeviceId ? "  ·  ● live" : "");

        // Battery only when genuinely reported by the device.
        var snap = _session.IsActive ? _session.Snapshot() : null;
        if (snap?.BatteryPercent is { } pct)
        {
            BatteryBar.Value = pct;
            BatteryBar.Visibility = Visibility.Visible;
            BatteryText.Text = pct + "%" + (snap.IsCharging ? " ⚡" : "");
            BatteryText.Visibility = Visibility.Visible;
        }
        else
        {
            BatteryBar.Visibility = Visibility.Collapsed;
            BatteryText.Visibility = Visibility.Collapsed;
        }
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
