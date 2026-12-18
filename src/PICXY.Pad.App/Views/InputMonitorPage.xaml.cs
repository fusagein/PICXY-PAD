namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;

/// <summary>
/// Live input monitor (spec §15): buttons, sticks, triggers, raw-vs-transformed,
/// measured frequency. Visual refresh (~30 Hz) is decoupled from input
/// processing; Pause stops only the visuals, never the engine.
/// </summary>
public sealed partial class InputMonitorPage : Page
{
    private const double StickRadius = 62;   // half of 140 minus thumb margin
    private const double ThumbHalf = 8;

    private readonly InputSession _session;
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<ButtonId, Border> _chips = [];
    private Ellipse _leftThumb = null!;
    private Ellipse _rightThumb = null!;
    private bool _paused;

    public InputMonitorPage()
    {
        InitializeComponent();

        _session = App.Services.GetRequiredService<InputSession>();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; // ~30 Hz visuals
        _timer.Tick += (_, _) => Render();

        BuildButtonChips();
        BuildStickVisuals();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _session.Ended += OnSessionEnded;
        UpdateEmptyState();
        if (!_paused) _timer.Start();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _session.Ended -= OnSessionEnded;
        _timer.Stop(); // leaving the page stops visuals only
    }

    private void OnSessionEnded(object? sender, string reason)
        => DispatcherQueue.TryEnqueue(UpdateEmptyState);

    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        _paused = !_paused;
        PauseButton.Content = _paused ? "Resume Visuals" : "Pause Visuals";
        if (_paused) _timer.Stop();
        else if (IsLoaded) _timer.Start();
    }

    private async void Stop_Click(object sender, RoutedEventArgs e)
        => await _session.StopAsync("user-stop");

    private void UpdateEmptyState()
    {
        bool active = _session.IsActive;
        EmptyState.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        MonitorRoot.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        StatsText.Text = active ? "" : "session inactive";
    }

    private void Render()
    {
        if (!_session.IsActive)
        {
            UpdateEmptyState();
            _timer.Stop();
            return;
        }

        var state = _session.Snapshot();
        var raw = _session.RawSnapshot();

        // ---- Buttons (transformed) ----
        foreach (var (button, chip) in _chips)
        {
            bool pressed = state.Buttons != 0 && Buttons.IsPressed(state.Buttons, button);
            chip.Background = pressed
                ? (Brush)Application.Current.Resources["AccentBrush"]
                : (Brush)Application.Current.Resources["InnerSurfaceBrush"];
        }
        RawButtonsText.Text = state.Buttons == 0
            ? "Raw: (released)"
            : $"Raw mask: 0x{raw.Buttons:X}  →  transformed: 0x{state.Buttons:X}";

        // ---- Sticks ----
        PositionThumb(_leftThumb, state.LeftStickX, state.LeftStickY);
        PositionThumb(_rightThumb, state.RightStickX, state.RightStickY);
        LeftStickText.Text = $"L: {state.LeftStickX:F2}, {state.LeftStickY:F2}";
        RightStickText.Text = $"R: {state.RightStickX:F2}, {state.RightStickY:F2}";
        RawSticksText.Text =
            $"Raw: L({raw.LeftStickX:F2},{raw.LeftStickY:F2})  " +
            $"R({raw.RightStickX:F2},{raw.RightStickY:F2})  ·  D-pad({state.DPadX:F2},{state.DPadY:F2})";

        // ---- Triggers ----
        LeftTriggerBar.Value = state.LeftTrigger;
        RightTriggerBar.Value = state.RightTrigger;
        LeftTriggerText.Text = $"{state.LeftTrigger:P0}";
        RightTriggerText.Text = $"{state.RightTrigger:P0}";

        // ---- Engine stats (measured) ----
        EngineText.Text =
            $"{_session.MeasuredHz:F0} Hz measured (250 requested)  ·  " +
            $"{_session.LastProcessDurationUs:F1} µs/tick  ·  " +
            $"{_session.CycleCount} cycles  ·  {_session.MissedCycles} missed";

        BatteryText.Text = state.BatteryPercent is { } pct
            ? $"Battery {pct}%{(state.IsCharging ? " (charging)" : "")}"
            : "";

        StatsText.Text = $"device: {_session.DeviceId}";
    }

    // ===== Visual construction (code-built — no binding pitfalls) =====

    private void BuildButtonChips()
    {
        string[] labels =
        [
            "A/South", "B/East", "X/West", "Y/North",
            "LB", "RB", "L3", "R3",
            "Start", "Back", "Guide", "Touchpad",
            "D-Up", "D-Down", "D-Left", "D-Right",
            "L2(btn)", "R2(btn)", "Mute",
        ];
        ButtonId[] order =
        [
            ButtonId.South, ButtonId.East, ButtonId.West, ButtonId.North,
            ButtonId.LeftShoulder, ButtonId.RightShoulder, ButtonId.LeftStick, ButtonId.RightStick,
            ButtonId.Start, ButtonId.Back, ButtonId.Guide, ButtonId.Touchpad,
            ButtonId.DPadUp, ButtonId.DPadDown, ButtonId.DPadLeft, ButtonId.DPadRight,
            ButtonId.LeftTrigger, ButtonId.RightTrigger, ButtonId.Mute,
        ];

        ButtonGrid.ColumnDefinitions.Clear();
        ButtonGrid.RowDefinitions.Clear();
        for (int c = 0; c < 4; c++)
            ButtonGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int r = 0; r < 5; r++)
            ButtonGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (int i = 0; i < order.Length; i++)
        {
            var chip = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 6, 6),
                Background = (Brush)Application.Current.Resources["InnerSurfaceBrush"],
                Child = new TextBlock
                {
                    Text = labels[i],
                    FontSize = 12,
                    Foreground = (Brush)Application.Current.Resources["SoftTextBrush"],
                },
            };
            _chips[order[i]] = chip;
            Grid.SetRow(chip, i / 4);
            Grid.SetColumn(chip, i % 4);
            ButtonGrid.Children.Add(chip);
        }
    }

    private void BuildStickVisuals()
    {
        _leftThumb = BuildStick(LeftStickCanvas);
        _rightThumb = BuildStick(RightStickCanvas);
    }

    private static Ellipse BuildStick(Canvas canvas)
    {
        var ring = new Ellipse
        {
            Width = 124,
            Height = 124,
            Stroke = (Brush)Application.Current.Resources["SoftTextBrush"],
            StrokeThickness = 1,
            Opacity = 0.5,
        };
        Canvas.SetLeft(ring, 8);
        Canvas.SetTop(ring, 8);
        canvas.Children.Add(ring);

        // Crosshair
        var h = new Line
        {
            X1 = 10, Y1 = 70, X2 = 130, Y2 = 70,
            Stroke = (Brush)Application.Current.Resources["SoftTextBrush"],
            StrokeThickness = 1, Opacity = 0.25,
        };
        var v = new Line
        {
            X1 = 70, Y1 = 10, X2 = 70, Y2 = 130,
            Stroke = (Brush)Application.Current.Resources["SoftTextBrush"],
            StrokeThickness = 1, Opacity = 0.25,
        };
        canvas.Children.Add(h);
        canvas.Children.Add(v);

        var thumb = new Ellipse
        {
            Width = ThumbHalf * 2,
            Height = ThumbHalf * 2,
            Fill = (Brush)Application.Current.Resources["AccentBrush"],
        };
        canvas.Children.Add(thumb);
        return thumb;
    }

    private static void PositionThumb(Ellipse thumb, float x, float y)
    {
        // y is +1 = up (our convention) → screen Y decreases upward.
        double cx = 70 + x * (StickRadius - ThumbHalf) - ThumbHalf;
        double cy = 70 - y * (StickRadius - ThumbHalf) - ThumbHalf;
        Canvas.SetLeft(thumb, cx);
        Canvas.SetTop(thumb, cy);
    }
}
