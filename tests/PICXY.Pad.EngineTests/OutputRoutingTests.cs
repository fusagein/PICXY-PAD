namespace PICXY.Pad.EngineTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;
using PICXY.Pad.Engine.Output;
using PICXY.Pad.Engine.Processing;
using Xunit;

public class OutputRoutingTests
{
    private static ButtonMappingRule KeyRule(ButtonId source, string key) => new()
    {
        Source = source,
        TargetKind = MappingTargetKind.Keyboard,
        Key = key,
    };

    private static ButtonMappingRule MouseRule(ButtonId source, string button) => new()
    {
        Source = source,
        TargetKind = MappingTargetKind.Mouse,
        MouseButton = button,
    };

    // ===== Frame + mapping =====

    [Fact]
    public void KeyboardRule_PressFillsFrame_ReleaseClears()
    {
        var m = new MappingProcessor();
        m.SetRules([KeyRule(ButtonId.South, "Space")]);
        var frame = new OutputFrame();

        // Press → key requested, source removed from virtual mask.
        ulong out1 = m.Map(Buttons.Mask(ButtonId.South), frame);
        Assert.Contains("Space", frame.KeysDown);
        Assert.False(Buttons.IsPressed(out1, ButtonId.South));

        // Release → no keys.
        frame.Reset();
        m.Map(0ul, frame);
        Assert.Empty(frame.KeysDown);
    }

    [Fact]
    public void MouseRule_PressFillsFrame()
    {
        var m = new MappingProcessor();
        m.SetRules([MouseRule(ButtonId.East, "Right")]);
        var frame = new OutputFrame();

        m.Map(Buttons.Mask(ButtonId.East), frame);
        Assert.Contains("Right", frame.MouseDown);
    }

    [Fact]
    public void FrameReset_ClearsEverything()
    {
        var frame = new OutputFrame
        {
            VirtualButtons = 0xDEADBEEF,
        };
        frame.KeysDown.Add("Space");
        frame.MouseDown.Add("Left");

        frame.Reset();

        Assert.Equal(0ul, frame.VirtualButtons);
        Assert.Empty(frame.KeysDown);
        Assert.Empty(frame.MouseDown);
    }

    [Fact]
    public void NoRules_FrameReceivesPassthroughMask()
    {
        var m = new MappingProcessor();
        var frame = new OutputFrame();
        ulong raw = Buttons.Mask(ButtonId.Start);

        ulong result = m.Map(raw, frame);

        Assert.Equal(raw, result);
        Assert.Equal(raw, frame.VirtualButtons);
        Assert.Empty(frame.KeysDown);
    }

    // ===== Router transitions (SendInput disabled — logic only) =====

    [Fact]
    public void Router_SendsDownOnce_ThenUp_ThenDownAgain()
    {
        using var router = new WindowsSendOutputRouter(sendInputEnabled: false);
        var frame = new OutputFrame();

        // Frame 1: Space down.
        frame.Reset();
        frame.KeysDown.Add("Space");
        router.Apply(frame);
        Assert.Contains("Space", router.ActiveKeys);

        // Frame 2: still held — no duplicate (state-based, not event-based).
        router.Apply(frame);
        Assert.Single(router.ActiveKeys);

        // Frame 3: released.
        frame.Reset();
        router.Apply(frame);
        Assert.Empty(router.ActiveKeys);

        // Frame 4: pressed again — fresh down.
        frame.Reset();
        frame.KeysDown.Add("Space");
        router.Apply(frame);
        Assert.Contains("Space", router.ActiveKeys);
    }

    [Fact]
    public void Router_MouseButtons_TrackIndependently()
    {
        using var router = new WindowsSendOutputRouter(sendInputEnabled: false);
        var frame = new OutputFrame();

        frame.MouseDown.Add("Left");
        frame.MouseDown.Add("Right");
        router.Apply(frame);
        Assert.Equal(2, router.ActiveMouseButtons.Count);

        frame.Reset();
        frame.MouseDown.Add("Left"); // Right released, Left still held
        router.Apply(frame);
        Assert.Contains("Left", router.ActiveMouseButtons);
        Assert.DoesNotContain("Right", router.ActiveMouseButtons);
    }

    [Fact]
    public void Router_ReleaseAll_ClearsHeldState()
    {
        var router = new WindowsSendOutputRouter(sendInputEnabled: false);
        var frame = new OutputFrame();
        frame.KeysDown.Add("Space");
        frame.KeysDown.Add("F5");
        frame.MouseDown.Add("Left");
        router.Apply(frame);

        router.ReleaseAll();

        Assert.Empty(router.ActiveKeys);
        Assert.Empty(router.ActiveMouseButtons);
        router.Dispose();
    }

    [Theory]
    [InlineData("A", 0x41u)]
    [InlineData("z", 0x5Au)]
    [InlineData("5", 0x35u)]
    [InlineData("F1", 0x70u)]
    [InlineData("F12", 0x7Bu)]
    [InlineData("Space", 0x20u)]
    [InlineData("Left", 0x25u)]
    [InlineData("Ctrl", 0x11u)]
    public void TryResolveVk_SupportedNames(string key, ushort expected)
    {
        Assert.True(WindowsSendOutputRouter.TryResolveVk(key, out ushort vk));
        Assert.Equal(expected, vk);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Hyper")]
    [InlineData("F13")] // beyond F12 — never guessed
    [InlineData("Key With Space")]
    public void TryResolveVk_Unknown_IsRejected(string key)
    {
        Assert.False(WindowsSendOutputRouter.TryResolveVk(key, out _));
    }

    // ===== Pipeline integration =====

    [Fact]
    public void Pipeline_SendsKeyboardRuleThroughRouter()
    {
        using var router = new WindowsSendOutputRouter(sendInputEnabled: false);
        using var pipeline = new InputPipeline();
        pipeline.SetRouter(router);

        var profile = new ProfileDocument
        {
            Id = "p",
            Name = "P",
            ButtonMaps = [KeyRule(ButtonId.South, "Space")],
        };
        pipeline.ApplyProfile(profile);

        var raw = new ControllerState();
        raw.Buttons = Buttons.Mask(ButtonId.South);
        pipeline.Process(raw);

        Assert.Contains("Space", router.ActiveKeys);
        Assert.False(pipeline.Output.IsPressed(ButtonId.South)); // source remapped away

        // Release → key up.
        pipeline.Process(new ControllerState());
        Assert.Empty(router.ActiveKeys);
    }

    [Fact]
    public void Pipeline_ReleaseAll_ReleasesHeldKeys()
    {
        using var router = new WindowsSendOutputRouter(sendInputEnabled: false);
        using var pipeline = new InputPipeline();
        pipeline.SetRouter(router);
        pipeline.ApplyProfile(new ProfileDocument
        {
            Id = "p",
            Name = "P",
            ButtonMaps = [KeyRule(ButtonId.South, "Space")],
        });

        var raw = new ControllerState();
        raw.Buttons = Buttons.Mask(ButtonId.South);
        pipeline.Process(raw);
        Assert.Contains("Space", router.ActiveKeys);

        pipeline.ReleaseAll();
        Assert.Empty(router.ActiveKeys);
    }

    [Fact]
    public void Pipeline_DigitalTriggerBits_AnalogThresholdPlusParserBit()
    {
        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(new ProfileDocument { Id = "p", Name = "P" });

        // XInput-style: analog only, no digital bit from parser.
        var analog = new ControllerState { LeftTrigger = 0.7f };
        pipeline.Process(analog);
        Assert.True(pipeline.Output.IsPressed(ButtonId.LeftTrigger));

        analog.LeftTrigger = 0.3f;
        pipeline.Process(analog);
        Assert.False(pipeline.Output.IsPressed(ButtonId.LeftTrigger));

        // Sony-style: parser digital bit below analog threshold must survive.
        var sony = new ControllerState { LeftTrigger = 0.2f };
        sony.Buttons = Buttons.Mask(ButtonId.LeftTrigger);
        pipeline.Process(sony);
        Assert.True(pipeline.Output.IsPressed(ButtonId.LeftTrigger));
    }

    [Fact]
    public void Pipeline_TriggerToButtonMapping_Works()
    {
        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(new ProfileDocument
        {
            Id = "p",
            Name = "P",
            ButtonMaps =
            [
                new ButtonMappingRule
                {
                    Source = ButtonId.LeftTrigger,
                    TargetKind = MappingTargetKind.VirtualButton,
                    TargetButton = ButtonId.South,
                },
            ],
        });

        var raw = new ControllerState { LeftTrigger = 0.9f };
        pipeline.Process(raw);

        Assert.True(pipeline.Output.IsPressed(ButtonId.South)); // trigger → button
        Assert.False(pipeline.Output.IsPressed(ButtonId.LeftTrigger)); // source replaced
    }

    // ===== Diagnostics =====

    [Fact]
    public void Diagnostics_AreMeasured()
    {
        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(new ProfileDocument { Id = "p", Name = "P" });

        var raw = new ControllerState();
        for (int i = 0; i < 50; i++)
            pipeline.Process(raw);

        Assert.Equal(50, pipeline.CycleCount);
        Assert.True(pipeline.AvgDurationUs > 0);
        Assert.True(pipeline.MaxDurationUs >= pipeline.AvgDurationUs);
        Assert.True(pipeline.LastProcessDurationUs >= 0);
    }
}
