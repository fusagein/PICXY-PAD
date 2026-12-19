namespace PICXY.Pad.Profiles.Macros;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>
/// Deterministic macro playback into the pipeline's macro overlay.
/// Rules: one macro at a time (new play stops the previous), exact per-step
/// delays, and every playback — completed, cancelled or faulted — ends with a
/// full release (overlay = 0). Writes are serialized against ownership so a
/// stopping macro can never wipe a newly started one.
/// </summary>
public sealed class MacroPlayer
{
    private readonly IMacroSink _sink;
    private readonly object _gate = new();
    private CancellationTokenSource? _cts;

    public MacroPlayer(IMacroSink sink) => _sink = sink;

    public bool IsPlaying { get; private set; }
    public string? PlayingMacroId { get; private set; }

    public event EventHandler<MacroStateChangedEventArgs>? StateChanged;

    public async Task PlayAsync(MacroDefinition macro, CancellationToken ct = default)
    {
        Stop(); // one at a time

        CancellationTokenSource cts;
        lock (_gate)
        {
            cts = _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            IsPlaying = true;
            PlayingMacroId = macro.Id;
        }
        RaiseState(macro.Id, true, null);

        ulong mask = 0;
        try
        {
            foreach (var step in macro.Steps)
            {
                cts.Token.ThrowIfCancellationRequested();

                if (step.DelayMs > 0)
                    await Task.Delay(step.DelayMs, cts.Token).ConfigureAwait(false);

                if (step.Press) mask |= Buttons.Mask(step.Button);
                else mask &= ~Buttons.Mask(step.Button);

                lock (_gate)
                {
                    if (_cts != cts) return; // superseded — the new owner writes from here
                    _sink.SetMacroOverlay(mask);
                }
            }

            // Completed: release everything the macro was holding.
            lock (_gate)
            {
                if (_cts != cts) return;
                _sink.SetMacroOverlay(0);
            }
        }
        catch (OperationCanceledException)
        {
            // Stop() or cancellation — cleanup below guarantees the release.
        }
        finally
        {
            bool owned;
            lock (_gate)
            {
                owned = _cts == cts;
                if (owned)
                {
                    _cts = null;
                    IsPlaying = false;
                    PlayingMacroId = null;
                    _sink.SetMacroOverlay(0); // guaranteed release-all
                }
            }
            cts.Dispose();
            if (owned) RaiseState(macro.Id, false, null);
        }
    }

    /// <summary>Stop playback now; overlay is cleared by the owner's cleanup path.</summary>
    public void Stop()
    {
        CancellationTokenSource? cts;
        lock (_gate) cts = _cts;

        if (cts is null)
        {
            _sink.SetMacroOverlay(0); // not playing — safety net
            return;
        }

        try { cts.Cancel(); }
        catch (ObjectDisposedException) { /* already finished */ }
    }

    private void RaiseState(string? id, bool playing, string? error) =>
        StateChanged?.Invoke(this, new MacroStateChangedEventArgs
        {
            MacroId = id,
            IsPlaying = playing,
            Error = error,
        });
}
