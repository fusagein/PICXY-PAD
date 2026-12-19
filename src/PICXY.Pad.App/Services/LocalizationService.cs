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

        // The WinRT resource system can be unavailable — or, in bare test
        // hosts, block indefinitely. Apply it on a worker with a hard bound so
        // language flags always work and GetString falls back to keys.
        try
        {
            string qualifier = CurrentLanguage == "fa" ? "fa-IR" : "en-US";
            var apply = Task.Run(() =>
            {
                // Resource qualifiers select Strings/en-us or Strings/fa-ir.
                Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = qualifier;
                _loader = new ResourceLoader();
            });
            if (!apply.Wait(TimeSpan.FromSeconds(3)))
                _loader = null; // timed out — key fallback in GetString
        }
        catch (Exception)
        {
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
