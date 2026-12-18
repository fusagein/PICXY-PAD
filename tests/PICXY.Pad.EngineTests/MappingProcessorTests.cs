namespace PICXY.Pad.EngineTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine.Processing;
using Xunit;

public class MappingProcessorTests
{
    [Fact]
    public void NoRules_PassthroughUnchanged()
    {
        var m = new MappingProcessor();
        ulong raw = Buttons.Mask(ButtonId.South) | Buttons.Mask(ButtonId.Start);
        Assert.Equal(raw, m.Map(raw));
    }

    [Fact]
    public void Remap_SouthToEast_MovesThePress()
    {
        var m = new MappingProcessor();
        m.SetRules([
            new ButtonMappingRule
            {
                Source = ButtonId.South,
                TargetKind = MappingTargetKind.VirtualButton,
                TargetButton = ButtonId.East,
            },
        ]);

        ulong output = m.Map(Buttons.Mask(ButtonId.South));
        Assert.True(Buttons.IsPressed(output, ButtonId.East));
        Assert.False(Buttons.IsPressed(output, ButtonId.South));
    }

    [Fact]
    public void UnmappedButtons_PassThrough()
    {
        var m = new MappingProcessor();
        m.SetRules([
            new ButtonMappingRule
            {
                Source = ButtonId.South,
                TargetKind = MappingTargetKind.VirtualButton,
                TargetButton = ButtonId.East,
            },
        ]);

        ulong output = m.Map(Buttons.Mask(ButtonId.South) | Buttons.Mask(ButtonId.Start));
        Assert.True(Buttons.IsPressed(output, ButtonId.Start));
    }

    [Fact]
    public void Toggle_TurnsOnFirstPress_StaysOnRelease_TurnsOffSecondPress()
    {
        var m = new MappingProcessor();
        m.SetRules([
            new ButtonMappingRule
            {
                Source = ButtonId.South,
                TargetKind = MappingTargetKind.VirtualButton,
                TargetButton = ButtonId.East,
                Behavior = MappingBehavior.Toggle,
            },
        ]);

        // Rising edge 1 → latch ON.
        var on = m.Map(Buttons.Mask(ButtonId.South));
        Assert.True(Buttons.IsPressed(on, ButtonId.East));

        // Release → latch stays ON (true toggle, not hold).
        var released = m.Map(0);
        Assert.True(Buttons.IsPressed(released, ButtonId.East));

        // Rising edge 2 → latch flips OFF.
        var off = m.Map(Buttons.Mask(ButtonId.South));
        Assert.False(Buttons.IsPressed(off, ButtonId.East));

        // Release again → stays OFF.
        var releasedAgain = m.Map(0);
        Assert.False(Buttons.IsPressed(releasedAgain, ButtonId.East));
    }

    [Fact]
    public void Toggle_Reset_ClearsLatch()
    {
        var m = new MappingProcessor();
        m.SetRules([
            new ButtonMappingRule
            {
                Source = ButtonId.South,
                TargetKind = MappingTargetKind.VirtualButton,
                TargetButton = ButtonId.East,
                Behavior = MappingBehavior.Toggle,
            },
        ]);

        m.Map(Buttons.Mask(ButtonId.South)); // latch ON
        m.Reset();
        var afterReset = m.Map(0);
        Assert.False(Buttons.IsPressed(afterReset, ButtonId.East));
    }

    [Fact]
    public void DisabledRules_AreIgnored()
    {
        var m = new MappingProcessor();
        m.SetRules([
            new ButtonMappingRule
            {
                Source = ButtonId.South,
                TargetKind = MappingTargetKind.VirtualButton,
                TargetButton = ButtonId.East,
                Enabled = false,
            },
        ]);

        ulong output = m.Map(Buttons.Mask(ButtonId.South));
        // Disabled rule: source passes through untouched (no remap applied).
        Assert.True(Buttons.IsPressed(output, ButtonId.South));
    }

    [Fact]
    public void DetectConflicts_FindsDuplicateSources()
    {
        var conflicts = MappingProcessor.DetectConflicts(
        [
            new ButtonMappingRule { Source = ButtonId.South, TargetKind = MappingTargetKind.VirtualButton, TargetButton = ButtonId.East },
            new ButtonMappingRule { Source = ButtonId.South, TargetKind = MappingTargetKind.VirtualButton, TargetButton = ButtonId.West },
        ]);
        Assert.NotEmpty(conflicts);
    }

    [Fact]
    public void DetectConflicts_FindsDuplicateTargets()
    {
        var conflicts = MappingProcessor.DetectConflicts(
        [
            new ButtonMappingRule { Source = ButtonId.South, TargetKind = MappingTargetKind.VirtualButton, TargetButton = ButtonId.East },
            new ButtonMappingRule { Source = ButtonId.West, TargetKind = MappingTargetKind.VirtualButton, TargetButton = ButtonId.East },
        ]);
        Assert.NotEmpty(conflicts);
    }

    [Fact]
    public void DetectConflicts_NoConflictsWhenClean()
    {
        var conflicts = MappingProcessor.DetectConflicts(
        [
            new ButtonMappingRule { Source = ButtonId.South, TargetKind = MappingTargetKind.VirtualButton, TargetButton = ButtonId.East },
            new ButtonMappingRule { Source = ButtonId.West, TargetKind = MappingTargetKind.VirtualButton, TargetButton = ButtonId.North },
        ]);
        Assert.Empty(conflicts);
    }
}
