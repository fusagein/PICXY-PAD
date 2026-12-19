namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;
using PICXY.Pad.Engine.Output;
using PICXY.Pad.Engine.Processing;
using PICXY.Pad.Profiles.Validation;

/// <summary>
/// Mapping Studio (spec §11): rule editor with target picker (virtual /
/// keyboard / mouse / macro), conflict explanations, and a response-curve
/// editor driven by the real <see cref="AxisProcessor"/> math (Phase 4).
/// </summary>
public sealed partial class MappingStudioPage : Page
{
    private readonly IProfileStore _store;
    private readonly IProfileResolver _resolver;
    private readonly InputSession _session;
    private readonly IMacroService _macroService;

    private IReadOnlyList<ProfileDocument> _all = [];
    private ProfileDocument? _working;
    private IReadOnlyList<MacroDefinition> _macros = [];
    private bool _loading;

    // Add-rule controls (code-built so the target picker can swap per kind).
    private readonly ComboBox _sourceCombo = new() { MinWidth = 150, PlaceholderText = "Source" };
    private readonly ComboBox _kindCombo = new() { MinWidth = 130, PlaceholderText = "Target type" };
    private readonly ComboBox _behaviorCombo = new() { MinWidth = 110, PlaceholderText = "Behavior" };
    private readonly Panel _targetHost = new StackPanel { Spacing = 0 };
    private readonly ComboBox _targetVirtualCombo = new() { MinWidth = 150, PlaceholderText = "Virtual button" };
    private readonly ComboBox _targetKeyCombo = new() { MinWidth = 150, PlaceholderText = "Keyboard key" };
    private readonly ComboBox _targetMouseCombo = new() { MinWidth = 110, PlaceholderText = "Mouse button" };
    private readonly ComboBox _targetMacroCombo = new() { MinWidth = 170, PlaceholderText = "Macro" };
    private readonly Button _addButton = new() { Content = "Add Rule" };

    // Curve controls.
    private ComboBox _stickCombo = null!;
    private ComboBox _presetCombo = null!;
    private Slider _deadzoneSlider = null!;
    private Slider _antiSlider = null!;
    private Slider _maxSlider = null!;
    private Slider _sensSlider = null!;
    private ComboBox _modeCombo = null!;
    private CheckBox _invertX = null!;
    private CheckBox _invertY = null!;
    private Canvas _curveCanvas = null!;
    private TextBlock _curveReadout = null!;

    public MappingStudioPage()
    {
        InitializeComponent();
        _store = App.Services.GetRequiredService<IProfileStore>();
        _resolver = App.Services.GetRequiredService<IProfileResolver>();
        _session = App.Services.GetRequiredService<InputSession>();
        _macroService = App.Services.GetRequiredService<IMacroService>();

        BuildAddRulePanel();
        BuildCurvePanel();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await LoadAsync();
    }

    // ===== Loading =====

    private async Task LoadAsync()
    {
        try
        {
            _all = await _store.LoadAllAsync();
            _macros = await _macroService.LoadAllAsync();
        }
        catch (Exception ex)
        {
            ShowStatus($"Load failed: {ex.Message}", error: true);
            return;
        }

        _loading = true;
        ProfileCombo.Items.Clear();
        string? preferId = _resolver.ActiveProfile?.Id ?? _all.FirstOrDefault()?.Id;
        int selectedIndex = -1;
        for (int i = 0; i < _all.Count; i++)
        {
            ProfileCombo.Items.Add(new ComboBoxItem
            {
                Content = _all[i].Name,
                Tag = _all[i].Id,
            });
            if (_all[i].Id == preferId) selectedIndex = i;
        }
        ProfileCombo.SelectedIndex = selectedIndex;
        _loading = false;

        if (selectedIndex >= 0) SelectProfile(_all[selectedIndex].Id);
        else
        {
            _working = null;
            RulesHost.Children.Clear();
            ConflictsHost.Children.Clear();
            ShowStatus("No profiles yet — create one on the Profiles page first.");
        }
    }

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfileCombo.SelectedItem is not ComboBoxItem { Tag: string id }) return;
        SelectProfile(id);
    }

    private void SelectProfile(string id)
    {
        _working = _all.FirstOrDefault(p => p.Id == id);
        RenderAll();
    }

    private void RenderAll()
    {
        if (_working is null) return;
        RenderRules();
        RenderConflicts();
        LoadCurveControls();
    }

    // ===== Rule list =====

    private void RenderRules()
    {
        RulesHost.Children.Clear();
        if (_working is null) return;

        if (_working.ButtonMaps.Count == 0)
        {
            RulesHost.Children.Add(new TextBlock
            {
                Text = "No rules — every control passes through unchanged (identity mapping).",
                Style = (Style)Application.Current.Resources["SubtitleTextStyle"],
                TextWrapping = TextWrapping.Wrap,
            });
            return;
        }

        for (int i = 0; i < _working.ButtonMaps.Count; i++)
            RulesHost.Children.Add(BuildRuleRow(_working.ButtonMaps[i], i));
    }

    private UIElement BuildRuleRow(ButtonMappingRule rule, int index)
    {
        var root = new Border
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
            Text = $"{rule.Source}  →  {DescribeTarget(rule)}",
            Style = (Style)Application.Current.Resources["CardTitleStyle"],
        });
        left.Children.Add(new TextBlock
        {
            Text = $"{DescribeBehavior(rule)}{(rule.Enabled ? "" : "  ·  disabled")}",
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
        });
        grid.Children.Add(left);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };

        var enableBox = new CheckBox
        {
            IsChecked = rule.Enabled,
            Content = "Enabled",
            VerticalAlignment = VerticalAlignment.Center,
        };
        RoutedEventHandler onEnabledChanged = (_, _) =>
        {
            if (_working is null) return;
            bool on = enableBox.IsChecked == true;
            if (_working.ButtonMaps[index].Enabled == on) return;
            _working.ButtonMaps[index] = _working.ButtonMaps[index] with { Enabled = on };
            RenderConflicts();
        };
        enableBox.Checked += onEnabledChanged;
        enableBox.Unchecked += onEnabledChanged;
        actions.Children.Add(enableBox);

        var delete = new Button { Content = "Delete", Padding = new Thickness(10, 4, 10, 4) };
        delete.Click += (_, _) =>
        {
            if (_working is null || index >= _working.ButtonMaps.Count) return;
            _working.ButtonMaps.RemoveAt(index);
            RenderAll();
        };
        actions.Children.Add(delete);

        Grid.SetColumn(actions, 1);
        grid.Children.Add(actions);
        root.Child = grid;
        return root;
    }

    private static string DescribeTarget(ButtonMappingRule rule) => rule.TargetKind switch
    {
        MappingTargetKind.VirtualButton => $"virtual {rule.TargetButton}",
        MappingTargetKind.Keyboard => $"key “{rule.Key}”",
        MappingTargetKind.Mouse => $"mouse {rule.MouseButton}",
        MappingTargetKind.Macro => $"macro “{rule.MacroId}”",
        _ => rule.TargetKind.ToString(),
    };

    private static string DescribeBehavior(ButtonMappingRule rule) => rule.Behavior switch
    {
        MappingBehavior.Hold => "Hold — output while pressed",
        MappingBehavior.Toggle => "Toggle — flip on press",
        MappingBehavior.Tap => $"Tap — {MappingProcessor.TapDurationMs} ms pulse",
        MappingBehavior.LongPress => $"Long press — after {MappingProcessor.LongPressThresholdMs} ms",
        _ => rule.Behavior.ToString(),
    };

    // ===== Conflicts =====

    private void RenderConflicts()
    {
        ConflictsHost.Children.Clear();
        if (_working is null) return;

        var messages = new List<string>();
        messages.AddRange(MappingProcessor.DetectConflicts(_working.ButtonMaps));
        messages.AddRange(ProfileValidator.Validate(_working)
            .Where(v => v.StartsWith("Mapping") || v.StartsWith("Duplicate")));

        foreach (var message in messages)
        {
            ConflictsHost.Children.Add(new TextBlock
            {
                Text = "⚠ " + message,
                Style = (Style)Application.Current.Resources["CaptionTextStyle"],
                Foreground = (Brush)Application.Current.Resources["AccentBrush"],
                TextWrapping = TextWrapping.Wrap,
            });
        }
    }

    // ===== Add rule =====

    private void BuildAddRulePanel()
    {
        foreach (var button in Enum.GetValues<ButtonId>())
            _sourceCombo.Items.Add(button.ToString());
        _sourceCombo.SelectedIndex = 0;

        _kindCombo.Items.Add("Virtual button");
        _kindCombo.Items.Add("Keyboard key");
        _kindCombo.Items.Add("Mouse button");
        _kindCombo.Items.Add("Macro");
        _kindCombo.SelectedIndex = 0;
        _kindCombo.SelectionChanged += (_, _) => SwapTargetPicker();

        foreach (var behavior in Enum.GetValues<MappingBehavior>())
            _behaviorCombo.Items.Add(behavior.ToString());
        _behaviorCombo.SelectedIndex = 0;

        foreach (var button in Enum.GetValues<ButtonId>())
            _targetVirtualCombo.Items.Add(button.ToString());
        _targetVirtualCombo.SelectedIndex = 0;

        foreach (var key in ResolvableKeys())
            _targetKeyCombo.Items.Add(key);
        _targetKeyCombo.SelectedIndex = 0;

        foreach (var mouse in new[] { "Left", "Right", "Middle" })
            _targetMouseCombo.Items.Add(mouse);
        _targetMouseCombo.SelectedIndex = 0;

        _addButton.Click += AddRule_Click;

        AddRuleHost.Children.Add(Wrap(_sourceCombo));
        AddRuleHost.Children.Add(new TextBlock
        {
            Text = "→",
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Application.Current.Resources["SoftTextBrush"],
        });
        AddRuleHost.Children.Add(Wrap(_kindCombo));
        AddRuleHost.Children.Add(Wrap(_targetHost));
        AddRuleHost.Children.Add(Wrap(_behaviorCombo));
        AddRuleHost.Children.Add(_addButton);

        SwapTargetPicker();
    }

    private static Border Wrap(UIElement child) => new() { Child = child };

    private void SwapTargetPicker()
    {
        _targetHost.Children.Clear();
        ComboBox current = _kindCombo.SelectedIndex switch
        {
            0 => _targetVirtualCombo,
            1 => _targetKeyCombo,
            2 => _targetMouseCombo,
            _ => _targetMacroCombo,
        };

        if (_kindCombo.SelectedIndex == 3)
        {
            _targetMacroCombo.Items.Clear();
            foreach (var macro in _macros)
                _targetMacroCombo.Items.Add(macro.Name);
            _targetMacroCombo.IsEnabled = _macros.Count > 0;
            _targetMacroCombo.PlaceholderText = _macros.Count > 0
                ? "Macro" : "No macros yet (Macros page)";
        }

        _targetHost.Children.Add(current);
    }

    /// <summary>Only offer keys the output router can actually resolve — never guess.</summary>
    private static IEnumerable<string> ResolvableKeys()
    {
        var keys = new List<string>();
        for (char c = 'A'; c <= 'Z'; c++) keys.Add(c.ToString());
        for (char c = '0'; c <= '9'; c++) keys.Add(c.ToString());
        for (int f = 1; f <= 12; f++) keys.Add($"F{f}");
        keys.AddRange([
            "Space", "Enter", "Escape", "Tab", "Backspace",
            "Shift", "Ctrl", "Alt", "Up", "Down", "Left", "Right",
            "Home", "End", "PageUp", "PageDown", "Insert", "Delete",
        ]);
        return keys.Where(k => WindowsSendOutputRouter.TryResolveVk(k, out _));
    }

    private async void AddRule_Click(object sender, RoutedEventArgs e)
    {
        if (_working is null)
        {
            ShowStatus("Select a profile first.", error: true);
            return;
        }
        if (_sourceCombo.SelectedItem is not string sourceName ||
            !Enum.TryParse<ButtonId>(sourceName, out var source))
        {
            ShowStatus("Pick a source button.", error: true);
            return;
        }
        if (_behaviorCombo.SelectedItem is not string behaviorName ||
            !Enum.TryParse<MappingBehavior>(behaviorName, out var behavior))
        {
            ShowStatus("Pick a behavior.", error: true);
            return;
        }

        ButtonMappingRule? rule = _kindCombo.SelectedIndex switch
        {
            0 when _targetVirtualCombo.SelectedItem is string targetName &&
                   Enum.TryParse<ButtonId>(targetName, out var target)
                => new ButtonMappingRule
                {
                    Source = source,
                    TargetKind = MappingTargetKind.VirtualButton,
                    TargetButton = target,
                    Behavior = behavior,
                },
            1 when _targetKeyCombo.SelectedItem is string key
                => new ButtonMappingRule
                {
                    Source = source,
                    TargetKind = MappingTargetKind.Keyboard,
                    Key = key,
                    Behavior = behavior,
                },
            2 when _targetMouseCombo.SelectedItem is string mouse
                => new ButtonMappingRule
                {
                    Source = source,
                    TargetKind = MappingTargetKind.Mouse,
                    MouseButton = mouse,
                    Behavior = behavior,
                },
            3 when _targetMacroCombo.SelectedIndex >= 0 &&
                   _targetMacroCombo.SelectedIndex < _macros.Count
                => new ButtonMappingRule
                {
                    Source = source,
                    TargetKind = MappingTargetKind.Macro,
                    MacroId = _macros[_targetMacroCombo.SelectedIndex].Id,
                    Behavior = behavior,
                },
            _ => null,
        };

        if (rule is null)
        {
            ShowStatus("Complete the target for the selected type.", error: true);
            return;
        }

        _working.ButtonMaps.Add(rule);
        RenderAll();
        ShowStatus(null);
    }

    // ===== Save =====

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_working is null)
        {
            ShowStatus("No profile selected.", error: true);
            return;
        }

        var errors = ProfileValidator.Validate(_working);
        if (errors.Count > 0)
        {
            ShowStatus("Cannot save: " + string.Join(" ", errors), error: true);
            return;
        }

        try
        {
            await _store.SaveAsync(_working);

            // If this profile is live, refresh the resolver (hot-swap via event).
            if (_resolver.ActiveProfile?.Id == _working.Id)
                await _resolver.SetActiveAsync(_working.Id);

            ShowStatus($"Saved '{_working.Name}' — {_working.ButtonMaps.Count} rule(s).");
        }
        catch (Exception ex)
        {
            ShowStatus($"Save failed: {ex.Message}", error: true);
        }
    }

    // ===== Response curve =====

    private void BuildCurvePanel()
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };

        _stickCombo = new ComboBox { MinWidth = 110, SelectedIndex = 0 };
        _stickCombo.Items.Add("Left stick");
        _stickCombo.Items.Add("Right stick");
        _stickCombo.SelectionChanged += (_, _) => LoadCurveControls();

        _presetCombo = new ComboBox { MinWidth = 130, PlaceholderText = "Preset" };
        _presetCombo.Items.Add("Linear");
        _presetCombo.Items.Add("Smooth");
        _presetCombo.Items.Add("Aggressive");
        _presetCombo.Items.Add("Precise");
        _presetCombo.SelectionChanged += (_, _) => ApplyPreset();

        _modeCombo = new ComboBox { MinWidth = 100 };
        _modeCombo.Items.Add("Radial DZ");
        _modeCombo.Items.Add("Square DZ");
        _modeCombo.SelectionChanged += (_, _) =>
        {
            if (_loading || _working is null || _modeCombo.SelectedIndex < 0) return;
            ActiveStickSettings().DeadzoneMode =
                _modeCombo.SelectedIndex == 1 ? DeadzoneMode.Square : DeadzoneMode.Radial;
            DrawCurve();
        };

        header.Children.Add(new TextBlock
        {
            Text = "Stick",
            VerticalAlignment = VerticalAlignment.Center,
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
        });
        header.Children.Add(_stickCombo);
        header.Children.Add(new TextBlock
        {
            Text = "Preset",
            VerticalAlignment = VerticalAlignment.Center,
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
        });
        header.Children.Add(_presetCombo);
        header.Children.Add(_modeCombo);
        CurveHost.Children.Add(header);

        // Sliders (2 columns).
        var sliderGrid = new Grid();
        sliderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sliderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int r = 0; r < 2; r++)
            sliderGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _deadzoneSlider = MakeSlider(0, 0.5, value =>
        {
            ActiveStickSettings().Deadzone = (float)value;
            DrawCurve();
        });
        _antiSlider = MakeSlider(0, 0.5, value =>
        {
            ActiveStickSettings().AntiDeadzone = (float)value;
            DrawCurve();
        });
        _maxSlider = MakeSlider(0.5, 1, value =>
        {
            ActiveStickSettings().MaxZone = (float)value;
            DrawCurve();
        });
        _sensSlider = MakeSlider(0.1, 3, value =>
        {
            ActiveStickSettings().Sensitivity = (float)value;
            DrawCurve();
        });

        Grid.SetRow(_deadzoneSlider, 0); Grid.SetColumn(_deadzoneSlider, 0);
        Grid.SetRow(_antiSlider, 0); Grid.SetColumn(_antiSlider, 1);
        Grid.SetRow(_maxSlider, 1); Grid.SetColumn(_maxSlider, 0);
        Grid.SetRow(_sensSlider, 1); Grid.SetColumn(_sensSlider, 1);
        sliderGrid.Children.Add(_deadzoneSlider);
        sliderGrid.Children.Add(_antiSlider);
        sliderGrid.Children.Add(_maxSlider);
        sliderGrid.Children.Add(_sensSlider);
        CurveHost.Children.Add(sliderGrid);

        // Invert toggles.
        var toggles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        _invertX = new CheckBox { Content = "Invert X" };
        RoutedEventHandler onInvertX = (_, _) =>
        {
            if (_loading || _working is null) return;
            ActiveStickSettings().InvertX = _invertX.IsChecked == true;
            DrawCurve();
        };
        _invertX.Checked += onInvertX;
        _invertX.Unchecked += onInvertX;

        _invertY = new CheckBox { Content = "Invert Y" };
        RoutedEventHandler onInvertY = (_, _) =>
        {
            if (_loading || _working is null) return;
            ActiveStickSettings().InvertY = _invertY.IsChecked == true;
            DrawCurve();
        };
        _invertY.Checked += onInvertY;
        _invertY.Unchecked += onInvertY;
        toggles.Children.Add(_invertX);
        toggles.Children.Add(_invertY);
        CurveHost.Children.Add(toggles);

        // Curve visualization — computed with the REAL pipeline function.
        _curveCanvas = new Canvas
        {
            Width = 340,
            Height = 170,
            Background = (Brush)Application.Current.Resources["InnerSurfaceBrush"],
        };
        CurveHost.Children.Add(_curveCanvas);

        _curveReadout = new TextBlock
        {
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
            TextWrapping = TextWrapping.Wrap,
        };
        CurveHost.Children.Add(_curveReadout);
    }

    private static Slider MakeSlider(double min, double max, Action<double> onChanged)
    {
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            StepFrequency = 0.01,
            Margin = new Thickness(0, 4, 16, 4),
        };
        slider.ValueChanged += (_, e) =>
        {
            if (e.NewValue == e.OldValue) return;
            onChanged(e.NewValue);
        };
        return slider;
    }

    private StickSettings ActiveStickSettings() =>
        _working is null ? new StickSettings()
        : _stickCombo.SelectedIndex == 1 ? _working.RightStick : _working.LeftStick;

    private void LoadCurveControls()
    {
        if (_working is null) return;
        var settings = ActiveStickSettings();

        _loading = true;
        _deadzoneSlider.Value = settings.Deadzone;
        _antiSlider.Value = settings.AntiDeadzone;
        _maxSlider.Value = settings.MaxZone;
        _sensSlider.Value = settings.Sensitivity;
        _invertX.IsChecked = settings.InvertX;
        _invertY.IsChecked = settings.InvertY;
        _modeCombo.SelectedIndex = settings.DeadzoneMode == DeadzoneMode.Square ? 1 : 0;
        _presetCombo.SelectedIndex = -1;
        _loading = false;

        DrawCurve();
    }

    private void ApplyPreset()
    {
        if (_loading || _working is null || _presetCombo.SelectedIndex < 0) return;

        ActiveStickSettings().Curve = _presetCombo.SelectedIndex switch
        {
            1 => [new CurvePoint { X = 0, Y = 0 }, new CurvePoint { X = 0.25f, Y = 0.18f },
                  new CurvePoint { X = 0.5f, Y = 0.5f }, new CurvePoint { X = 0.75f, Y = 0.82f },
                  new CurvePoint { X = 1, Y = 1 }],
            2 => [new CurvePoint { X = 0, Y = 0 }, new CurvePoint { X = 0.45f, Y = 0.30f },
                  new CurvePoint { X = 0.65f, Y = 0.70f }, new CurvePoint { X = 1, Y = 1 }],
            3 => [new CurvePoint { X = 0, Y = 0 }, new CurvePoint { X = 0.35f, Y = 0.45f },
                  new CurvePoint { X = 0.7f, Y = 0.85f }, new CurvePoint { X = 1, Y = 1 }],
            _ => null, // Linear = identity
        };
        DrawCurve();
    }

    private void DrawCurve()
    {
        if (_working is null || _curveCanvas is null) return;
        var settings = ActiveStickSettings();

        const double w = 340, h = 170, pad = 10;
        double plotW = w - pad * 2, plotH = h - pad * 2;
        _curveCanvas.Children.Clear();

        // Border + identity reference line.
        _curveCanvas.Children.Add(new Rectangle
        {
            Width = plotW,
            Height = plotH,
            Stroke = (Brush)Application.Current.Resources["SoftTextBrush"],
            StrokeThickness = 1,
            Opacity = 0.35,
        });
        Canvas.SetLeft(_curveCanvas.Children[^1], pad);
        Canvas.SetTop(_curveCanvas.Children[^1], pad);

        var reference = new Line
        {
            X1 = pad,
            Y1 = pad + plotH,
            X2 = pad + plotW,
            Y2 = pad,
            Stroke = (Brush)Application.Current.Resources["SoftTextBrush"],
            StrokeThickness = 1,
            Opacity = 0.2,
        };
        _curveCanvas.Children.Add(reference);

        // Real response: run the actual pipeline math for input 0..1.
        var points = new PointCollection();
        float maxOutput = 0;
        for (int i = 0; i <= 40; i++)
        {
            float input = i / 40f;
            var (x, _) = AxisProcessor.ProcessStick(input, 0, settings);
            float output = Math.Clamp(x, 0f, 1f);
            if (x > maxOutput) maxOutput = x;

            double px = pad + input * plotW;
            double py = pad + (1 - output) * plotH;
            points.Add(new Windows.Foundation.Point(px, py));
        }

        var curve = new Polyline
        {
            Points = points,
            Stroke = (Brush)Application.Current.Resources["AccentBrush"],
            StrokeThickness = 2,
        };
        _curveCanvas.Children.Add(curve);

        _curveReadout.Text =
            $"Response computed by the live pipeline · deadzone {settings.Deadzone:F2} · " +
            $"max output at full deflection: {maxOutput:F2}" +
            (maxOutput > 1.001f ? " (clamped to 1.0 in graph)" : "");
    }

    // ===== Status =====

    private void ShowStatus(string? message, bool error = false)
    {
        StatusBorder.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        StatusText.Text = message ?? "";
        StatusText.Foreground = (Brush)Application.Current.Resources[
            error ? "AccentBrush" : "SoftTextBrush"];
    }
}
