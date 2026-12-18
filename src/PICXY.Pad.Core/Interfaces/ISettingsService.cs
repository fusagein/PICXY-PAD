namespace PICXY.Pad.Core.Interfaces;

/// <summary>Application-wide settings (versioned, JSON-backed).</summary>
public sealed class AppSettings
{
    public const int CurrentVersion = 1;

    public int SchemaVersion { get; set; } = CurrentVersion;

    // General
    public string Language { get; set; } = "en";   // "en" | "fa"
    public bool StartWithWindows { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool CloseToTray { get; set; }
    public bool FirstRunCompleted { get; set; }

    // Engine
    public int ProcessingFrequencyHz { get; set; } = 250;
    public bool BackgroundProcessing { get; set; } = true;
    public bool LowResourceMode { get; set; }

    // Controllers
    public bool AutomaticDiscovery { get; set; } = true;
    public int ReconnectBackoffMs { get; set; } = 500;

    // Privacy — telemetry is OFF by default, local-first, no account.
    public bool TelemetryEnabled { get; set; }
    public bool ShareDiagnosticsOptIn { get; set; }

    // Appearance
    public string Theme { get; set; } = "PicxyDark";  // PicxyDark | PicxyAmoled | PicxyLight | Custom
    public string AccentColor { get; set; } = "#8B5CF6";
    public string Density { get; set; } = "Standard"; // Compact | Standard | Comfortable
    public double FontScale { get; set; } = 1.0;
    public double SidebarWidth { get; set; } = 240;
    public double AnimationIntensity { get; set; } = 1.0;
    public bool ReducedMotion { get; set; }
}

/// <summary>Loads and persists <see cref="AppSettings"/> with atomic writes.</summary>
public interface ISettingsService
{
    AppSettings Current { get; }

    Task LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(CancellationToken cancellationToken = default);

    event EventHandler<AppSettings>? SettingsChanged;
}
