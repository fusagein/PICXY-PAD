namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Games;
using PICXY.Pad.Games.Detection;

/// <summary>
/// Game Library page (spec §14): entries with process-based detection and
/// automatic profile switching. Detection never injects or reads game memory
/// (TD-012). Edits take effect immediately via the switching service (Phase 4).
/// </summary>
public sealed partial class GameLibraryPage : Page
{
    private readonly IGameLibraryStore _library;
    private readonly GameProfileSwitchingService _switching;
    private readonly ProcessGameDetectionService _detection;
    private readonly IProfileStore _profiles;
    private readonly IProfileResolver _resolver;
    private readonly DispatcherTimer _timer;

    private IReadOnlyList<GameLibraryEntry> _entries = [];
    private IReadOnlyList<ProfileDocument> _profileDocs = [];

    public GameLibraryPage()
    {
        InitializeComponent();
        _library = App.Services.GetRequiredService<IGameLibraryStore>();
        _switching = App.Services.GetRequiredService<GameProfileSwitchingService>();
        _detection = App.Services.GetRequiredService<ProcessGameDetectionService>();
        _profiles = App.Services.GetRequiredService<IProfileStore>();
        _resolver = App.Services.GetRequiredService<IProfileResolver>();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => UpdateActiveGame();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ReloadAsync();
        UpdateActiveGame();
        _timer.Start();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _timer.Stop();
    }

    private async Task ReloadAsync()
    {
        try
        {
            _entries = await _library.LoadAllAsync();
            _profileDocs = await _profiles.LoadAllAsync();
            FillProfileCombo();
            RenderList();
            UpdateActiveGame();
            ShowStatus(null);
        }
        catch (Exception ex)
        {
            ShowStatus($"Load failed: {ex.Message}", error: true);
        }
    }

    private void FillProfileCombo()
    {
        ProfileCombo.Items.Clear();
        ProfileCombo.Items.Add(new ComboBoxItem { Content = "(no profile switch)", Tag = null });
        foreach (var profile in _profileDocs)
            ProfileCombo.Items.Add(new ComboBoxItem { Content = profile.Name, Tag = profile.Id });
        ProfileCombo.SelectedIndex = 0;
    }

    private void UpdateActiveGame()
    {
        var active = _detection.ActiveGame;
        var current = _resolver.ActiveProfile;
        ActiveGameText.Text = active is null
            ? (current is null ? "no game running" : $"profile: {current.Name}")
            : $"running: {active} → profile: {current?.Name ?? "(unchanged)"}";
    }

    private void RenderList()
    {
        LibraryHost.Children.Clear();

        if (_entries.Count == 0)
        {
            LibraryHost.Children.Add(new TextBlock
            {
                Text = "No games yet. Add one and its profile activates automatically " +
                       "while the process runs — and the default profile returns on exit.",
                Style = (Style)Application.Current.Resources["SubtitleTextStyle"],
                TextWrapping = TextWrapping.Wrap,
            });
            return;
        }

        foreach (var entry in _entries)
            LibraryHost.Children.Add(BuildRow(entry));
    }

    private UIElement BuildRow(GameLibraryEntry entry)
    {
        var root = new Border
        {
            Style = (Style)Application.Current.Resources["CardStyle"],
            Padding = new Thickness(16),
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Spacing = 4 };
        left.Children.Add(new TextBlock
        {
            Text = entry.Name,
            Style = (Style)Application.Current.Resources["CardTitleStyle"],
        });
        left.Children.Add(new TextBlock
        {
            Text = $"process: {entry.ProcessName}  ·  " +
                   (entry.ProfileId is null
                       ? "no profile assigned"
                       : $"profile: {_profileDocs.FirstOrDefault(p => p.Id == entry.ProfileId)?.Name ?? "(missing)"}"),
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
        });
        grid.Children.Add(left);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };

        var profileCombo = new ComboBox { Width = 170, VerticalAlignment = VerticalAlignment.Center };
        profileCombo.Items.Add(new ComboBoxItem { Content = "(no profile switch)", Tag = null });
        foreach (var profile in _profileDocs)
            profileCombo.Items.Add(new ComboBoxItem { Content = profile.Name, Tag = profile.Id });
        profileCombo.SelectedIndex = entry.ProfileId is null
            ? 0
            : 1 + Math.Max(0, _profileDocs.ToList().FindIndex(p => p.Id == entry.ProfileId));
        profileCombo.SelectionChanged += async (_, _) =>
        {
            if (profileCombo.SelectedItem is not ComboBoxItem item) return;
            entry.ProfileId = item.Tag as string;
            await PersistAsync(entry);
        };
        actions.Children.Add(profileCombo);

        var autoBox = new CheckBox
        {
            Content = "Auto-switch",
            IsChecked = entry.AutoSwitch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        RoutedEventHandler onAutoChanged = async (_, _) =>
        {
            entry.AutoSwitch = autoBox.IsChecked == true;
            await PersistAsync(entry);
        };
        autoBox.Checked += onAutoChanged;
        autoBox.Unchecked += onAutoChanged;
        actions.Children.Add(autoBox);

        var remove = new Button { Content = "Remove", Padding = new Thickness(10, 4, 10, 4) };
        remove.Click += async (_, _) =>
        {
            await _library.DeleteAsync(entry.Id);
            await _switching.ReloadAsync();
            await ReloadAsync();
            ShowStatus($"Removed '{entry.Name}'.");
        };
        actions.Children.Add(remove);

        Grid.SetColumn(actions, 1);
        grid.Children.Add(actions);
        root.Child = grid;
        return root;
    }

    private async Task PersistAsync(GameLibraryEntry entry)
    {
        try
        {
            await _library.SaveAsync(entry);
            await _switching.ReloadAsync(); // watch list is live
            ShowStatus($"Updated '{entry.Name}'.");
        }
        catch (PicxyException ex)
        {
            ShowStatus(ex.Message, error: true);
        }
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var name = GameNameBox.Text.Trim();
        var process = ProcessBox.Text.Trim();
        if (name.Length == 0 || process.Length == 0)
        {
            ShowStatus("Both display name and process name are required.", error: true);
            return;
        }

        string? profileId = (ProfileCombo.SelectedItem as ComboBoxItem)?.Tag as string;

        var entry = new GameLibraryEntry
        {
            Name = name,
            ProcessName = process,
            ProfileId = profileId,
            AutoSwitch = true,
        };

        try
        {
            await _library.SaveAsync(entry);
            await _switching.ReloadAsync();
            GameNameBox.Text = "";
            ProcessBox.Text = "";
            ProfileCombo.SelectedIndex = 0;
            await ReloadAsync();
            ShowStatus($"Added '{name}' — watching process '{process}'.");
        }
        catch (PicxyException ex)
        {
            ShowStatus(ex.Message, error: true);
        }
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        await _detection.ScanAsync();
        UpdateActiveGame();
        ShowStatus(_detection.ActiveGame is null
            ? "Scan complete — no watched game running."
            : $"Detected: {_detection.ActiveGame}");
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
