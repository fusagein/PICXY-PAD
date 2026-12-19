namespace PICXY.Pad.Core.Interfaces;

using PICXY.Pad.Core.Models;

/// <summary>One button mapping rule: physical button → target action.</summary>
public sealed record ButtonMappingRule
{
    public required ButtonId Source { get; init; }

    public required MappingTargetKind TargetKind { get; init; }

    /// <summary>Target virtual button when TargetKind is VirtualButton.</summary>
    public ButtonId? TargetButton { get; init; }

    /// <summary>Keyboard key name (e.g. "Space", "F5") when TargetKind is Keyboard.</summary>
    public string? Key { get; init; }

    /// <summary>Mouse button name ("Left", "Right", "Middle") when TargetKind is Mouse.</summary>
    public string? MouseButton { get; init; }

    /// <summary>Macro id when TargetKind is Macro (fired on source rising edge).</summary>
    public string? MacroId { get; init; }

    /// <summary>Hold/toggle/tap behaviour.</summary>
    public MappingBehavior Behavior { get; init; } = MappingBehavior.Hold;

    /// <summary>Activation threshold 0..1 for analog-sourced triggers.</summary>
    public float Threshold { get; init; } = 0.5f;

    public bool Enabled { get; init; } = true;
}

public enum MappingTargetKind
{
    VirtualButton = 0,
    Keyboard = 1,
    Mouse = 2,
    Macro = 3,
}

public enum MappingBehavior
{
    Hold = 0,
    Toggle = 1,
    Tap = 2,
    LongPress = 3,
}

/// <summary>
/// The processing pipeline contract. Implementations run on a dedicated worker,
/// never on the UI thread, and must guarantee release-all on cancellation.
/// </summary>
public interface IInputProcessor : IDisposable
{
    /// <summary>Process one raw state into output state. Non-blocking.</summary>
    void Process(ControllerState raw);

    /// <summary>Force every output control to its neutral/released state.</summary>
    void ReleaseAll();

    /// <summary>Last measured processing duration in microseconds.</summary>
    double LastProcessDurationUs { get; }

    /// <summary>Total processing cycles since start.</summary>
    long CycleCount { get; }

    /// <summary>Cycles that exceeded their scheduled deadline.</summary>
    long MissedCycleCount { get; }
}
