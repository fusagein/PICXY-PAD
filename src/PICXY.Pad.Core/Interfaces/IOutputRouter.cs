namespace PICXY.Pad.Core.Interfaces;

/// <summary>
/// Desired output state for exactly one pipeline tick.
/// Instances are reused across ticks (Reset + refill) so the hot path
/// performs no per-tick allocation after warmup (spec §10).
/// </summary>
public sealed class OutputFrame
{
    /// <summary>Virtual controller button mask for this tick.</summary>
    public ulong VirtualButtons;

    /// <summary>Keyboard keys that must currently be held down (key names).</summary>
    public readonly HashSet<string> KeysDown = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Mouse buttons that must currently be held ("Left" | "Right" | "Middle").</summary>
    public readonly HashSet<string> MouseDown = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Relative mouse movement for this tick (pixels; may be fractional).</summary>
    public float MouseDeltaX;

    /// <summary>Relative mouse movement for this tick (pixels; may be fractional).</summary>
    public float MouseDeltaY;

    public void Reset()
    {
        VirtualButtons = 0;
        KeysDown.Clear();
        MouseDown.Clear();
        MouseDeltaX = 0;
        MouseDeltaY = 0;
    }
}

/// <summary>
/// Consumes one <see cref="OutputFrame"/> per tick and materializes it:
/// keyboard/mouse via OS input injection, virtual buttons via the virtual
/// controller backend (Phase 5). Implementations must be non-blocking —
/// they run inside the input loop (spec §10).
/// </summary>
public interface IOutputRouter : IDisposable
{
    string Name { get; }

    /// <summary>Apply the desired state. Must send only transitions, not repeats.</summary>
    void Apply(OutputFrame frame);

    /// <summary>Force-release everything this router currently holds pressed.</summary>
    void ReleaseAll();
}
