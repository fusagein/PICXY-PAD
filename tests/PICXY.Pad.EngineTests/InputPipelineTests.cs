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
}
