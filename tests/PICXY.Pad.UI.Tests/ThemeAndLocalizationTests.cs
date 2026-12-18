namespace PICXY.Pad.UI.Tests;

using System.Xml.Linq;
using Xunit;

/// <summary>
/// Static resource tests — verify design-token exactness and localization
/// completeness without needing a running XAML window (CI-safe).
/// </summary>
public class ThemeAndLocalizationTests
{
    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "PICXY-PAD.sln")))
            dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static XDocument LoadTheme(string name) =>
        XDocument.Load(Path.Combine(FindRepoRoot(),
            "src", "PICXY.Pad.App", "Themes", name));

    private static Dictionary<string, string> LoadResw(string lang) =>
        XDocument.Load(Path.Combine(FindRepoRoot(),
                "src", "PICXY.Pad.App", "Strings", lang, "Resources.resw"))
            .Root!.Elements("data")
            .ToDictionary(e => e.Attribute("name")!.Value,
                          e => e.Element("value")!.Value);

    private static Dictionary<string, string> LoadColors(string themeName) =>
        LoadTheme(themeName).Root!.Elements()
            .Where(e => e.Name.LocalName == "Color")
            .ToDictionary(
                e => e.Attributes().First(a => a.Name.LocalName == "Key").Value,
                e => e.Value);

    [Fact]
    public void DarkTheme_UsesExactDefaultPalette()
    {
        var colors = LoadColors("PicxyDark.xaml");

        Assert.Equal("#080808", colors["PicxyPrimaryBackgroundColor"]);
        Assert.Equal("#151515", colors["PicxySecondaryBackgroundColor"]);
        Assert.Equal("#1B1B1B", colors["PicxyCardColor"]);
        Assert.Equal("#202020", colors["PicxyInnerSurfaceColor"]);
        Assert.Equal("#F4F4F0", colors["PicxyPrimaryTextColor"]);
        Assert.Equal("#EDEDE8", colors["PicxySecondaryTextColor"]);
        Assert.Equal("#E3E3DC", colors["PicxySoftTextColor"]);
        Assert.Equal("#8B5CF6", colors["PicxyAccentColor"]); // violet default
    }

    [Fact]
    public void AmoledTheme_IsTrueBlack()
    {
        var colors = LoadColors("PicxyAmoled.xaml");
        Assert.Equal("#000000", colors["PicxyPrimaryBackgroundColor"]);
    }

    [Fact]
    public void LightTheme_KeepsVioletAccent()
    {
        var colors = LoadColors("PicxyLight.xaml");
        Assert.Equal("#8B5CF6", colors["PicxyAccentColor"]);
    }

    [Fact]
    public void EnglishAndPersian_ContainSameKeys()
    {
        var en = LoadResw("en-us");
        var fa = LoadResw("fa-ir");

        var missingInFa = en.Keys.Except(fa.Keys).ToList();
        var missingInEn = fa.Keys.Except(en.Keys).ToList();

        Assert.Empty(missingInFa);
        Assert.Empty(missingInEn);
    }

    [Fact]
    public void PersianResources_AreActuallyPersian()
    {
        var fa = LoadResw("fa-ir");
        Assert.Contains("داشبورد", fa["Nav_Dashboard"]);
        Assert.Contains("کنترلر", fa["Nav_Controllers"]);
    }

    [Fact]
    public void EveryNavItem_HasALocalizedLabel()
    {
        var required = new[]
        {
            "Nav_Dashboard", "Nav_Controllers", "Nav_Profiles", "Nav_MappingStudio",
            "Nav_GameLibrary", "Nav_Macros", "Nav_InputMonitor", "Nav_Calibration",
            "Nav_Motion", "Nav_Touchpad", "Nav_Haptics", "Nav_VirtualController",
            "Nav_OutputRouting", "Nav_Drivers", "Nav_Diagnostics", "Nav_Appearance",
            "Nav_Settings", "Nav_About",
        };
        var en = LoadResw("en-us");
        foreach (var key in required)
            Assert.True(en.ContainsKey(key), $"Missing localization key: {key}");
    }
}
