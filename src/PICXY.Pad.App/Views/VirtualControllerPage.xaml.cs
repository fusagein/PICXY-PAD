namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Devices;
using PICXY.Pad.Virtual;
using PICXY.Pad.Virtual.Backends;

namespace PICXY.Pad.App.Views;

/// <summary>
/// Virtual Controller page (spec §17): backend status with honest labels,
/// slot management, attach/detach, simulation mode (clearly marked) and the
/// emergency release. No virtual device is ever claimed when the backend is
/// not configured (TD-005) (Phase 5).
/// </summary>
public sealed partial class VirtualControllerPage : Page
{
    private readonly VirtualControllerService _service;
    private readonly IDeviceManager _devices;
    private bool _subscribed;
    private bool _loadingUi;

    public VirtualControllerPage()
    {
        InitializeComponent();
        _service = App.Services.GetRequiredService<VirtualControllerService>();
        _devices = App.Services.GetRequiredService<IDeviceManager>();

        OutputTypeCombo.Items.Add("Xbox 360");
        OutputTypeCombo.Items.Add("DualShock 4");
        OutputTypeCombo.Items.Add("DualSense");
        OutputTypeCombo.SelectedIndex = 0;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (!_subscribed)
        {
            _service.SlotsChanged += OnSlotsChanged;
            _subscribed = true;
        }
        await RefreshAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        if (_subscribed)
        {
            _service.SlotsChanged -= OnSlotsChanged;
            _subscribed = false;
        }
    }

    private void OnSlotsChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() => _ = RefreshAsync());

    private async Task RefreshAsync()
    {
        try
        {
            var status = await _service.GetStatusAsync();

            StatusPill.Text = status.Status switch
            {
                BackendStatus.NotInstalled => "· unavailable",
                BackendStatus.Ready => "· ready (simulated)",
                BackendStatus.Running => "· running (simulated)",
                BackendStatus.Unhealthy => "· unhealthy",
                BackendStatus.Unsupported => "· unsupported",
                BackendStatus.Error => "· error",
                _ => "",
            };

            BackendText.Text = $"{_service.Backend.Name} — {status.Status}";
            BackendDetailText.Text =
                status.Message + (status.Version is null ? "" : $" (v{status.Version})") +
                (status.RequiresElevation ? " · requires elevation" : "") +
                (status.RequiresReboot ? " · requires reboot" : "");

            // Honest gate: attach only works when a backend reports Ready/Running.
            bool canAttach = status.Status is BackendStatus.Ready or BackendStatus.Running;
            AttachButton.IsEnabled = canAttach;
            AttachReasonText.Text = canAttach
                ? "Attaching creates a device only inside this process" +
                  (_service.Backend is SimulatedVirtualBackend ? " (simulated — not a real Windows device)." : ".")
                : "Attach is disabled: no verified virtual-device backend is installed. " +
                  "TD-005: HIDMaestro license verified as MIT; integration requires its " +
                  "driver to be built and installed with elevation on this machine.";

            _loadingUi = true;
            SimulationBox.IsChecked = _service.Backend is SimulatedVirtualBackend;
            _loadingUi = false;

            FillSources();
            RenderSlots();
            ShowStatus(null);
        }
        catch (BackendException ex)
        {
            ShowStatus($"Backend error: {ex.Message}", error: true);
        }
        catch (Exception ex)
        {
            ShowStatus($"Refresh failed: {ex.Message}", error: true);
        }
    }

    private void FillSources()
    {
        var selected = (SourceCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        SourceCombo.Items.Clear();

        var list = _devices.Devices;
        if (list.Count == 0)
        {
            SourceCombo.Items.Add(new ComboBoxItem
            {
                Content = "(no physical controller found)",
                Tag = null,
            });
            SourceCombo.SelectedIndex = 0;
            return;
        }

        for (int i = 0; i < list.Count; i++)
        {
            SourceCombo.Items.Add(new ComboBoxItem
            {
                Content = $"{list[i].DisplayName} · {list[i].DeviceId}",
                Tag = list[i].DeviceId,
            });
            if (list[i].DeviceId == selected) SourceCombo.SelectedIndex = i;
        }
        if (SourceCombo.SelectedIndex < 0) SourceCombo.SelectedIndex = 0;
    }

    private void RenderSlots()
    {
        SlotsHost.Children.Clear();

        foreach (var slot in _service.GetSlots())
        {
            var card = new Border
            {
                Style = (Style)Application.Current.Resources["CardStyle"],
                Padding = new Thickness(16),
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Spacing = 2 };
            left.Children.Add(new TextBlock
            {
                Text = slot.Occupied
                    ? $"Slot {slot.SlotIndex + 1}  ·  {slot.OutputType}"
                    : $"Slot {slot.SlotIndex + 1}  ·  free",
                Style = (Style)Application.Current.Resources["CardTitleStyle"],
            });
            left.Children.Add(new TextBlock
            {
                Text = slot.Occupied
                    ? $"source: {slot.SourceDeviceId}  ·  {slot.VirtualDeviceId}" +
                      (slot.IsSimulated ? "  ·  SIMULATED" : "")
                    : "no virtual device attached",
                Style = (Style)Application.Current.Resources["CaptionTextStyle"],
                TextWrapping = TextWrapping.Wrap,
            });
            grid.Children.Add(left);

            if (slot.Occupied)
            {
                var detach = new Button { Content = "Detach", Padding = new Thickness(10, 4, 10, 4) };
                int slotIndex = slot.SlotIndex;
                detach.Click += async (_, _) =>
                {
                    try
                    {
                        await _service.DetachAsync(slotIndex);
                        ShowStatus($"Detached slot {slotIndex + 1}.");
                    }
                    catch (Exception ex)
                    {
                        ShowStatus($"Detach failed: {ex.Message}", error: true);
                    }
                };
                Grid.SetColumn(detach, 1);
                grid.Children.Add(detach);
            }

            card.Child = grid;
            SlotsHost.Children.Add(card);
        }
    }

    private async void Simulation_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;

        try
        {
            if (SimulationBox.IsChecked == true)
            {
                await _service.UseBackendAsync(new SimulatedVirtualBackend());
                ShowStatus("Simulation mode ON — fake controllers only, clearly labeled. " +
                           "Nothing is created in Windows.");
            }
            else
            {
                await _service.UseBackendAsync(new UnconfiguredBackend());
                ShowStatus("Simulation mode OFF — virtual output disabled until a verified " +
                           "backend is installed (TD-005).");
            }
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            ShowStatus($"Backend switch failed: {ex.Message}", error: true);
        }
    }

    private async void Attach_Click(object sender, RoutedEventArgs e)
    {
        if (OutputTypeCombo.SelectedItem is not string outputType)
        {
            ShowStatus("Pick an output type.", error: true);
            return;
        }
        if ((SourceCombo.SelectedItem as ComboBoxItem)?.Tag is not string sourceId)
        {
            ShowStatus("Attach needs a physical source controller — connect one on the " +
                       "Controllers page first.", error: true);
            return;
        }

        try
        {
            int slot = await _service.AttachAsync(new VirtualControllerConfiguration
            {
                OutputType = outputType,
                SourceDeviceId = sourceId,
            });
            ShowStatus($"Attached {outputType} into slot {slot + 1} " +
                       (_service.Backend is SimulatedVirtualBackend ? "(simulated)." : "."));
        }
        catch (PicxyException ex)
        {
            ShowStatus(ex.Message, error: true);
        }
        catch (BackendException ex)
        {
            ShowStatus($"Backend refused: {ex.Message}", error: true);
        }
    }

    private async void Emergency_Click(object sender, RoutedEventArgs e)
    {
        await _service.EmergencyStopAsync();
        ShowStatus("Emergency release complete — every virtual controller detached, " +
                   "recovery state cleared.");
        await RefreshAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void ShowStatus(string? message, bool error = false)
    {
        StatusBorder.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        StatusText.Text = message ?? "";
        StatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            error ? "AccentBrush" : "SoftTextBrush"];
    }
}
