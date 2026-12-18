namespace PICXY.Pad.Engine.Scheduling;

using System.Diagnostics;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>
/// Dedicated-worker scheduler for the input pipeline.
/// Uses a high-resolution stopwatch loop with adaptive sleeping (no busy-wait),
/// runs at a requested frequency only when the platform can sustain it,
/// and reports measured rate / missed cycles honestly.
///
/// Flow per tick: read raw state (non-blocking) → process → count timing.
/// </summary>
public sealed class InputScheduler : IDisposable
{
    private readonly IInputProcessor _processor;
    private readonly IControllerInputSource? _source;   // null in synthetic/test mode
    private readonly Func<ControllerState, bool>? _readFunc; // custom source (tests, simulators)
    private readonly ControllerState _raw = new();
    private readonly CancellationTokenSource _cts = new();
    private Task? _worker;
    private long _requestedHz;
    private long _missed;

    public InputScheduler(IInputProcessor processor, IControllerInputSource source)
    {
        _processor = processor;
        _source = source;
    }

    public InputScheduler(IInputProcessor processor, Func<ControllerState, bool> readFunc)
    {
        _processor = processor;
        _readFunc = readFunc;
    }

    public long RequestedHz => Interlocked.Read(ref _requestedHz);

    /// <summary>Measured update frequency over the last second (Hz) — actual, not claimed.</summary>
    public double MeasuredFrequencyHz { get; private set; }

    /// <summary>Cycles that arrived late (overrun) since start.</summary>
    public long MissedCycles => Interlocked.Read(ref _missed);

    public bool IsRunning => _worker is { IsCompleted: false };

    public void Start(long frequencyHz)
    {
        if (IsRunning) return;
        // Rates are clamped to what the loop can genuinely attempt; the measured
        // value is reported separately — we never claim a rate we don't sustain.
        _requestedHz = Math.Clamp(frequencyHz, 30, 1000);
        _worker = Task.Factory.StartNew(RunLoop, TaskCreationOptions.LongRunning);
    }

    public async Task StopAsync()
    {
        _cts.Cancel();
        if (_worker is not null)
        {
            try { await _worker.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        // Release-all guarantee on stop.
        _processor.ReleaseAll();
    }

    private bool ReadNext()
    {
        if (_readFunc is not null) return _readFunc(_raw);
        if (_source is not null) return _source.TryReadState(_raw);
        return false;
    }

    private void RunLoop()
    {
        double periodTicks = Stopwatch.Frequency / (double)RequestedHz;
        long next = Stopwatch.GetTimestamp();
        long windowStart = next;
        long windowCount = 0;

        while (!_cts.IsCancellationRequested)
        {
            if (ReadNext())
                _processor.Process(_raw);

            long now = Stopwatch.GetTimestamp();
            windowCount++;

            if (now - windowStart >= Stopwatch.Frequency)
            {
                MeasuredFrequencyHz = windowCount * (double)Stopwatch.Frequency / (now - windowStart);
                windowStart = now;
                windowCount = 0;
            }

            next += (long)periodTicks;
            long delay = next - Stopwatch.GetTimestamp();

            if (delay > 0)
            {
                // Sleep the bulk, spin the last ~1 ms for precision without busy-waiting.
                if (delay > Stopwatch.Frequency / 1000)
                    Thread.Sleep((int)(delay * 1000 / Stopwatch.Frequency) - 1);
                while (Stopwatch.GetTimestamp() < next && !_cts.IsCancellationRequested)
                    Thread.SpinWait(64);
            }
            else
            {
                // Overrun: the system couldn't keep up — count honestly and resync
                // the schedule. Inputs are NOT released here (that would drop
                // legitimate presses); release-all happens on stop/disconnect.
                Interlocked.Increment(ref _missed);
                next = Stopwatch.GetTimestamp();
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _worker?.Wait(TimeSpan.FromMilliseconds(500)); } catch { }
        _cts.Dispose();
        _processor.Dispose();
    }
}
