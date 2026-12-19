namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Profiles;
using PICXY.Pad.Profiles.Validation;

/// <summary>
/// Profiles page (spec §10): full CRUD, activate/default, rename, duplicate,
/// export/import with validation and migration surfaced honestly (Phase 4).
/// </summary>
public sealed partial class ProfilesPage : Page
{
    private readonly IProfileStore _store;
    private readonly IProfileResolver _resolver;
    private IReadOnlyList<ProfileDocument> _profiles = [];
    private bool _subscribed;

    public ProfilesPage()
    {
        InitializeComponent();
        _store = App.Services.GetRequiredService<IProfileStore>();
        _resolver = App.Services.GetRequiredService<IProfileResolver>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (!_subscribed)
        {
            _resolver.ActiveProfileChanged += OnActiveChanged;
            _subscribed = true;
        }
        await ReloadAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        if (_subscribed)
        {
            _resolver.ActiveProfileChanged -= OnActiveChanged;
            _subscribed = false;
        }
    }

    private void OnActiveChanged(object? sender, ProfileChangedEventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            UpdateHeader();
            RebuildList();
        });

    private async Task ReloadAsync()
    {
        try
        {
            _profiles = await _store.LoadAllAsync();
            UpdateHeader();
            RebuildList();
            ShowStatus(null);
        }
        catch (Exception ex)
        {
            ShowStatus($"Failed to load profiles: {ex.Message}", error: true);
        }
    }

    private void UpdateHeader()
    {
        var active = _resolver.ActiveProfile;
        ActiveText.Text = active is null
            ? "no active profile"
            : $"active: {active.Name} ({(_resolver as ProfileResolver)?.Reason ?? "manual"})";
    }

    private void ShowStatus(string? message, bool error = false)
    {
        StatusBorder.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        StatusText.Text = message ?? "";
        StatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            error ? "AccentBrush" : "SoftTextBrush"];
    }

    private void RebuildList()
    {
        ProfileHost.Children.Clear();

        if (_profiles.Count == 0)
        {
            ProfileHost.Children.Add(new TextBlock
            {
                Text = "No profiles yet. Create one — or import a .json profile " +
                       "exported from another PICXY PAD install.",
                Style = (Style)Application.Current.Resources["SubtitleTextStyle"],
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 24, 0, 0),
            });
            return;
        }

        foreach (var profile in _profiles)
            ProfileHost.Children.Add(BuildCard(profile));
    }

    private UIElement BuildCard(ProfileDocument profile)
    {
        bool isActive = _resolver.ActiveProfile?.Id == profile.Id;
        bool isDefault = (_resolver as ProfileResolver)?.DefaultProfileId == profile.Id;

        var root = new Border
        {
            Style = (Style)Application.Current.Resources["CardStyle"],
            Padding = new Thickness(16),
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Spacing = 4 };

        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        titleRow.Children.Add(new TextBlock
        {
            Text = profile.Name,
            Style = (Style)Application.Current.Resources["CardTitleStyle"],
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (isActive) titleRow.Children.Add(Badge("ACTIVE"));
        if (isDefault) titleRow.Children.Add(Badge("DEFAULT"));
        left.Children.Add(titleRow);

        left.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(profile.Description)
                ? $"schema v{profile.SchemaVersion} · modified {profile.ModifiedUtc.ToLocalTime():g}"
                : profile.Description,
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
            TextWrapping = TextWrapping.Wrap,
        });

        var violations = ProfileValidator.Validate(profile);
        if (violations.Count > 0)
            left.Children.Add(new TextBlock
            {
                Text = "⚠ " + violations[0],
                Style = (Style)Application.Current.Resources["CaptionTextStyle"],
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AccentBrush"],
                TextWrapping = TextWrapping.Wrap,
            });

        grid.Children.Add(left);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (!isActive)
            actions.Children.Add(SmallButton("Activate", async () => await ActivateAsync(profile)));
        actions.Children.Add(SmallButton("Rename", async () => await RenameAsync(profile)));
        actions.Children.Add(SmallButton("Duplicate", async () => await DuplicateAsync(profile)));
        actions.Children.Add(SmallButton("Export…", async () => await ExportAsync(profile)));
        actions.Children.Add(SmallButton("Delete", async () => await DeleteAsync(profile)));
        Grid.SetColumn(actions, 1);
        grid.Children.Add(actions);

        root.Child = grid;
        return root;
    }

    private static Border Badge(string text) => new()
    {
        Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AccentSubtleBrush"],
        CornerRadius = new CornerRadius(4),
        Padding = new Thickness(6, 1, 6, 1),
        Child = new TextBlock
        {
            Text = text,
            FontSize = 10,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AccentBrush"],
        },
    };

    private Button SmallButton(string label, Func<Task> onClick)
    {
        var button = new Button { Content = label, Padding = new Thickness(10, 4, 10, 4) };
        button.Click += async (_, _) =>
        {
            try { await onClick(); }
            catch (PicxyException ex) { ShowStatus(ex.Message, error: true); }
            catch (Exception ex) { ShowStatus($"Unexpected error: {ex.Message}", error: true); }
        };
        return button;
    }

    private static async Task<string?> PromptAsync(Page page, string title, string placeholder, string initial = "")
    {
        var input = new TextBox { Text = initial, PlaceholderText = placeholder, Margin = new Thickness(0, 8, 0, 0) };
        var dialog = new ContentDialog
        {
            XamlRoot = page.XamlRoot,
            Title = title,
            Content = input,
            PrimaryButtonText = "OK",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };
        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(input.Text)
            ? input.Text.Trim()
            : null;
    }

    private async Task ActivateAsync(ProfileDocument profile)
    {
        await _resolver.SetActiveAsync(profile.Id);
        ShowStatus($"Profile '{profile.Name}' is now active.");
        UpdateHeader();
        RebuildList();
    }

    private async Task RenameAsync(ProfileDocument profile)
    {
        var name = await PromptAsync(this, "Rename profile", "Profile name", profile.Name);
        if (name is null) return;
        var renamed = CloneWith(profile, name);
        await _store.SaveAsync(renamed);
        await ReloadAsync();
    }

    private async Task DuplicateAsync(ProfileDocument profile)
    {
        var name = await PromptAsync(this, "Duplicate profile", "New profile name", profile.Name + " (copy)");
        if (name is null) return;
        var copy = CloneWith(profile, name);
        copy.Id = Guid.NewGuid().ToString("N");
        copy.CreatedUtc = default;
        await _store.SaveAsync(copy);
        await ReloadAsync();
    }

    private static ProfileDocument CloneWith(ProfileDocument source, string name) => new()
    {
        Id = source.Id,
        Name = name,
        Description = source.Description,
        SchemaVersion = source.SchemaVersion,
        LeftStick = source.LeftStick.Clone(),
        RightStick = source.RightStick.Clone(),
        LeftTrigger = source.LeftTrigger.Clone(),
        RightTrigger = source.RightTrigger.Clone(),
        Motion = source.Motion.Clone(),
        Touch = source.Touch.Clone(),
        ButtonMaps = [.. source.ButtonMaps],
        VirtualOutputType = source.VirtualOutputType,
        CreatedUtc = source.CreatedUtc,
    };

    private async Task ExportAsync(ProfileDocument profile)
    {
        var picker = new Windows.Storage.Pickers.FileSavePicker();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(MainWindow.Instance!);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        picker.SuggestedFileName = $"picxy-profile-{profile.Name.Replace(' ', '-').ToLowerInvariant()}";
        picker.FileTypeChoices.Add("PICXY profile", [".json"]);
        var file = await picker.PickSaveFileAsync();
        if (file is null) return;

        await _store.ExportAsync(profile.Id, file.Path);
        ShowStatus($"Exported '{profile.Name}' → {file.Name}");
    }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker();
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(MainWindow.Instance!);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        picker.FileTypeFilter.Add(".json");
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        try
        {
            var imported = await _store.ImportAsync(file.Path);

            // Never silently overwrite an existing id: re-key on collision.
            if (await _store.GetAsync(imported.Id) is not null)
                imported.Id = Guid.NewGuid().ToString("N");

            await _store.SaveAsync(imported);
            await ReloadAsync();
            ShowStatus($"Imported '{imported.Name}' (schema v{imported.SchemaVersion}, validated).");
        }
        catch (ProfileValidationException ex)
        {
            ShowStatus("Import rejected: " + string.Join(" ", ex.Errors), error: true);
        }
        catch (PicxyException ex)
        {
            ShowStatus("Import failed: " + ex.Message, error: true);
        }
    }

    private async Task DeleteAsync(ProfileDocument profile)
    {
        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Delete '{profile.Name}'?",
            Content = "The profile file and its backup are removed. This cannot be undone.",
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;

        await _store.DeleteAsync(profile.Id);
        await ReloadAsync();
        ShowStatus($"Deleted '{profile.Name}'.");
    }

    private async void New_Click(object sender, RoutedEventArgs e)
    {
        var name = await PromptAsync(this, "New profile", "Profile name", "My Profile");
        if (name is null) return;

        var profile = new ProfileDocument
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
        };
        await _store.SaveAsync(profile);
        await ReloadAsync();
        ShowStatus($"Created '{name}'.");
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await ReloadAsync();
}
