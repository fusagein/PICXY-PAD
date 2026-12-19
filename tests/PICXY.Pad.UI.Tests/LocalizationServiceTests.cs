namespace PICXY.Pad.UI.Tests;

using PICXY.Pad.App.Services;
using Xunit;

/// <summary>
/// Language switch behaviour backing the Settings page and the title-bar
/// language button (spec §34): en default, fa enables RTL, unknown input
/// falls back to English, events fire on real changes only.
/// </summary>
public class LocalizationServiceTests
{
    [Fact]
    public void Default_IsEnglish_NotRightToLeft()
    {
        var svc = new LocalizationService();

        Assert.Equal("en", svc.CurrentLanguage);
        Assert.False(svc.IsRightToLeft);
    }

    [Fact]
    public void SetLanguage_Fa_EnablesRtl_And_FiresEvent()
    {
        var svc = new LocalizationService();
        string? seen = null;
        svc.LanguageChanged += (_, lang) => seen = lang;

        svc.SetLanguage("fa");

        Assert.Equal("fa", svc.CurrentLanguage);
        Assert.True(svc.IsRightToLeft);
        Assert.Equal("fa", seen);
    }

    [Fact]
    public void SetLanguage_Unknown_FallsBackToEnglish()
    {
        var svc = new LocalizationService();
        svc.SetLanguage("fa");

        svc.SetLanguage("de"); // not en|fa → normalized to English

        Assert.Equal("en", svc.CurrentLanguage);
        Assert.False(svc.IsRightToLeft);
    }

    [Fact]
    public void SetLanguage_SameValue_DoesNotFireEvent()
    {
        var svc = new LocalizationService();
        int fired = 0;
        svc.LanguageChanged += (_, _) => fired++;

        svc.SetLanguage("en"); // already English

        Assert.Equal(0, fired);
    }
}
