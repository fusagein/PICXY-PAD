namespace PICXY.Pad.App.Services;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using PICXY.Pad.Core.Interfaces;
using Windows.UI;

/// <summary>
/// Runtime theme switching: PICXY Dark / AMOLED / Light / Custom.
/// Swaps the merged theme dictionary; never touches engine processing (spec §6).
/// </summary>
public sealed class ThemeService
{
    private ResourceDictionary? _currentTheme;

    public IReadOnlyList<string> BuiltInThemes { get; } =
        ["PicxyDark", "PicxyAmoled", "PicxyLight"];

    public string CurrentTheme { get; private set; } = "PicxyDark";

    public event EventHandler<string>? ThemeChanged;

    /// <summary>Apply a built-in theme by resource name.</summary>
    public void Apply(string themeName)
    {
        var app = Application.Current;
        var merged = app.Resources.MergedDictionaries;

        // Remove previous theme dictionary (keep tokens + WinUI styles).
        if (_currentTheme is not null)
            merged.Remove(_currentTheme);

        _currentTheme = new ResourceDictionary
        {
            Source = new Uri($"ms-appx:///Themes/{themeName}.xaml")
        };
        merged.Add(_currentTheme);

        CurrentTheme = themeName;
        ThemeChanged?.Invoke(this, themeName);
    }

    /// <summary>
    /// Apply a custom accent color at runtime (Appearance Studio).
    /// Overrides the accent brushes derived from the current theme.
    /// </summary>
    public void ApplyAccent(string hexColor)
    {
        if (!TryParseHex(hexColor, out var color)) return;

        var app = Application.Current.Resources;
        app["PicxyAccentColor"] = color;
        ReplaceBrush(app, "AccentBrush", color);

        // Derived variants: lighten/darken proportionally (restrained, no neon).
        app["AccentHoverBrush"] = new SolidColorBrush(Lighten(color, 0.12f));
        app["AccentPressedBrush"] = new SolidColorBrush(Darken(color, 0.12f));
        app["AccentSubtleBrush"] = new SolidColorBrush(WithAlpha(color, 0x2A));
    }

    public void ResetAccentToDefault() => ApplyAccent("#8B5CF6");

    private static void ReplaceBrush(ResourceDictionary resources, string key, Color color)
    {
        if (resources[key] is SolidColorBrush existing)
            existing.Color = color;
        else
            resources[key] = new SolidColorBrush(color);
    }

    internal static bool TryParseHex(string hex, out Color color)
    {
        color = default;
        hex = hex.TrimStart('#');
        if (hex.Length is not (6 or 8)) return false;
        try
        {
            var a = hex.Length == 8 ? Convert.ToByte(hex[..2], 16) : (byte)255;
            var r = Convert.ToByte(hex.Substring(hex.Length - 6, 2), 16);
            var g = Convert.ToByte(hex.Substring(hex.Length - 4, 2), 16);
            var b = Convert.ToByte(hex.Substring(hex.Length - 2, 2), 16);
            color = Color.FromArgb(a, r, g, b);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static Color Lighten(Color c, float amount) => Color.FromArgb(c.A,
        Clamp((byte)(c.R + (255 - c.R) * amount)),
        Clamp((byte)(c.G + (255 - c.G) * amount)),
        Clamp((byte)(c.B + (255 - c.B) * amount)));

    private static Color Darken(Color c, float amount) => Color.FromArgb(c.A,
        Clamp((byte)(c.R * (1 - amount))),
        Clamp((byte)(c.G * (1 - amount))),
        Clamp((byte)(c.B * (1 - amount))));

    private static Color WithAlpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    private static byte Clamp(byte v) => v;
}
