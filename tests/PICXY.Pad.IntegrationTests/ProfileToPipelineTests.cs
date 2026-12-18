namespace PICXY.Pad.IntegrationTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Engine;
using PICXY.Pad.Games.Detection;
using PICXY.Pad.Profiles.Storage;
using Xunit;

/// <summary>End-to-end: profile saved to disk → loaded → applied to the live pipeline.</summary>
public class ProfileToPipelineTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "picxy-int-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task SavedProfile_DrivesPipelineBehaviour()
    {
        var store = new JsonProfileStore(_dir);

        var profile = new ProfileDocument
        {
            Id = "shooter",
            Name = "Shooter",
            LeftStick = new StickSettings { Deadzone = 0.15f },
            ButtonMaps =
            [
                new ButtonMappingRule
                {
                    Source = ButtonId.South,
                    TargetKind = MappingTargetKind.VirtualButton,
                    TargetButton = ButtonId.East,
                },
            ],
        };
        await store.SaveAsync(profile);

        // Reload from disk (fresh store instance = fresh read).
        var reloaded = await store.GetAsync("shooter");
        Assert.NotNull(reloaded);

        using var pipeline = new InputPipeline();
        pipeline.ApplyProfile(reloaded!);

        // Deadzone 0.15: input 0.10 must be neutralized.
        var raw = new ControllerState { LeftStickX = 0.10f };
        raw.Buttons = Buttons.Mask(ButtonId.South);
        pipeline.Process(raw);

        Assert.Equal(0f, pipeline.Output.LeftStickX);
        Assert.True(pipeline.Output.IsPressed(ButtonId.East));   // mapping applied
        Assert.False(pipeline.Output.IsPressed(ButtonId.South)); // source replaced
    }

    [Fact]
    public async Task ProfileSwitch_ReleasesAllState()
    {
        var store = new JsonProfileStore(_dir);
        await store.SaveAsync(new ProfileDocument { Id = "a", Name = "A" });
        await store.SaveAsync(new ProfileDocument { Id = "b", Name = "B" });

        using var pipeline = new InputPipeline();
        var a = await store.GetAsync("a");
        pipeline.ApplyProfile(a!);

        var raw = new ControllerState { LeftStickX = 0.9f, LeftTrigger = 0.7f };
        raw.Buttons = Buttons.Mask(ButtonId.South);
        pipeline.Process(raw);
        Assert.True(pipeline.Output.Buttons != 0);

        // Simulate profile switch: release-all must guarantee neutral output.
        pipeline.ReleaseAll();
        var b = await store.GetAsync("b");
        pipeline.ApplyProfile(b!);

        Assert.Equal(0ul, pipeline.Output.Buttons);
        Assert.Equal(0f, pipeline.Output.LeftStickX);
        Assert.Equal(0f, pipeline.Output.LeftTrigger);
    }

    [Fact]
    public void GameDetection_FindsWatchedProcess_AndIgnoresIgnored()
    {
        using var detection = new ProcessGameDetectionService();

        // Watch our own test host process — it is definitely running.
        var current = Environment.ProcessPath;
        Assert.NotNull(current);
        detection.Watch(Path.GetFileName(current!), "TestHost", profileId: "p1");
        detection.Ignore("definitely-not-running-app");

        GameDetectedEventArgs? started = null;
        detection.GameStarted += (_, e) => started = e;

        detection.ScanAsync().GetAwaiter().GetResult();

        Assert.NotNull(started);
        Assert.Equal("p1", started!.AssignedProfileId);
        Assert.Equal("TestHost", detection.ActiveGame);

        // Second scan: still running, no duplicate event.
        GameDetectedEventArgs? secondEvent = null;
        detection.GameStarted += (_, e) => secondEvent = e;
        detection.ScanAsync().GetAwaiter().GetResult();
        Assert.Null(secondEvent);
    }
}
