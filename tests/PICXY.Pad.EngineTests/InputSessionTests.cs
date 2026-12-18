namespace PICXY.Pad.EngineTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;
using Xunit;

public class InputSessionTests
{
    /// <summary>Fake source with scriptable state — deterministic, no hardware.</summary>
    private sealed class FakeSource : IControllerInputSource
    {
        public string DeviceId { get; init; } = "fake-1";
        public event EventHandler? DeviceLost;
        public ControllerState State { get; } = new();
        public bool Connected { get; set; } = true;

        public bool TryReadState(ControllerState state)
        {
            if (!Connected) return false;
            state.CopyFrom(State);
            state.Sequence++;
            state.TimestampTicks = System.Diagnostics.Stopwatch.GetTimestamp();
            return true;
        }

        public void Dispose() { }

        public void Lose() => DeviceLost?.Invoke(this, EventArgs.Empty);
    }

    private static void WaitUntil(Func<bool> condition, int timeoutMs = 3000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition() && DateTime.UtcNow < deadline)
            Thread.Sleep(10);
        Assert.True(condition(), "Condition not met within timeout.");
    }

    [Fact]
    public void Start_ThenStop_ReleasesAllAndRaisesEnded()
    {
        var source = new FakeSource();
        source.State.Buttons = Buttons.Mask(ButtonId.South);

        using var session = new InputSession();
        string? endedReason = null;
        session.Ended += (_, reason) => endedReason = reason;

        Assert.True(session.Start(source, profile: null, frequencyHz: 250));
        Assert.True(session.IsActive);
        Assert.Equal("fake-1", session.DeviceId);

        // Input flows through the pipeline.
        WaitUntil(() => session.Snapshot().IsPressed(ButtonId.South));

        session.StopAsync("test").GetAwaiter().GetResult();

        Assert.False(session.IsActive);
        Assert.Equal("test", endedReason);
        // Release-all guarantee: output is neutral after stop.
        Assert.Equal(0ul, session.Snapshot().Buttons);
    }

    [Fact]
    public void Start_WhileActive_ReturnsFalse()
    {
        var source = new FakeSource();
        using var session = new InputSession();

        Assert.True(session.Start(source, null));
        Assert.False(session.Start(new FakeSource(), null));
        session.StopAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task DeviceLost_AutoStopsSession_WithReleaseAll()
    {
        var source = new FakeSource();
        source.State.Buttons = Buttons.Mask(ButtonId.East);

        using var session = new InputSession();
        string? endedReason = null;
        session.Ended += (_, reason) => endedReason = reason;

        Assert.True(session.Start(source, null));
        WaitUntil(() => session.Snapshot().IsPressed(ButtonId.East));

        source.Lose();

        // Ended fires only AFTER the scheduler stopped and release-all ran.
        WaitUntil(() => endedReason is not null);
        Assert.Equal("device-lost", endedReason);
        Assert.False(session.IsActive);
        Assert.Equal(0ul, session.Snapshot().Buttons);

        await session.StopAsync(); // idempotent after auto-stop
    }

    [Fact]
    public void MeasuredFrequency_IsReal_NotClaimed()
    {
        var source = new FakeSource();
        using var session = new InputSession();

        session.Start(source, null, frequencyHz: 250);
        // Scheduler needs >1 s to compute its measured window.
        Thread.Sleep(1300);

        Assert.True(session.CycleCount > 50,
            $"Expected real cycles, got {session.CycleCount}");
        Assert.True(session.MeasuredHz > 50,
            $"Expected a measured rate, got {session.MeasuredHz}");
        Assert.True(session.LastProcessDurationUs >= 0);

        session.StopAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public void UpdateProfile_HotSwapsWhileStreaming()
    {
        var source = new FakeSource();
        source.State.Buttons = Buttons.Mask(ButtonId.South);

        using var session = new InputSession();
        Assert.True(session.Start(source, profile: null)); // neutral: South passes

        WaitUntil(() => session.Snapshot().IsPressed(ButtonId.South));

        // Hot-swap: South now maps to West.
        var swapped = new ProfileDocument
        {
            Id = "swap",
            Name = "Swap",
            ButtonMaps =
            [
                new ButtonMappingRule
                {
                    Source = ButtonId.South,
                    TargetKind = MappingTargetKind.VirtualButton,
                    TargetButton = ButtonId.West,
                },
            ],
        };
        Assert.True(session.UpdateProfile(swapped));

        WaitUntil(() => session.Snapshot().IsPressed(ButtonId.West));
        Assert.False(session.Snapshot().IsPressed(ButtonId.South));

        session.StopAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public void GetDiagnostics_ReportsRealNumbersWhileActive()
    {
        var source = new FakeSource();
        using var session = new InputSession();
        session.Start(source, null, frequencyHz: 250);
        Thread.Sleep(300);

        var d = session.GetDiagnostics();
        Assert.True(d.Active);
        Assert.Equal("fake-1", d.DeviceId);
        Assert.True(d.Cycles > 20, $"cycles={d.Cycles}");
        Assert.True(d.AvgDurationUs > 0);
        Assert.True(d.MaxDurationUs >= d.AvgDurationUs);
        Assert.True(d.MeasuredHz >= 0); // measured window needs >1 s to populate

        session.StopAsync().GetAwaiter().GetResult();
        var idle = session.GetDiagnostics();
        Assert.False(idle.Active);
        Assert.Equal(0, idle.Cycles);
    }

    [Fact]
    public void ProfileApplied_MapsButtonsThroughSession()
    {
        var source = new FakeSource();
        source.State.Buttons = Buttons.Mask(ButtonId.South);

        var profile = new ProfileDocument
        {
            Id = "p",
            Name = "P",
            ButtonMaps =
            [
                new ButtonMappingRule
                {
                    Source = ButtonId.South,
                    TargetKind = MappingTargetKind.VirtualButton,
                    TargetButton = ButtonId.West,
                },
            ],
        };

        using var session = new InputSession();
        session.Start(source, profile);

        WaitUntil(() => session.Snapshot().IsPressed(ButtonId.West));
        Assert.False(session.Snapshot().IsPressed(ButtonId.South));

        session.StopAsync().GetAwaiter().GetResult();
    }
}
