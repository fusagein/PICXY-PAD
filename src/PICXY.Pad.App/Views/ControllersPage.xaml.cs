namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;

/// <summary>
/// Controllers page: real device list from <see cref="IDeviceManager"/> with
/// alias editing, capability display and session connect/disconnect (spec §9).
/// </summary>
public sealed partial class ControllersPage : Page
{
    private readonly IDeviceManager _manager;
    private readonly InputSession _session;
    private bool _subscribed;

    public ControllersPage()
    {
        InitializeComponent();
        _manager = App.Services.GetRequiredService<IDeviceManager>();
        _session = App.Services.GetRequiredService<InputSession>();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (!_subscribed)
        {
            _manager.DeviceChanged += OnDeviceChanged;
            _subscribed = true;
        }
        _ = _manager.RefreshAsync();
        RebuildList();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        if (_subscribed)
        {
            _manager.DeviceChanged -= OnDeviceChanged;
            _subscribed = false;
        }
    }

    private void OnDeviceChanged(object? sender, DevicesChangedEventArgs e)
    {
        // Provider events arrive on background threads.
        DispatcherQueue.TryEnqueue(RebuildList);
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await _manager.RefreshAsync();
        RebuildList();
    }

    private async void StopSession_Click(object sender, RoutedEventArgs e)
    {
        await _session.StopAsync("user-stop");
        RebuildList();
    }

    private void RebuildList()
    {
        var devices = _manager.Devices;
        CountText.Text = devices.Count == 0
            ? "No controllers found"
            : $"{devices.Count} controller(s) · session: " +
              (_session.IsActive ? _session.DeviceId : "none");

        DeviceHost.Children.Clear();

        if (devices.Count == 0)
        {
            DeviceHost.Children.Add(new TextBlock
            {
                Text = "Connect a controller via USB or Bluetooth. " +
                       "Xbox controllers use the XInput path; Sony and generic " +
                       "controllers are detected over HID.",
                Style = (Style)Application.Current.Resources["SubtitleTextStyle"],
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 24, 0, 0),
            });
            return;
        }

        foreach (var info in devices)
            DeviceHost.Children.Add(BuildDeviceCard(info));
    }

    private UIElement BuildDeviceCard(ControllerDeviceInfo info)
    {
        bool isActive = _session.IsActive && _session.DeviceId == info.DeviceId;

        var root = new Border
        {
            Style = (Style)Application.Current.Resources["CardStyle"],
            Padding = new Thickness(16),
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Left: identity + capabilities
        var left = new StackPanel { Spacing = 4 };

        var title = new TextBlock
        {
            Text = info.UserAlias is null
                ? info.DisplayName
                : $"{info.DisplayName}  ·  “{info.UserAlias}”",
            Style = (Style)Application.Current.Resources["CardTitleStyle"],
        };
        left.Children.Add(title);

        left.Children.Add(new TextBlock
        {
            Text = $"{DescribeConnection(info.Connection)}  ·  {info.Provider} provider  ·  " +
                   $"VID_{info.VendorId:X4} PID_{info.ProductId:X4}" +
                   (info.IsSimulated ? "  ·  ⚠️ SIMULATED" : ""),
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
        });

        left.Children.Add(new TextBlock
        {
            Text = $"Capabilities: {DescribeCapabilities(info.Capabilities)}",
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
        });

        // Alias editor row
        var aliasRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 8, 0, 0),
        };
        var aliasBox = new TextBox
        {
            PlaceholderText = "Set alias…",
            Text = info.UserAlias ?? "",
            Width = 220,
            Tag = info.DeviceId,
        };
        aliasBox.LostFocus += AliasBox_LostFocus;
        aliasRow.Children.Add(aliasBox);
        left.Children.Add(aliasRow);

        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        // Right: connect toggle
        var connectBtn = new Button
        {
            Content = isActive ? "Disconnect" : "Connect",
            Tag = info.DeviceId,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (isActive)
            connectBtn.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        connectBtn.Click += Connect_Click;
        Grid.SetColumn(connectBtn, 1);
        grid.Children.Add(connectBtn);

        root.Child = grid;
        return root;
    }

    private void AliasBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox box || box.Tag is not string deviceId) return;
        var current = _manager.GetDevice(deviceId)?.UserAlias ?? "";
        var next = box.Text.Trim();
        if (next == current) return;
        _manager.SetAlias(deviceId, next.Length == 0 ? null : next);
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string deviceId }) return;

        if (_session.IsActive && _session.DeviceId == deviceId)
        {
            await _session.StopAsync("user-disconnect");
            RebuildList();
            return;
        }

        // Duplicate-input prevention (Phase 5): never open our own virtual
        // output device as an input source — that would close the feedback loop.
        var virtualService = App.Services.GetRequiredService<Virtual.VirtualControllerService>();
        if (virtualService.IsOutputDevice(deviceId))
        {
            CountText.Text = "Blocked: that device is a PICXY PAD virtual output — " +
                             "feedback-loop prevention is active.";
            return;
        }

        // Only one live session at a time in Phase 2.
        if (_session.IsActive)
            await _session.StopAsync("switching-device");

        var source = _manager.Open(deviceId);
        if (source is null)
        {
            RebuildList();
            return;
        }

        // Phase 4: start under the resolver's active profile (hot-swappable).
        var resolver = App.Services.GetRequiredService<IProfileResolver>();
        _session.Start(source, profile: resolver.ActiveProfile, frequencyHz: 250);
        RebuildList();
    }

    private static string DescribeConnection(ConnectionType type) => type switch
    {
        ConnectionType.Usb => "USB",
        ConnectionType.Bluetooth => "Bluetooth",
        ConnectionType.Virtual => "Virtual",
        _ => "Unknown transport",
    };

    private static string DescribeCapabilities(DeviceCapability caps)
    {
        var parts = new List<string>();
        if (caps.HasFlag(DeviceCapability.StandardInput)) parts.Add("standard input");
        if (caps.HasFlag(DeviceCapability.AnalogSticks)) parts.Add("analog sticks");
        if (caps.HasFlag(DeviceCapability.Triggers)) parts.Add("triggers");
        if (caps.HasFlag(DeviceCapability.BatteryReporting)) parts.Add("battery");
        if (caps.HasFlag(DeviceCapability.Vibration)) parts.Add("vibration");
        if (caps.HasFlag(DeviceCapability.Gyroscope)) parts.Add("gyro");
        if (caps.HasFlag(DeviceCapability.Touchpad)) parts.Add("touchpad");
        if (caps.HasFlag(DeviceCapability.Lighting)) parts.Add("lighting");
        return parts.Count > 0 ? string.Join(" · ", parts) : "basic HID";
    }
}
