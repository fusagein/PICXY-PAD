namespace PICXY.Pad.Engine;

using System.Diagnostics;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine.Processing;

/// <summary>
/// The critical-path input pipeline. Runs on a dedicated worker thread —
/// never on the UI thread. No file/network I/O, no unbounded queues,
/// minimal per-cycle allocations (reuses one <see cref="ControllerState"/>).
/// </summary>
public sealed class InputPipeline : IInputProcessor
{
    private readonly MappingProcessor _mapping = new();
    private readonly ControllerState _working = new();
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

    private StickSettings _leftStick = new();
    private StickSettings _rightStick = new();
    private TriggerSettings _leftTrigger = new();
    private TriggerSettings _rightTrigger = new();

    private long _cycles;
    private long _missedCycles;
    private double _lastDurationUs;

    /// <summary>Latest processed output state (buttons post-mapping, axes post-processing).</summary>
    public ControllerState Output { get; } = new();

    /// <summary>Latest raw input state (pre-pipeline) for raw-vs-transformed monitoring.</summary>
    public ControllerState Raw { get; } = new();

    public double LastProcessDurationUs => _lastDurationUs;
    public long CycleCount => Interlocked.Read(ref _cycles);
    public long MissedCycleCount => Interlocked.Read(ref _missedCycles);

    public void ApplyProfile(ProfileDocument profile)
    {
        _leftStick = profile.LeftStick;
        _rightStick = profile.RightStick;
        _leftTrigger = profile.LeftTrigger;
        _rightTrigger = profile.RightTrigger;
        _mapping.SetRules(profile.ButtonMaps);
    }

    public void Process(ControllerState raw)
    {
        long start = Stopwatch.GetTimestamp();

        // Keep a raw copy for the input monitor, then work on our own copy.
        Raw.CopyFrom(raw);
        _working.CopyFrom(raw);

        // Sticks
        (_working.LeftStickX, _working.LeftStickY) =
            AxisProcessor.ProcessStick(_working.LeftStickX, _working.LeftStickY, _leftStick);
        (_working.RightStickX, _working.RightStickY) =
            AxisProcessor.ProcessStick(_working.RightStickX, _working.RightStickY, _rightStick);

        // Triggers
        _working.LeftTrigger = AxisProcessor.ProcessTrigger(_working.LeftTrigger, _leftTrigger);
        _working.RightTrigger = AxisProcessor.ProcessTrigger(_working.RightTrigger, _rightTrigger);

        // Buttons
        _working.Buttons = _mapping.Map(_working.Buttons);

        // Publish atomically enough for UI readers (struct-sized fields, single writer).
        Output.CopyFrom(_working);

        long end = Stopwatch.GetTimestamp();
        _lastDurationUs = (end - start) * 1_000_000.0 / Stopwatch.Frequency;
        Interlocked.Increment(ref _cycles);
    }

    /// <summary>Count a missed deadline (called by the scheduler when a tick arrives late).</summary>
    public void RecordMissedCycle() => Interlocked.Increment(ref _missedCycles);

    /// <summary>
    /// Guarantee: every output control returns to neutral. Called on cancellation,
    /// disconnect, profile switch, and shutdown so virtual buttons never stick.
    /// </summary>
    public void ReleaseAll()
    {
        _working.ReleaseAll();
        Output.ReleaseAll();
        Raw.ReleaseAll();
        _mapping.Reset();
    }

    public void Dispose() => ReleaseAll();
}
