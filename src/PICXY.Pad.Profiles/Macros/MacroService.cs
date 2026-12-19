namespace PICXY.Pad.Profiles.Macros;

using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>IMacroService facade: JSON persistence + deterministic playback.</summary>
public sealed class MacroService : IMacroService
{
    private readonly JsonMacroStore _store;
    private readonly MacroPlayer _player;

    public MacroService(JsonMacroStore store, MacroPlayer player)
    {
        _store = store;
        _player = player;
        _player.StateChanged += (_, e) => StateChanged?.Invoke(this, e);
    }

    public bool IsPlaying => _player.IsPlaying;
    public string? PlayingMacroId => _player.PlayingMacroId;

    public event EventHandler<MacroStateChangedEventArgs>? StateChanged;

    public Task<IReadOnlyList<MacroDefinition>> LoadAllAsync(CancellationToken ct = default) =>
        _store.LoadAllAsync(ct);

    public Task SaveAsync(MacroDefinition macro, CancellationToken ct = default) =>
        _store.SaveAsync(macro, ct);

    public Task DeleteAsync(string id, CancellationToken ct = default) =>
        _store.DeleteAsync(id, ct);

    public async Task PlayAsync(string id, CancellationToken ct = default)
    {
        var macro = await _store.GetAsync(id, ct).ConfigureAwait(false)
            ?? throw new PicxyException($"Macro '{id}' not found.");
        await _player.PlayAsync(macro, ct).ConfigureAwait(false);
    }

    public void Stop() => _player.Stop();
}
