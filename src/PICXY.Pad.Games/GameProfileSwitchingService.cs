namespace PICXY.Pad.Games;

using System.Diagnostics;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Games.Detection;

/// <summary>
/// Connects the game library to process detection and the profile resolver:
/// library → watch list, GameStarted → activate that game's profile,
/// GameExited → revert to the default profile. Detection is process-list
/// based only (no injection, no memory reads — TD-012).
/// </summary>
public sealed class GameProfileSwitchingService : IDisposable
{
    private readonly IGameLibraryStore _library;
    private readonly ProcessGameDetectionService _detection;
    private readonly IProfileResolver _resolver;
    private readonly object _gate = new();
    private readonly HashSet<string> _watched = new(StringComparer.OrdinalIgnoreCase);

    private CancellationTokenSource? _loopCts;
    private Task? _loop;

    public GameProfileSwitchingService(
        IGameLibraryStore library,
        ProcessGameDetectionService detection,
        IProfileResolver resolver)
    {
        _library = library;
        _detection = detection;
        _resolver = resolver;
        _detection.GameStarted += OnGameStarted;
        _detection.GameExited += OnGameExited;
    }

    /// <summary>Reload the library and sync the detector's watch list. Call after any library edit.</summary>
    public async Task ReloadAsync(CancellationToken ct = default)
    {
        var entries = await _library.LoadAllAsync(ct).ConfigureAwait(false);
        var desired = entries
            .Where(e => e.AutoSwitch && !string.IsNullOrWhiteSpace(e.ProcessName))
            .ToDictionary(
                e => Path.GetFileNameWithoutExtension(e.ProcessName),
                e => e,
                StringComparer.OrdinalIgnoreCase);

        List<string> remove;
        lock (_gate)
        {
            remove = _watched.Where(k => !desired.ContainsKey(k)).ToList();
            foreach (var key in remove) { _detection.Unwatch(key); _watched.Remove(key); }
        }

        foreach (var (key, entry) in desired)
        {
            _detection.Watch(entry.ProcessName, entry.Name, entry.ProfileId);
            lock (_gate) _watched.Add(key);
        }
    }

    /// <summary>Start the periodic process scan (fire-and-forget; safe with UI timers).</summary>
    public void StartBackgroundScan(TimeSpan interval)
    {
        if (_loop is not null) return;
        _loopCts = new CancellationTokenSource();
        var ct = _loopCts.Token;
        _loop = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await _detection.ScanAsync(ct).ConfigureAwait(false);
                    await Task.Delay(interval, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }, ct);
    }

    public void StopBackgroundScan()
    {
        _loopCts?.Cancel();
        _loopCts = null;
        _loop = null;
    }

    private void OnGameStarted(object? sender, GameDetectedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.AssignedProfileId)) return; // no profile assigned → keep current
        _ = SafeAsync(() => _resolver.SetActiveForGameAsync(e.AssignedProfileId));
    }

    private void OnGameExited(object? sender, GameDetectedEventArgs e) =>
        _ = SafeAsync(() => _resolver.RevertToDefaultAsync());

    private static async Task SafeAsync(Func<Task> action)
    {
        try { await action().ConfigureAwait(false); }
        catch
        {
            // Profile deleted mid-switch or store IO failure: never crash the
            // detector loop; the resolver state stays consistent.
        }
    }

    public void Dispose()
    {
        StopBackgroundScan();
        _detection.GameStarted -= OnGameStarted;
        _detection.GameExited -= OnGameExited;
    }
}
