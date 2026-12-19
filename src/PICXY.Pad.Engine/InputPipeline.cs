namespace PICXY.Pad.Engine;

using System.Diagnostics;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine.Processing;

/// <summary>
/// The critical-path input pipeline. Runs on a dedicated worker thread —
/// never on the UI thread. No file/network I/O, no unbounded queues,
/// minimal per-cycle allocations (reuses working state and the output frame).
///
/// Stage order (documented, deterministic):
/// raw → copy → sticks → triggers → digital trigger bits → mapping
///      → output frame → publish → router apply → diagnostics.
/// </summary>
public sealed class InputPipeline : IInputProcessor
{
    private readonly MappingProcessor _mapping = new();
    private readonly ControllerState _working = new();
    private readonly OutputFrame _frame = new();
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

    // Profile swap gate: ApplyProfile (UI thread) vs Process (worker thread).
    private readonly object _profileGate = new();

    private StickSettings _leftStick = new();
    private StickSettings _rightStick = new();
    private TriggerSettings _leftTrigger = new();
    private TriggerSettings _rightTrigger = new();

    private IOutputRouter? _router;

    private long _cycles;
    private long _missedCycles;
    private double _lastDurationUs;
    private double _durationSumUs;
    private double _maxDurationUs;
    private long _macroOverlay;

    public InputPipeline() => _mapping.MacroTrigger += id => MacroTrigger?.Invoke(id);

    /// <summary>Raised when a mapping rule with a Macro target fires (rising edge).</summary>
    public event Action<string>? MacroTrigger;

    /// <summary>Latest processed output state (buttons post-mapping, axes post-processing).</summary>
    public ControllerState Output { get; } = new();

    /// <summary>Latest raw input state (pre-pipeline) for raw-vs-transformed monitoring.</summary>
    public ControllerState Raw { get; } = new();

    /// <summary>The per-tick output frame (last applied). Reused, never reallocated.</summary>
    public OutputFrame Frame => _frame;

    public double LastProcessDurationUs => _lastDurationUs;
    public double AvgDurationUs => Interlocked.Read(ref _cycles) == 0
        ? 0 : _durationSumUs / Interlocked.Read(ref _cycles);
    public double MaxDurationUs => _maxDurationUs;
    public long CycleCount => Interlocked.Read(ref _cycles);
    public long MissedCycleCount => Interlocked.Read(ref _missedCycles);

    /// <summary>Attach the output router (keyboard/mouse/virtual). Null = disabled.</summary>
    public void SetRouter(IOutputRouter? router) => _router = router;

    /// <summary>
    /// Macro button overlay: OR-ed into the virtual mask every tick.
    /// Written by the macro scheduler (any thread), read in <see cref="Process"/>.
    /// </summary>
    public void SetMacroOverlay(ulong mask) =>
        Interlocked.Exchange(ref _macroOverlay, (long)mask);

    /// <summary>
    /// Optional per-tick output-state sink (virtual controller routing, Phase 5).
    /// Invoked after publish with the processed state; must be non-blocking.
    /// </summary>
    public Action<ControllerState>? StateSink { get; set; }

    public void ApplyProfile(ProfileDocument profile)
    {
        lock (_profileGate)
        {
            _leftStick = profile.LeftStick;
            _rightStick = profile.RightStick;
            _leftTrigger = profile.LeftTrigger;
            _rightTrigger = profile.RightTrigger;
            _mapping.SetRules(profile.ButtonMaps);
        }
    }

    public void Process(ControllerState raw)
    {
        lock (_profileGate)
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

            // Triggers (analog)
            _working.LeftTrigger = AxisProcessor.ProcessTrigger(_working.LeftTrigger, _leftTrigger);
            _working.RightTrigger = AxisProcessor.ProcessTrigger(_working.RightTrigger, _rightTrigger);

            // Digital trigger bits: parser-provided OR analog ≥ 0.5 (XInput has no
            // digital L2/R2, Sony provides both — OR keeps both worlds consistent).
            SetDigitalTrigger(_working, raw, ButtonId.LeftTrigger, _working.LeftTrigger);
            SetDigitalTrigger(_working, raw, ButtonId.RightTrigger, _working.RightTrigger);

            // Mapping → virtual mask + keyboard/mouse frame entries.
            _frame.Reset();
            _working.Buttons = _mapping.Map(_working.Buttons, _frame);

            // Macro overlay (scheduler-owned) joins the output mask.
            ulong overlay = (ulong)Interlocked.Read(ref _macroOverlay);
            if (overlay != 0)
            {
                _working.Buttons |= overlay;
                _frame.VirtualButtons |= overlay;
            }

            // Publish output for UI readers.
            Output.CopyFrom(_working);

            // Virtual-controller routing (Phase 5): same processed state, must not block.
            StateSink?.Invoke(Output);

            // Materialize the frame (transitions only; non-blocking by contract).
            _router?.Apply(_frame);

            long end = Stopwatch.GetTimestamp();
            double us = (end - start) * 1_000_000.0 / Stopwatch.Frequency;
            _lastDurationUs = us;
            _durationSumUs += us;
            if (us > _maxDurationUs) _maxDurationUs = us;

            Interlocked.Increment(ref _cycles);
        }
    }

    private static void SetDigitalTrigger(
        ControllerState working, ControllerState raw, ButtonId button, float analog)
    {
        bool pressed = analog >= 0.5f ||
                       Buttons.IsPressed(raw.Buttons, button);
        if (pressed) working.Buttons |= Buttons.Mask(button);
        else working.Buttons &= ~Buttons.Mask(button);
    }

    /// <summary>Count a missed deadline (called by the scheduler on overrun).</summary>
    public void RecordMissedCycle() => Interlocked.Increment(ref _missedCycles);

    /// <summary>
    /// Guarantee: every output control returns to neutral — including held
    /// keyboard/mouse keys. Called on cancellation, disconnect, profile switch
    /// and shutdown so nothing can stick.
    /// </summary>
    public void ReleaseAll()
    {
        lock (_profileGate)
        {
            SetMacroOverlay(0);
            _working.ReleaseAll();
            Output.ReleaseAll();
            Raw.ReleaseAll();
            _mapping.Reset();

            _frame.Reset();
            _router?.Apply(_frame);   // sends key/button ups for anything held
            _router?.ReleaseAll();
        }
    }

    public void Dispose() => ReleaseAll();
}
