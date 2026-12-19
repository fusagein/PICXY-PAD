namespace PICXY.Pad.Infrastructure.Settings;

using System.Text.Json;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Infrastructure.Platform;

/// <summary>
/// <see cref="ISettingsService"/> backed by <c>settings.json</c> with atomic
/// writes (tmp + replace) and corruption tolerance: an unreadable file falls
/// back to schema defaults instead of crashing startup (spec §27).
/// </summary>
public sealed class JsonSettingsService : ISettingsService
{
    private readonly string _file;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public AppSettings Current { get; private set; } = new();

    public event EventHandler<AppSettings>? SettingsChanged;

    public JsonSettingsService(string? file = null)
    {
        _file = file ?? AppPaths.SettingsFile;
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_file))
            {
                Current = new AppSettings();
                return;
            }

            var json = await File.ReadAllTextAsync(_file, cancellationToken).ConfigureAwait(false);
            Current = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch (Exception)
        {
            // Corrupt or partial file → defaults; never block startup (spec §27).
            Current = new AppSettings();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string? dir = Path.GetDirectoryName(_file);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string tmp = _file + ".tmp";
            var json = JsonSerializer.Serialize(
                Current,
                new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(tmp, json, cancellationToken).ConfigureAwait(false);
            File.Move(tmp, _file, overwrite: true); // atomic replace
        }
        finally
        {
            _gate.Release();
        }

        SettingsChanged?.Invoke(this, Current);
    }
}
