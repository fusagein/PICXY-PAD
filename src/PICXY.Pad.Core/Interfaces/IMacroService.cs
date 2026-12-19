namespace PICXY.Pad.Core.Interfaces;

using PICXY.Pad.Core.Models;

/// <summary>
/// Deterministic macro playback: one macro at a time, exact delays,
/// cancellable at any moment, guaranteed release-all when it stops.
/// </summary>
public interface IMacroService
{
    Task<IReadOnlyList<MacroDefinition>> LoadAllAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(MacroDefinition macro, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);

    bool IsPlaying { get; }
    string? PlayingMacroId { get; }

    /// <summary>Play a macro to completion. Starts a new one by stopping the current one.</summary>
    Task PlayAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Stop playback immediately and release every macro-held button.</summary>
    void Stop();

    event EventHandler<MacroStateChangedEventArgs>? StateChanged;
}

public sealed class MacroStateChangedEventArgs : EventArgs
{
    public required string? MacroId { get; init; }
    public required bool IsPlaying { get; init; }
    public string? Error { get; init; }
}

/// <summary>
/// Receives the macro button overlay mask. The pipeline ORs it into the
/// output every tick; mask 0 means "no macro buttons held".
/// </summary>
public interface IMacroSink
{
    void SetMacroOverlay(ulong mask);
}
