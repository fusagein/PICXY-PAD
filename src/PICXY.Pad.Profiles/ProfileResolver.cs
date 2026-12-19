namespace PICXY.Pad.Profiles;

using System.Text.Json;
using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;

/// <summary>
/// Tracks the active and default profiles, persists the choice atomically,
/// and supports game-driven activation (reason = "game") with revert-to-default.
/// </summary>
public sealed class ProfileResolver : IProfileResolver
{
    private sealed class State
    {
        public string? DefaultProfileId { get; set; }
        public string? ActiveProfileId { get; set; }
        public string Reason { get; set; } = "none";
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IProfileStore _store;
    private readonly string _statePath;
    private readonly object _gate = new();

    private ProfileDocument? _active;
    private string? _defaultId;
    private string _reason = "none";

    public ProfileResolver(IProfileStore store, string stateFilePath)
    {
        _store = store;
        _statePath = stateFilePath;
    }

    public ProfileDocument? ActiveProfile
    {
        get { lock (_gate) return _active; }
    }

    public string? DefaultProfileId
    {
        get { lock (_gate) return _defaultId; }
    }

    /// <summary>Why the active profile is active: "manual" | "game" | "default" | "none".</summary>
    public string Reason
    {
        get { lock (_gate) return _reason; }
    }

    public event EventHandler<ProfileChangedEventArgs>? ActiveProfileChanged;

    /// <summary>Restore persisted state at startup. Missing/corrupt file → fresh state.</summary>
    public async Task LoadStateAsync(CancellationToken ct = default)
    {
        State? state = null;
        if (File.Exists(_statePath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(_statePath, ct).ConfigureAwait(false);
                state = JsonSerializer.Deserialize<State>(json, JsonOpts);
            }
            catch (JsonException)
            {
                // Corrupt state file → fall back to fresh; never crash at startup.
            }
        }

        string? defaultId = state?.DefaultProfileId;
        if (defaultId is not null && await _store.GetAsync(defaultId, ct).ConfigureAwait(false) is null)
            defaultId = null;

        string? activeId = state?.ActiveProfileId;
        ProfileDocument? active = activeId is not null
            ? await _store.GetAsync(activeId, ct).ConfigureAwait(false)
            : null;

        lock (_gate)
        {
            _defaultId = defaultId;
            _active = active;
            _reason = active is not null ? (state?.Reason ?? "manual")
                : defaultId is not null ? "default" : "none";
            if (_active is null && _defaultId is { } fallbackId)
            {
                // Resolved lazily below — keep lock scope small.
                activeId = fallbackId;
            }
        }

        if (_active is null && activeId is not null)
        {
            var doc = await _store.GetAsync(activeId, ct).ConfigureAwait(false);
            if (doc is not null)
            {
                lock (_gate) _active = doc;
            }
        }
    }

    public Task SetActiveAsync(string profileId, CancellationToken ct = default) =>
        ActivateAsync(profileId, "manual", ct);

    public Task SetActiveForGameAsync(string profileId, CancellationToken ct = default) =>
        ActivateAsync(profileId, "game", ct);

    public async Task SetDefaultAsync(string profileId, CancellationToken ct = default)
    {
        _ = await _store.GetAsync(profileId, ct).ConfigureAwait(false)
            ?? throw new PicxyException($"Profile '{profileId}' not found.");

        bool followDefault;
        lock (_gate)
        {
            _defaultId = profileId;
            followDefault = _reason != "game";
        }
        await SaveStateAsync(ct).ConfigureAwait(false);

        // Adopt the new default immediately unless a game profile is active.
        if (followDefault)
            await ActivateAsync(profileId, "default", ct).ConfigureAwait(false);
    }

    public async Task RevertToDefaultAsync(CancellationToken ct = default)
    {
        string? def;
        lock (_gate) def = _defaultId;
        if (def is null) return;
        await ActivateAsync(def, "default", ct).ConfigureAwait(false);
    }

    private async Task ActivateAsync(string id, string reason, CancellationToken ct)
    {
        var doc = await _store.GetAsync(id, ct).ConfigureAwait(false)
            ?? throw new PicxyException($"Profile '{id}' not found.");

        ProfileChangedEventArgs? args = null;
        lock (_gate)
        {
            if (_active?.Id == id)
            {
                // Same profile re-activated: refresh content, keep the existing
                // reason (a game activation must not become "manual" on save),
                // and only notify when the content actually changed.
                if (_active.ModifiedUtc == doc.ModifiedUtc) return;
                _active = doc;
                args = new ProfileChangedEventArgs { Profile = doc, Reason = _reason };
            }
            else
            {
                _active = doc;
                _reason = reason;
                args = new ProfileChangedEventArgs { Profile = doc, Reason = reason };
            }
        }

        await SaveStateAsync(ct).ConfigureAwait(false);
        if (args is not null) ActiveProfileChanged?.Invoke(this, args);
    }

    private async Task SaveStateAsync(CancellationToken ct)
    {
        State state;
        lock (_gate)
        {
            state = new State
            {
                DefaultProfileId = _defaultId,
                ActiveProfileId = _active?.Id,
                Reason = _reason,
            };
        }

        var dir = Path.GetDirectoryName(_statePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var tmp = _statePath + ".tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(state, JsonOpts), ct)
            .ConfigureAwait(false);
        File.Move(tmp, _statePath, overwrite: true);
    }
}
