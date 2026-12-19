namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Engine;

/// <summary>
/// Touchpad page (spec §21 / Phase 6): live finger readout with a visual pad
/// plus per-profile touchpad behaviour (off / to mouse / to right stick).
/// </summary>
public sealed partial class TouchpadPage : Page
{
    private readonly InputSession _session;
    private readonly IProfileStore _store;
    private readonly IProfileResolver _resolver;
    private readonly DispatcherTimer _timer;

    public TouchpadPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<InputSession>();
        _store = App.Services.GetRequiredService<IProfileStore>();
        _resolver = App.Services.GetRequiredService<IProfileResolver>();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(66) };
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
        if (raw.TouchPressed)
        {
            TouchStateText.Text = "finger down";
            TouchPosText.Text = $"x {raw.TouchX:P1}   y {raw.TouchY:P1}";

            // Move the indicator inside the 240×150 pad (Canvas coordinates).
            double left = Math.Clamp(raw.TouchX, 0f, 1f) * (240 - 18);
            double top = Math.Clamp(raw.TouchY, 0f, 1f) * (150 - 18);
            Microsoft.UI.Xaml.Controls.Canvas.SetLeft(FingerDot, left);
            Microsoft.UI.Xaml.Controls.Canvas.SetTop(FingerDot, top);
            FingerDot.Visibility = Visibility.Visible;
        }
        else
        {
            TouchStateText.Text = "no finger on the pad";
            TouchPosText.Text = string.Empty;
            FingerDot.Visibility = Visibility.Collapsed;
        }
    }

    private void LoadFromProfile()
    {
        var profile = _resolver.ActiveProfile;
        if (profile is null)
        {
            ApplyButton.IsEnabled = false;
            return;
        }

        ApplyButton.IsEnabled = true;
        var mode = profile.Touch.Mode;
        foreach (var item in ModeCombo.Items)
        {
            if (item is ComboBoxItem ci && (string)ci.Tag! == mode.ToString())
            {
                ModeCombo.SelectedItem = ci;
                break;
            }
        }
        SensitivityBox.Value = profile.Touch.Sensitivity;
        TapClickToggle.IsOn = profile.Touch.TapClicks;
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
        profile.Touch.Mode = selected switch
        {
            "ToMouse" => Core.Models.TouchMode.ToMouse,
            "ToRightStick" => Core.Models.TouchMode.ToRightStick,
            _ => Core.Models.TouchMode.Off,
        };
        profile.Touch.Sensitivity = (float)Math.Clamp(SensitivityBox.Value, 0.1, 4);
        profile.Touch.TapClicks = TapClickToggle.IsOn;

        try
        {
            await _store.SaveAsync(profile);
            await _resolver.SetActiveAsync(profile.Id);
            ShowStatus($"Saved touchpad settings to '{profile.Name}' and applied to the live session.");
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
