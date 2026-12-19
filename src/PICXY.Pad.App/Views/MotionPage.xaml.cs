namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;

/// <summary>
/// Motion &amp; gyroscope page (spec §20 / Phase 6): live raw sensor readout
/// plus per-profile gyro behaviour (off / gyro → right stick).
/// </summary>
public sealed partial class MotionPage : Page
{
    private readonly InputSession _session;
    private readonly IProfileStore _store;
    private readonly IProfileResolver _resolver;
    private readonly DispatcherTimer _timer;

    public MotionPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<InputSession>();
        _store = App.Services.GetRequiredService<IProfileStore>();
        _resolver = App.Services.GetRequiredService<IProfileResolver>();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) => RenderLive();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadFromProfile();
        UpdateEmptyState();
        _timer.Start();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _timer.Stop();
    }

    private void UpdateEmptyState()
    {
        bool active = _session.IsActive;
        EmptyState.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        LiveCard.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        DeviceText.Text = active ? $"device: {_session.DeviceId}" : "no active session";
    }

    private void RenderLive()
    {
        UpdateEmptyState();
        if (!_session.IsActive) return;

        var raw = _session.RawSnapshot();
        GyroText.Text =
            $"gyro  X {raw.GyroRawX,6}   Y {raw.GyroRawY,6}   Z {raw.GyroRawZ,6}";
        AccelText.Text =
            $"accel X {raw.AccelRawX,6}   Y {raw.AccelRawY,6}   Z {raw.AccelRawZ,6}";
        TouchText.Text = raw.TouchPressed
            ? $"touchpad: finger down at ({raw.TouchX:P0}, {raw.TouchY:P0})"
            : "touchpad: no finger";
    }

    private void LoadFromProfile()
    {
        var profile = _resolver.ActiveProfile;
        if (profile is null)
        {
            MotionHint.Text = "No active profile — activate one on the Profiles page.";
            ApplyButton.IsEnabled = false;
            return;
        }

        ApplyButton.IsEnabled = true;
        MotionHint.Text = $"Stored in profile '{profile.Name}' — Apply hot-swaps into the live session.";

        var mode = profile.Motion.Mode;
        foreach (var item in ModeCombo.Items)
        {
            if (item is ComboBoxItem ci && (string)ci.Tag! == mode.ToString())
            {
                ModeCombo.SelectedItem = ci;
                break;
            }
        }
        SensitivityBox.Value = profile.Motion.Sensitivity;
        InvertYToggle.IsOn = profile.Motion.InvertY;
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        var profile = _resolver.ActiveProfile;
        if (profile is null)
        {
            ShowStatus("No active profile — activate one on the Profiles page.", error: true);
            return;
        }

        var selected = (ModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Off";
        profile.Motion.Mode = selected == "ToRightStick" ? GyroMode.ToRightStick : GyroMode.Off;
        profile.Motion.Sensitivity = (float)Math.Clamp(SensitivityBox.Value, 0.1, 4);
        profile.Motion.InvertY = InvertYToggle.IsOn;

        try
        {
            await _store.SaveAsync(profile);
            await _resolver.SetActiveAsync(profile.Id);
            ShowStatus($"Saved gyro settings to '{profile.Name}' and applied to the live session.");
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
