namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;

namespace PICXY.Pad.App.Views;

/// <summary>
/// Calibration page (spec §12): captures real RAW stick rest samples from the
/// live session, computes center/drift/recommended deadzone, saves per device,
/// and can apply the recommendation to the active profile (Phase 4).
/// </summary>
public sealed partial class CalibrationPage : Page
{
    private const int SampleCount = 250;      // ~1 s at 4 ms cadence
    private const int SampleIntervalMs = 4;

    private readonly InputSession _session;
    private readonly ICalibrationService _calibration;
    private readonly IProfileStore _store;
    private readonly IProfileResolver _resolver;
    private readonly DispatcherTimer _timer;

    private DeviceCalibration? _measured;
    private DeviceCalibration? _loaded;
    private bool _capturing;

    public CalibrationPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<InputSession>();
        _calibration = App.Services.GetRequiredService<ICalibrationService>();
        _store = App.Services.GetRequiredService<IProfileStore>();
        _resolver = App.Services.GetRequiredService<IProfileResolver>();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += (_, _) => RenderLive();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        UpdateEmptyState();
        if (!_capturing) _timer.Start();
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
        CaptureButton.IsEnabled = active && !_capturing;
    }

    private void RenderLive()
    {
        if (!_session.IsActive)
        {
            UpdateEmptyState();
            _timer.Stop();
            return;
        }

        var raw = _session.RawSnapshot();
        LiveText.Text =
            $"L ({raw.LeftStickX:+0.00;-0.00;0.00}, {raw.LeftStickY:+0.00;-0.00;0.00})   " +
            $"R ({raw.RightStickX:+0.00;-0.00;0.00}, {raw.RightStickY:+0.00;-0.00;0.00})";
        LiveRawText.Text =
            $"triggers L {raw.LeftTrigger:P0} · R {raw.RightTrigger:P0} — " +
            "rest the sticks and capture; drift beyond 5% is flagged.";
    }

    private async void Capture_Click(object sender, RoutedEventArgs e)
    {
        if (_capturing || !_session.IsActive) return;

        _capturing = true;
        CaptureButton.IsEnabled = false;
        CaptureButton.Content = "Capturing… keep sticks untouched";
        ShowStatus("Capturing raw rest samples — do not touch the sticks.");

        try
        {
            var left = new List<(float X, float Y)>(SampleCount);
            var right = new List<(float X, float Y)>(SampleCount);

            for (int i = 0; i < SampleCount; i++)
            {
                var raw = _session.RawSnapshot();
                left.Add((raw.LeftStickX, raw.LeftStickY));
                right.Add((raw.RightStickX, raw.RightStickY));
                await Task.Delay(SampleIntervalMs);
            }

            string deviceId = _session.DeviceId ?? "unknown-device";
            var leftResult = _calibration.Compute(deviceId, left);
            var rightResult = _calibration.Compute(deviceId, right);

            _measured = new DeviceCalibration
            {
                DeviceId = deviceId,
                LeftStick = leftResult,
                RightStick = rightResult,
                CapturedUtc = DateTimeOffset.UtcNow,
            };

            ResultCard.Visibility = Visibility.Visible;
            ResultText.Text =
                $"Left: center ({leftResult.CenterX:+0.000;-0.000;0.000}, " +
                $"{leftResult.CenterY:+0.000;-0.000;0.000}) · peak drift {leftResult.DriftPeak:P1} · " +
                $"RMS {leftResult.DriftRms:P1} · {leftResult.SampleCount} samples\n" +
                $"Right: center ({rightResult.CenterX:+0.000;-0.000;0.000}, " +
                $"{rightResult.CenterY:+0.000;-0.000;0.000}) · peak drift {rightResult.DriftPeak:P1} · " +
                $"RMS {rightResult.DriftRms:P1} · {rightResult.SampleCount} samples\n" +
                $"Recommended deadzone → left {leftResult.RecommendedDeadzone:F3}, " +
                $"right {rightResult.RecommendedDeadzone:F3}";

            bool anyDrift = leftResult.HasDrift || rightResult.HasDrift;
            DriftText.Text = anyDrift
                ? "⚠ Notable rest drift detected (>5% deflection). Applying the recommended " +
                  "deadzone is advised for this device."
                : "Rest state is stable — no notable drift detected.";

            ShowStatus("Capture complete. Save to keep it for this device.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Capture failed: {ex.Message}", error: true);
        }
        finally
        {
            _capturing = false;
            CaptureButton.Content = "Capture Rest State (1 s)";
            UpdateEmptyState();
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_measured is null)
        {
            ShowStatus("Capture first — nothing to save.", error: true);
            return;
        }
        try
        {
            await _calibration.SaveAsync(_measured);
            ShowStatus($"Saved calibration for {_measured.DeviceId}.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Save failed: {ex.Message}", error: true);
        }
    }

    private async void Load_Click(object sender, RoutedEventArgs e)
    {
        string? deviceId = _session.DeviceId;
        if (deviceId is null)
        {
            ShowStatus("Start a session to identify the device.", error: true);
            return;
        }

        _loaded = await _calibration.LoadAsync(deviceId);
        if (_loaded is null)
        {
            ShowStatus($"No saved calibration for {deviceId}.");
            return;
        }

        ResultCard.Visibility = Visibility.Visible;
        var l = _loaded.LeftStick;
        var r = _loaded.RightStick;
        ResultText.Text =
            $"Saved capture from {_loaded.CapturedUtc.ToLocalTime():g}\n" +
            (l is null ? "" :
                $"Left: peak drift {l.DriftPeak:P1} · recommended deadzone {l.RecommendedDeadzone:F3}\n") +
            (r is null ? "" :
                $"Right: peak drift {r.DriftPeak:P1} · recommended deadzone {r.RecommendedDeadzone:F3}");
        DriftText.Text = "Loaded from disk. Apply writes the recommendation into the active profile.";
        ShowStatus("Loaded saved calibration.");
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        string? deviceId = _session.DeviceId;
        if (deviceId is null)
        {
            ShowStatus("Start a session to identify the device.", error: true);
            return;
        }
        await _calibration.DeleteAsync(deviceId);
        _loaded = null;
        ShowStatus($"Deleted saved calibration for {deviceId}.");
    }

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        var source = _measured ?? _loaded;
        if (source?.LeftStick is null || source.RightStick is null)
        {
            ShowStatus("Capture or load calibration first.", error: true);
            return;
        }

        var profile = _resolver.ActiveProfile;
        if (profile is null)
        {
            ShowStatus("No active profile — activate one on the Profiles page.", error: true);
            return;
        }

        profile.LeftStick.Deadzone = source.LeftStick.RecommendedDeadzone;
        profile.RightStick.Deadzone = source.RightStick.RecommendedDeadzone;

        try
        {
            await _store.SaveAsync(profile);
            // Push the edited profile into the live session (hot-swap via resolver).
            await _resolver.SetActiveAsync(profile.Id);
            ShowStatus(
                $"Applied deadzone L {source.LeftStick.RecommendedDeadzone:F3} / " +
                $"R {source.RightStick.RecommendedDeadzone:F3} to '{profile.Name}' and saved.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Apply failed: {ex.Message}", error: true);
        }
    }

    private void ShowStatus(string? message, bool error = false)
    {
        StatusBorder.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        StatusText.Text = message ?? "";
        StatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            error ? "AccentBrush" : "SoftTextBrush"];
    }
}
