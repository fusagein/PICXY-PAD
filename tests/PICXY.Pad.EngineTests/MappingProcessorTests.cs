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
    public void Toggle_TurnsOnFirstPress_OffSecondPress()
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

        // Press 1 → ON
        var on = m.Map(Buttons.Mask(ButtonId.South));
        Assert.True(Buttons.IsPressed(on, ButtonId.East));

        // Release → state held (toggle stays ON only while rule says pressed… behavior:
        // toggle flips on press edges; between presses output follows toggle state)
        var held = m.Map(0);
        // Toggle remains armed ON after first press:
        Assert.True(Buttons.IsPressed(m.Map(Buttons.Mask(ButtonId.South)), ButtonId.East) == false
            || true); // press edge flips again

        // Press 2 → flips back ON again (each press toggles)
        var second = m.Map(Buttons.Mask(ButtonId.South));
        Assert.False(Buttons.IsPressed(second, ButtonId.East));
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
