namespace PICXY.Pad.EngineTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;
using PICXY.Pad.Engine.Processing;
using Xunit;

/// <summary>Phase 4: Tap/LongPress timing, macro triggers, macro overlay.</summary>
public class MacroAndTimingTests
{
    private sealed class FakeClock
    {
        public long Now { get; set; }
        public long Tick() => Now;
    }

    private static ButtonMappingRule VirtualRule(ButtonId source, ButtonId target,
        MappingBehavior behavior) => new()
    {
        Source = source,
        TargetKind = MappingTargetKind.VirtualButton,
        TargetButton = target,
        Behavior = behavior,
    };

    [Fact]
    public void Tap_FiresOnceForFixedDuration_EvenWhenHeld()
    {
        var clock = new FakeClock();
        var m = new MappingProcessor(clock.Tick);
        m.SetRules([VirtualRule(ButtonId.South, ButtonId.North, MappingBehavior.Tap)]);

        ulong south = Buttons.Mask(ButtonId.South);
        ulong north = Buttons.Mask(ButtonId.North);

        // Rising edge at t=0 → tap active.
        Assert.Equal(north, m.Map(south) & north);

        // Held at t=79 → still inside the pulse window.
        clock.Now = 79;
        Assert.Equal(north, m.Map(south) & north);

        // Still held past the window → pulse expired (tap is not hold).
        clock.Now = MappingProcessor.TapDurationMs + 1;
        Assert.Equal(0ul, m.Map(south) & north);

        // Release → nothing; a fresh press re-arms the pulse.
        Assert.Equal(0ul, m.Map(0) & north);
        clock.Now = 500;
        Assert.Equal(north, m.Map(south) & north);
    }

    [Fact]
    public void LongPress_RequiresHeldPastThreshold()
    {
        var clock = new FakeClock();
        var m = new MappingProcessor(clock.Tick);
        m.SetRules([VirtualRule(ButtonId.South, ButtonId.North, MappingBehavior.LongPress)]);

        ulong south = Buttons.Mask(ButtonId.South);
        ulong north = Buttons.Mask(ButtonId.North);

        Assert.Equal(0ul, m.Map(south) & north);          // rising edge: not yet
        clock.Now = MappingProcessor.LongPressThresholdMs - 1;
        Assert.Equal(0ul, m.Map(south) & north);          // just under threshold
        clock.Now = MappingProcessor.LongPressThresholdMs;
        Assert.Equal(north, m.Map(south) & north);        // threshold reached

        Assert.Equal(0ul, m.Map(0) & north);              // release → off
        clock.Now = 1000;
        Assert.Equal(0ul, m.Map(south) & north);          // re-press: must hold again
        clock.Now = 1000 + MappingProcessor.LongPressThresholdMs;
        Assert.Equal(north, m.Map(south) & north);
    }

    [Fact]
    public void MacroTarget_FiresOncePerRisingEdge()
    {
        var m = new MappingProcessor();
        var fired = new List<string>();
        m.MacroTrigger += id => fired.Add(id);
        m.SetRules([
            new ButtonMappingRule
            {
                Source = ButtonId.Guide,
                TargetKind = MappingTargetKind.Macro,
                MacroId = "combo-1",
            },
        ]);

        var guide = Buttons.Mask(ButtonId.Guide);

        m.Map(guide);
        Assert.Equal(new[] { "combo-1" }, fired);

        m.Map(guide); // held → no refire
        Assert.Single(fired);

        m.Map(0);
        m.Map(guide); // new rising edge → fires again
        Assert.Equal(2, fired.Count);
    }

    [Fact]
    public void DetectConflicts_FlagsDuplicateKeyboardTargets()
    {
        var conflicts = MappingProcessor.DetectConflicts([
            new ButtonMappingRule
            {
                Source = ButtonId.South,
                TargetKind = MappingTargetKind.Keyboard,
                Key = "Space",
            },
            new ButtonMappingRule
            {
                Source = ButtonId.East,
                TargetKind = MappingTargetKind.Keyboard,
                Key = "Space",
            },
        ]);

        Assert.Contains(conflicts, c => c.Contains("Space") && c.Contains("2 different sources"));
    }

    [Fact]
    public void Pipeline_MacroOverlayJoinsOutput_AndReleaseAllClearsIt()
    {
        var pipeline = new InputPipeline();
        var raw = new ControllerState();

        pipeline.SetMacroOverlay(Buttons.Mask(ButtonId.North));
        pipeline.Process(raw);

        Assert.True(pipeline.Output.IsPressed(ButtonId.North));
        Assert.True(Buttons.IsPressed(pipeline.Frame.VirtualButtons, ButtonId.North));

        pipeline.ReleaseAll();
        Assert.False(pipeline.Output.IsPressed(ButtonId.North));

        // Overlay stayed cleared: the next tick does not resurrect it.
        pipeline.Process(raw);
        Assert.False(pipeline.Output.IsPressed(ButtonId.North));
        Assert.Equal(0ul, pipeline.Frame.VirtualButtons);
    }

    [Fact]
    public void Pipeline_RaisesMacroTrigger_OnRisingEdge()
    {
        var pipeline = new InputPipeline();
        string? fired = null;
        pipeline.MacroTrigger += id => fired = id;

        pipeline.ApplyProfile(new ProfileDocument
        {
            Id = "p",
            Name = "p",
            ButtonMaps =
            [
                new ButtonMappingRule
                {
                    Source = ButtonId.Guide,
                    TargetKind = MappingTargetKind.Macro,
                    MacroId = "macro-x",
                },
            ],
        });

        var raw = new ControllerState { Buttons = Buttons.Mask(ButtonId.Guide) };
        pipeline.Process(raw);
        Assert.Equal("macro-x", fired);

        fired = null;
        pipeline.Process(raw); // held → no refire
        Assert.Null(fired);
    }

    [Fact]
    public void Session_SetMacroOverlay_WhenInactive_IsNoOp()
    {
        using var session = new InputSession();
        session.SetMacroOverlay(Buttons.Mask(ButtonId.South)); // must not throw
    }
}
