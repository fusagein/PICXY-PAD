namespace PICXY.Pad.EngineTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;
using Xunit;

public class InputPipelineTests
{
    private static ProfileDocument NeutralProfile() => new()
    {
        Id = "p",
        Name = "P",
    };

    [Fact]
    public void Process_AppliesDeadzoneToSticks()
    {
        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(NeutralProfile()); // default deadzone 0.08

        var raw = new ControllerState { LeftStickX = 0.05f, LeftStickY = 0f };
        pipeline.Process(raw);

        Assert.Equal(0f, pipeline.Output.LeftStickX);
    }

    [Fact]
    public void Process_DoesNotMutateInputState()
    {
        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(NeutralProfile());

        var raw = new ControllerState { LeftStickX = 0.05f }; // inside deadzone
        pipeline.Process(raw);

        // Caller's raw state must remain untouched (pipeline works on a copy).
        Assert.Equal(0.05f, raw.LeftStickX);
    }

    [Fact]
    public void Process_AppliesButtonMapping()
    {
        using var pipeline = new InputPipeline();
        var profile = NeutralProfile();
        profile.ButtonMaps =
        [
            new ButtonMappingRule
            {
                Source = ButtonId.South,
                TargetKind = MappingTargetKind.VirtualButton,
                TargetButton = ButtonId.East,
            },
        ];
        pipeline.ApplyProfile(profile);

        var raw = new ControllerState();
        raw.Buttons = Buttons.Mask(ButtonId.South);
        pipeline.Process(raw);

        Assert.True(pipeline.Output.IsPressed(ButtonId.East));
        Assert.False(pipeline.Output.IsPressed(ButtonId.South));
    }

    [Fact]
    public void ReleaseAll_NeutralizesEverything()
    {
        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(NeutralProfile());

        var raw = new ControllerState
        {
            LeftStickX = 0.9f,
            LeftTrigger = 0.8f,
        };
        raw.Buttons = Buttons.Mask(ButtonId.South) | Buttons.Mask(ButtonId.Start);
        pipeline.Process(raw);

        // Sanity: something was active.
        Assert.True(pipeline.Output.Buttons != 0 || pipeline.Output.LeftStickX != 0);

        pipeline.ReleaseAll();

        Assert.Equal(0ul, pipeline.Output.Buttons);
        Assert.Equal(0f, pipeline.Output.LeftStickX);
        Assert.Equal(0f, pipeline.Output.LeftTrigger);
    }

    [Fact]
    public void Process_RecordsCyclesAndTiming()
    {
        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(NeutralProfile());

        var raw = new ControllerState();
        for (int i = 0; i < 100; i++)
            pipeline.Process(raw);

        Assert.Equal(100, pipeline.CycleCount);
        Assert.True(pipeline.LastProcessDurationUs >= 0);
    }

    [Fact]
    public void Process_TriggerPipelineApplied()
    {
        using var pipeline = new InputPipeline();
        var profile = NeutralProfile();
        profile.LeftTrigger.Deadzone = 0.5f;
        pipeline.ApplyProfile(profile);

        var raw = new ControllerState { LeftTrigger = 0.3f }; // below deadzone
        pipeline.Process(raw);
        Assert.Equal(0f, pipeline.Output.LeftTrigger);
    }

    // ===== Phase 6: motion + touchpad =====

    [Fact]
    public void Process_GyroToRightStick_AddsYawAndPitch()
    {
        using var pipeline = new InputPipeline();
        var profile = NeutralProfile();
        profile.Motion = new MotionSettings { Mode = GyroMode.ToRightStick, Sensitivity = 1f };
        pipeline.ApplyProfile(profile);

        var raw = new ControllerState { GyroRawX = 8192, GyroRawZ = 16384 };
        pipeline.Process(raw);

        // yaw (Z) → X: 16384/32768 = 0.5 · pitch (X) → Y: 8192/32768 = 0.25
        Assert.Equal(0.5f, pipeline.Output.RightStickX, 2);
        Assert.Equal(0.25f, pipeline.Output.RightStickY, 2);
    }

    [Fact]
    public void Process_GyroOffByDefault_NoStickDrift()
    {
        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(NeutralProfile()); // Motion.Mode = Off

        var raw = new ControllerState { GyroRawX = 16000, GyroRawZ = -16000 };
        pipeline.Process(raw);

        Assert.Equal(0f, pipeline.Output.RightStickX);
        Assert.Equal(0f, pipeline.Output.RightStickY);
    }

    [Fact]
    public void Process_TouchToMouse_EmitsDeltasAndTapClick()
    {
        using var pipeline = new InputPipeline();
        var recorder = new RecordingRouter();
        pipeline.SetRouter(recorder);

        var profile = NeutralProfile();
        profile.Touch = new TouchSettings { Mode = TouchMode.ToMouse, Sensitivity = 1f, TapClicks = true };
        pipeline.ApplyProfile(profile);

        // Tick 1: finger lands in the middle → no delta (prevents cursor jump).
        pipeline.Process(new ControllerState { TouchPressed = true, TouchX = 0.5f, TouchY = 0.5f });
        Assert.Equal(0f, recorder.LastDeltaX);

        // Tick 2: finger moves right by 1% of the pad → 0.01 × 1920 ≈ 19.2 px.
        pipeline.Process(new ControllerState { TouchPressed = true, TouchX = 0.51f, TouchY = 0.5f });
        Assert.Equal(19.2f, recorder.LastDeltaX, 1);

        // Tick 3: quick release with minimal travel → left click pulse.
        pipeline.Process(new ControllerState { TouchPressed = false });
        Assert.Contains("Left", recorder.LastMouseDown);
    }

    [Fact]
    public void Process_TouchToRightStick_OverridesPosition()
    {
        using var pipeline = new InputPipeline();
        var profile = NeutralProfile();
        profile.Touch = new TouchSettings { Mode = TouchMode.ToRightStick };
        pipeline.ApplyProfile(profile);

        // Finger at top-right → full right + full up on the right stick.
        pipeline.Process(new ControllerState { TouchPressed = true, TouchX = 1f, TouchY = 0f });

        Assert.Equal(1f, pipeline.Output.RightStickX, 2);
        Assert.Equal(1f, pipeline.Output.RightStickY, 2);
    }

    [Fact]
    public void Process_PerformanceBudget_AverageTickUnder500Microseconds()
    {
        // CI-visible performance profiling (Phase 8): the hot path must stay
        // far below one 4 ms input tick even on shared runners.
        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(new ProfileDocument { Id = "perf", Name = "perf" });

        var raw = new ControllerState { LeftStickX = 0.3f, LeftStickY = -0.2f };
        raw.Buttons = Buttons.Mask(ButtonId.South);

        for (int i = 0; i < 5_000; i++)
            pipeline.Process(raw); // warmup (JIT + first-touch pages)

        var sw = System.Diagnostics.Stopwatch.StartNew();
        const int n = 20_000;
        for (int i = 0; i < n; i++)
        {
            raw.LeftStickX = (i % 255) / 255f;
            raw.Buttons = (i & 1) == 0 ? Buttons.Mask(ButtonId.South) : Buttons.Mask(ButtonId.East);
            pipeline.Process(raw);
        }
        sw.Stop();

        double avgUs = sw.Elapsed.TotalMilliseconds * 1000.0 / n;
        Assert.True(avgUs < 500, $"average {avgUs:F2} µs/tick exceeds the 500 µs budget");
    }

    /// <summary>Captures each tick's output frame without touching the OS.</summary>
    private sealed class RecordingRouter : IOutputRouter
    {
        public string Name => "Recording";
        public float LastDeltaX;
        public float LastDeltaY;
        public List<string> LastMouseDown { get; } = [];

        public void Apply(OutputFrame frame)
        {
            LastDeltaX = frame.MouseDeltaX;
            LastDeltaY = frame.MouseDeltaY;
            LastMouseDown.Clear();
            LastMouseDown.AddRange(frame.MouseDown);
        }

        public void ReleaseAll() { }

        public void Dispose() { }
    }
}
