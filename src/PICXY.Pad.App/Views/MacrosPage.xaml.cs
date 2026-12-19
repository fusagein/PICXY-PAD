namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

namespace PICXY.Pad.App.Views;

/// <summary>
/// Macros page (spec §13): editor for deterministic macros (delay + press /
/// release steps) with play/stop against the live session and guaranteed
/// release-all (Phase 4).
/// </summary>
public sealed partial class MacrosPage : Page
{
    private readonly IMacroService _macros;
    private IReadOnlyList<MacroDefinition> _all = [];
    private MacroDefinition? _working;
    private bool _subscribed;

    public MacrosPage()
    {
        InitializeComponent();
        _macros = App.Services.GetRequiredService<IMacroService>();

        foreach (var button in Enum.GetValues<ButtonId>())
            StepButtonCombo.Items.Add(button.ToString());
        StepButtonCombo.SelectedIndex = 0;

        StepStateCombo.Items.Add("Press");
        StepStateCombo.Items.Add("Release");
        StepStateCombo.SelectedIndex = 0;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (!_subscribed)
        {
            _macros.StateChanged += OnMacroStateChanged;
            _subscribed = true;
        }
        UpdateStateText();
        await ReloadAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        if (_subscribed)
        {
            _macros.StateChanged -= OnMacroStateChanged;
            _subscribed = false;
        }
    }

    private void OnMacroStateChanged(object? sender, MacroStateChangedEventArgs e) =>
        DispatcherQueue.TryEnqueue(UpdateStateText);

    private void UpdateStateText() =>
        StateText.Text = _macros.IsPlaying
            ? $"playing: {_macros.PlayingMacroId}"
            : "idle";

    private async Task ReloadAsync()
    {
        try
        {
            _all = await _macros.LoadAllAsync();
            RenderList();
            if (_working is not null)
                _working = _all.FirstOrDefault(m => m.Id == _working.Id);
            RenderEditor();
            ShowStatus(null);
        }
        catch (Exception ex)
        {
            ShowStatus($"Load failed: {ex.Message}", error: true);
        }
    }

    private void RenderList()
    {
        MacroListHost.Children.Clear();

        if (_all.Count == 0)
        {
            MacroListHost.Children.Add(new TextBlock
            {
                Text = "No macros yet. Create one, then bind it in Mapping Studio " +
                       "(target type: Macro) to fire it from a controller button.",
                Style = (Style)Application.Current.Resources["CaptionTextStyle"],
                TextWrapping = TextWrapping.Wrap,
            });
            return;
        }

        foreach (var macro in _all)
        {
            bool selected = _working?.Id == macro.Id;
            var button = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 8, 12, 8),
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = macro.Name,
                            FontWeight = selected
                                ? Microsoft.UI.Text.FontWeights.SemiBold
                                : Microsoft.UI.Text.FontWeights.Normal,
                        },
                        new TextBlock
                        {
                            Text = $"{macro.Steps.Count} steps · {macro.TotalDelayMs} ms",
                            FontSize = 11,
                            Opacity = 0.7,
                        },
                    },
                },
            };
            button.Click += (_, _) =>
            {
                _working = macro;
                RenderList();
                RenderEditor();
            };
            MacroListHost.Children.Add(button);
        }
    }

    private void RenderEditor()
    {
        StepsHost.Children.Clear();
        bool hasMacro = _working is not null;

        NameBox.IsEnabled = hasMacro;
        PlayButton.IsEnabled = hasMacro;
        if (!hasMacro)
        {
            NameBox.Text = "";
            StepsHost.Children.Add(new TextBlock
            {
                Text = "Select or create a macro to edit its steps.",
                Style = (Style)Application.Current.Resources["CaptionTextStyle"],
            });
            return;
        }

        NameBox.Text = _working!.Name;

        if (_working.Steps.Count == 0)
        {
            StepsHost.Children.Add(new TextBlock
            {
                Text = "No steps yet — add one below.",
                Style = (Style)Application.Current.Resources["CaptionTextStyle"],
            });
            return;
        }

        for (int i = 0; i < _working.Steps.Count; i++)
            StepsHost.Children.Add(BuildStepRow(_working.Steps[i], i));
    }

    private UIElement BuildStepRow(MacroStep step, int index)
    {
        var row = new Border
        {
            Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
                "InnerSurfaceBrush"],
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6, 10, 6),
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var delay = new TextBox
        {
            Width = 76,
            Text = step.DelayMs.ToString(),
            Margin = new Thickness(0, 0, 8, 0),
        };
        delay.LostFocus += (_, _) =>
        {
            if (int.TryParse(delay.Text, out var ms) && ms >= 0 && ms <= 60_000)
                step.DelayMs = ms;
            else
                delay.Text = step.DelayMs.ToString();
        };
        Grid.SetColumn(delay, 0);
        grid.Children.Add(delay);

        var buttonCombo = new ComboBox { Width = 150, Margin = new Thickness(0, 0, 8, 0) };
        foreach (var button in Enum.GetValues<ButtonId>())
            buttonCombo.Items.Add(button.ToString());
        buttonCombo.SelectedItem = step.Button.ToString();
        buttonCombo.SelectionChanged += (_, _) =>
        {
            if (buttonCombo.SelectedItem is string name &&
                Enum.TryParse<ButtonId>(name, out var parsed))
                step.Button = parsed;
        };
        Grid.SetColumn(buttonCombo, 1);
        grid.Children.Add(buttonCombo);

        var stateCombo = new ComboBox { Width = 96, Margin = new Thickness(0, 0, 8, 0) };
        stateCombo.Items.Add("Press");
        stateCombo.Items.Add("Release");
        stateCombo.SelectedIndex = step.Press ? 0 : 1;
        stateCombo.SelectionChanged += (_, _) => step.Press = stateCombo.SelectedIndex == 0;
        Grid.SetColumn(stateCombo, 2);
        grid.Children.Add(stateCombo);

        var label = new TextBlock
        {
            Text = $"step {index + 1}",
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.6,
            FontSize = 12,
        };
        Grid.SetColumn(label, 3);
        grid.Children.Add(label);

        var delete = new Button { Content = "✕", Padding = new Thickness(8, 2, 8, 2) };
        delete.Click += (_, _) =>
        {
            _working?.Steps.Remove(step);
            RenderEditor();
        };
        Grid.SetColumn(delete, 4);
        grid.Children.Add(delete);

        row.Child = grid;
        return row;
    }

    private void AddStep_Click(object sender, RoutedEventArgs e)
    {
        if (_working is null)
        {
            ShowStatus("Create or select a macro first.", error: true);
            return;
        }
        if (!int.TryParse(DelayBox.Text, out var delay) || delay < 0 || delay > 60_000)
        {
            ShowStatus("Delay must be 0–60000 ms.", error: true);
            return;
        }
        if (StepButtonCombo.SelectedItem is not string name ||
            !Enum.TryParse<ButtonId>(name, out var button))
        {
            ShowStatus("Pick a button.", error: true);
            return;
        }

        _working.Steps.Add(new MacroStep
        {
            DelayMs = delay,
            Button = button,
            Press = StepStateCombo.SelectedIndex == 0,
        });
        RenderEditor();
        ShowStatus(null);
    }

    private async void Play_Click(object sender, RoutedEventArgs e)
    {
        if (_working is null) return;
        try
        {
            // Persist first so PlayAsync can load the validated document.
            await _macros.SaveAsync(_working);
            await _macros.PlayAsync(_working.Id);
            ShowStatus($"Macro '{_working.Name}' finished (all buttons released).");
        }
        catch (PicxyException ex)
        {
            ShowStatus(ex.Message, error: true);
        }
        catch (OperationCanceledException)
        {
            ShowStatus("Playback stopped.");
        }
        finally
        {
            UpdateStateText();
        }
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        _macros.Stop();
        UpdateStateText();
        ShowStatus("Stopped — macro overlay cleared.");
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_working is null) return;
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            ShowStatus("Macro name must not be empty.", error: true);
            return;
        }

        _working.Name = NameBox.Text.Trim();
        if (_working.Steps.Count == 0)
        {
            ShowStatus("Add at least one step before saving.", error: true);
            return;
        }

        try
        {
            await _macros.SaveAsync(_working);
            await ReloadAsync();
            ShowStatus($"Saved '{_working.Name}'.");
        }
        catch (PicxyException ex)
        {
            ShowStatus(ex.Message, error: true);
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_working is null) return;

        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Delete '{_working.Name}'?",
            Content = "This cannot be undone.",
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;

        var id = _working.Id;
        await _macros.DeleteAsync(id);
        _working = null;
        await ReloadAsync();
        ShowStatus("Macro deleted.");
    }

    private async void New_Click(object sender, RoutedEventArgs e)
    {
        var input = new TextBox
        {
            Text = "My Macro",
            Margin = new Thickness(0, 8, 0, 0),
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "New macro",
            Content = input,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        var name = input.Text.Trim();
        if (name.Length == 0) return;

        var macro = new MacroDefinition
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            Steps = [new MacroStep { DelayMs = 0, Button = ButtonId.South, Press = true }],
        };
        await _macros.SaveAsync(macro);
        await ReloadAsync();
        _working = _all.FirstOrDefault(m => m.Id == macro.Id);
        RenderList();
        RenderEditor();
        ShowStatus($"Created '{name}' — edit the steps, then Save.");
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await ReloadAsync();

    private void ShowStatus(string? message, bool error = false)
    {
        StatusBorder.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        StatusText.Text = message ?? "";
        StatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            error ? "AccentBrush" : "SoftTextBrush"];
    }
}
