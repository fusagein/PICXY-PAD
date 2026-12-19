namespace PICXY.Pad.App.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;
using PICXY.Pad.App.Services;
using PICXY.Pad.Core.Interfaces;

/// <summary>
/// Appearance page (spec §11): built-in theme selection and accent colour
/// through ThemeService, persisted in settings.json (Phase 7).
/// </summary>
public sealed partial class AppearancePage : Page
{
    private readonly ThemeService _theme;
    private readonly ISettingsService _settings;
    private bool _loading;

    public AppearancePage()
    {
        InitializeComponent();
        _theme = App.Services.GetRequiredService<ThemeService>();
        _settings = App.Services.GetRequiredService<ISettingsService>();

        foreach (var name in _theme.BuiltInThemes)
            ThemeCombo.Items.Add(name);

        _loading = true;
        ThemeCombo.SelectedItem = _theme.CurrentTheme;
        if (TryParseHex(_settings.Current.AccentColor, out var accent))
            AccentPicker.Color = accent;
        _loading = false;
    }

    private void Theme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeCombo.SelectedItem is not string name) return;
        _theme.Apply(name);
        _settings.Current.Theme = name;
        ShowStatus($"Theme '{name}' applied — press Save appearance to persist.");
    }

    private void Accent_ColorChanged(ColorPicker sender, ColorChangedEventArgs args)
    {
        if (_loading) return;
        string hex = $"#{args.NewColor.R:X2}{args.NewColor.G:X2}{args.NewColor.B:X2}";
        _theme.ApplyAccent(hex);
        _settings.Current.AccentColor = hex;
    }

    private void ResetAccent_Click(object sender, RoutedEventArgs e)
    {
        _theme.ResetAccentToDefault();
        _settings.Current.AccentColor = "#8B5CF6";
        AccentPicker.Color = Color.FromArgb(255, 0x8B, 0x5C, 0xF6);
        ShowStatus("Accent reset to the default violet.");
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _settings.SaveAsync();
            ShowStatus("Appearance saved to settings.json.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Save failed: {ex.Message}", error: true);
        }
    }

    private static bool TryParseHex(string hex, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex) || hex.Length != 7 || hex[0] != '#')
            return false;
        try
        {
            byte r = Convert.ToByte(hex.Substring(1, 2), 16);
            byte g = Convert.ToByte(hex.Substring(3, 2), 16);
            byte b = Convert.ToByte(hex.Substring(5, 2), 16);
            color = Color.FromArgb(255, r, g, b);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void ShowStatus(string message, bool error = false)
    {
        StatusText.Text = message;
        StatusText.Opacity = error ? 1 : 0.85;
        StatusBorder.Visibility = Visibility.Visible;
    }
}
