namespace PICXY.Pad.App.Services;

using Windows.ApplicationModel.Resources;

/// <summary>
/// Localization service: English (default) + Persian (RTL).
/// Backed by .resw resource files — never hardcoded UI strings (spec §34).
/// </summary>
public sealed class LocalizationService
{
    private ResourceLoader? _loader;

    public string CurrentLanguage { get; private set; } = "en";

    public bool IsRightToLeft => CurrentLanguage == "fa";

    public event EventHandler<string>? LanguageChanged;

    public void Initialize(string language)
    {
        CurrentLanguage = language == "fa" ? "fa" : "en";
        try
        {
            // Resource qualifiers select Strings/en-us or Strings/fa-ir automatically.
            Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride =
                CurrentLanguage == "fa" ? "fa-IR" : "en-US";
            _loader = new ResourceLoader();
        }
        catch (Exception)
        {
            // Resource system unavailable (e.g. bare test host) — GetString
            // already falls back to the key, language flags still work.
            _loader = null;
        }
    }

    public string GetString(string key)
    {
        try
        {
            var value = _loader?.GetString(key);
            return string.IsNullOrEmpty(value) ? key : value;
        }
        catch (Exception)
        {
            // Missing resource must never crash the UI — fall back to the key.
            return key;
        }
    }

    public void SetLanguage(string language)
    {
        var normalized = language == "fa" ? "fa" : "en";
        if (normalized == CurrentLanguage) return;
        Initialize(normalized);
        LanguageChanged?.Invoke(this, normalized);
    }
}
