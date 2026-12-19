namespace PICXY.Pad.Games.Detection;

using System.Diagnostics;
using PICXY.Pad.Core.Interfaces;

/// <summary>
/// Process-based game detection. Reads process lists only — never injects,
/// never touches game memory, never bypasses anti-cheat (TD-012).
/// </summary>
public sealed class ProcessGameDetectionService : IGameDetectionService
{
    private readonly HashSet<string> _watchedProcessNames =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _ignoredProcessNames =
        new(StringComparer.OrdinalIgnoreCase);
    private string? _activeGame;

    public string? ActiveGame => _activeGame;

    public event EventHandler<GameDetectedEventArgs>? GameStarted;
    public event EventHandler<GameDetectedEventArgs>? GameExited;

    /// <summary>Register a game by process name (e.g. "eldenring") or exe file name.</summary>
    public void Watch(string processName, string? displayName = null, string? profileId = null)
    {
        var key = Path.GetFileNameWithoutExtension(processName);
        _watchedProcessNames.Add(key);
        // Re-registering updates the profile assignment (library edits are live).
        _registrations[key] = (displayName ?? key, profileId);
    }

    public void Unwatch(string processName) =>
        _watchedProcessNames.Remove(Path.GetFileNameWithoutExtension(processName));

    /// <summary>Applications that should never trigger a profile switch.</summary>
    public void Ignore(string processName) =>
        _ignoredProcessNames.Add(Path.GetFileNameWithoutExtension(processName));

    private readonly Dictionary<string, (string Name, string? ProfileId)> _registrations = [];

    public Task ScanAsync(CancellationToken ct = default)
    {
        var running = Process.GetProcesses()
            .Select(p => Path.GetFileNameWithoutExtension(p.ProcessName))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Find first watched game currently running (ignoring the ignore-list).
        string? detected = null;
        (string Name, string? ProfileId) reg = default;
        foreach (var name in _watchedProcessNames)
        {
            if (_ignoredProcessNames.Contains(name)) continue;
            if (running.Contains(name))
            {
                detected = name;
                reg = _registrations[name];
                break;
            }
        }

        if (detected is not null && _activeGame is null)
        {
            _activeGame = reg.Name;
            GameStarted?.Invoke(this, new GameDetectedEventArgs
            {
                GameName = reg.Name,
                AssignedProfileId = reg.ProfileId,
            });
        }
        else if (detected is null && _activeGame is not null)
        {
            var previous = _activeGame;
            _activeGame = null;
            GameExited?.Invoke(this, new GameDetectedEventArgs { GameName = previous });
        }

        return Task.CompletedTask;
    }

    public void Dispose() { }
}
