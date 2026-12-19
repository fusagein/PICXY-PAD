namespace PICXY.Pad.Engine;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine.Scheduling;

/// <summary>
/// One live controller session: owns the pipeline + scheduler + output router
/// for a single input source. Guarantees release-all on stop, device loss and
/// disposal (including held keyboard/mouse keys).
/// UI reads <see cref="Snapshot"/> at its own visual rate (never inside
/// the input loop).
/// </summary>
public sealed class InputSession : IDisposable, IAsyncDisposable, IMacroSink
{
    private readonly object _gate = new();
    private readonly IOutputRouter? _router;
    private InputPipeline? _pipeline;
    private InputScheduler? _scheduler;
    private IControllerInputSource? _source;

    /// <summary>Router injected by DI; tests may pass null or a test router.</summary>
    public InputSession(IOutputRouter? router = null) => _router = router;

    public bool IsActive { get; private set; }
    public string? DeviceId { get; private set; }

    /// <summary>Measured update frequency (Hz) — actual, never claimed.</summary>
    public double MeasuredHz => _scheduler?.MeasuredFrequencyHz ?? 0;

    public long MissedCycles => _scheduler?.MissedCycles ?? 0;
    public double LastProcessDurationUs => _pipeline?.LastProcessDurationUs ?? 0;
    public long CycleCount => _pipeline?.CycleCount ?? 0;

    /// <summary>Raised when the session ends (stop requested or device lost).</summary>
    public event EventHandler<string>? Ended;

    /// <summary>Raised when a mapping rule with a Macro target fires.</summary>
    public event EventHandler<string>? MacroTriggerRequested;

    /// <summary>
    /// Start streaming a device through the pipeline.
    /// Returns false when a session is already active.
    /// </summary>
    public bool Start(IControllerInputSource source, ProfileDocument? profile, long frequencyHz = 250)
    {
        lock (_gate)
        {
            if (IsActive) return false;

            var pipeline = new InputPipeline();
            pipeline.SetRouter(_router);
            pipeline.ApplyProfile(profile ?? NeutralProfile());
            pipeline.MacroTrigger += id => MacroTriggerRequested?.Invoke(this, id);
            pipeline.StateSink = _stateSink;

            var scheduler = new InputScheduler(pipeline, source);

            _pipeline = pipeline;
            _scheduler = scheduler;
            _source = source;
            DeviceId = source.DeviceId;

            source.DeviceLost += OnDeviceLost;
            scheduler.Start(frequencyHz);
            IsActive = true;
            return true;
        }
    }

    private static ProfileDocument NeutralProfile() => new()
    {
        Id = "runtime-neutral",
        Name = "Neutral",
    };

    /// <summary>IMacroSink: macro overlay mask (0 = no macro buttons held).</summary>
    public void SetMacroOverlay(ulong mask)
    {
        lock (_gate) _pipeline?.SetMacroOverlay(mask);
    }

    private Action<ControllerState>? _stateSink;

    /// <summary>
    /// Route processed output states to a sink (virtual controller, Phase 5).
    /// Applied immediately when a pipeline exists and remembered across restarts.
    /// </summary>
    public void SetStateSink(Action<ControllerState>? sink)
    {
        lock (_gate)
        {
            _stateSink = sink;
            if (_pipeline is not null) _pipeline.StateSink = sink;
        }
    }

    /// <summary>
    /// Swap the active profile while streaming (hot-switch).
    /// The pipeline gate makes the swap atomic against the processing tick.
    /// </summary>
    public bool UpdateProfile(ProfileDocument profile)
    {
        lock (_gate)
        {
            if (_pipeline is null) return false;
            _pipeline.ApplyProfile(profile);
            return true;
        }
    }

    private void OnDeviceLost(object? sender, EventArgs e)
    {
        // Release-all happens inside StopAsync; fire-and-forget from event thread.
        _ = Task.Run(async () =>
        {
            await StopAsync("device-lost").ConfigureAwait(false);
        });
    }

    /// <summary>Stop the session and guarantee every output control is released.</summary>
    public async Task StopAsync(string reason = "stopped")
    {
        InputScheduler? scheduler;
        IControllerInputSource? source;

        lock (_gate)
        {
            if (!IsActive) return;
            IsActive = false;
            scheduler = _scheduler;
            source = _source;
            _scheduler = null;
            _source = null;
        }

        if (source is not null) source.DeviceLost -= OnDeviceLost;

        if (scheduler is not null)
            await scheduler.StopAsync().ConfigureAwait(false); // includes ReleaseAll

        scheduler?.Dispose();
        source?.Dispose();

        lock (_gate) { _pipeline = null; DeviceId = null; }
        // _stateSink is kept: routing must resume automatically on next Start.

        Ended?.Invoke(this, reason);
    }

    /// <summary>
    /// Latest processed output frame for visualization (display-only copy;
    /// a torn frame is acceptable for UI, never for output routing).
    /// </summary>
    public ControllerState Snapshot()
    {
        lock (_gate)
        {
            return _pipeline?.Output.Clone() ?? new ControllerState();
        }
    }

    /// <summary>Latest raw input frame (pre-pipeline) for the monitor.</summary>
    public ControllerState RawSnapshot()
    {
        lock (_gate)
        {
            return _pipeline?.Raw.Clone() ?? new ControllerState();
        }
    }

    /// <summary>Live output frame (virtual mask + held keys/mouse) — display only.</summary>
    public OutputFrame? ActiveFrame
    {
        get { lock (_gate) return _pipeline?.Frame; }
    }

    /// <summary>Measured engine diagnostics (all values are real measurements).</summary>
    public EngineDiagnosticsSnapshot GetDiagnostics()
    {
        lock (_gate)
        {
            if (_pipeline is null || !IsActive)
                return EngineDiagnosticsSnapshot.Idle;

            var frame = _pipeline.Frame;
            return new EngineDiagnosticsSnapshot(
                Active: true,
                DeviceId: DeviceId,
                Cycles: _pipeline.CycleCount,
                MissedCycles: _scheduler?.MissedCycles ?? 0,
                LastDurationUs: _pipeline.LastProcessDurationUs,
                AvgDurationUs: _pipeline.AvgDurationUs,
                MaxDurationUs: _pipeline.MaxDurationUs,
                MeasuredHz: _scheduler?.MeasuredFrequencyHz ?? 0,
                KeysHeld: frame.KeysDown.Count,
                MouseButtonsHeld: frame.MouseDown.Count);
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync("dispose").ConfigureAwait(false);

    /// <summary>Synchronous dispose (blocks until release-all completed).</summary>
    public void Dispose() => StopAsync("dispose").GetAwaiter().GetResult();
}
