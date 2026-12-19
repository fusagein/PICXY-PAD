namespace PICXY.Pad.UnitTests;

using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Profiles.Macros;
using Xunit;

public class MacroStoreAndPlayerTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "picxy-macros-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }

    private sealed class FakeSink : IMacroSink
    {
        public ulong Mask { get; private set; }
        public void SetMacroOverlay(ulong mask) => Mask = mask;
    }

    private static void WaitUntil(Func<bool> condition, int timeoutMs = 3000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition() && DateTime.UtcNow < deadline)
            Thread.Sleep(5);
        Assert.True(condition(), "Condition not met within timeout.");
    }

    private static MacroDefinition Macro(string id, params MacroStep[] steps) => new()
    {
        Id = id,
        Name = id,
        Steps = [.. steps],
    };

    // ===== Store =====

    [Fact]
    public async Task Store_SaveLoadRoundTrip()
    {
        var store = new JsonMacroStore(_dir);
        var macro = Macro("m1",
            new MacroStep { DelayMs = 50, Button = ButtonId.South, Press = true },
            new MacroStep { DelayMs = 50, Button = ButtonId.South, Press = false });

        await store.SaveAsync(macro);
        var loaded = await store.GetAsync("m1");

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Steps.Count);
        Assert.Equal(100, loaded.TotalDelayMs);
        Assert.Equal(ButtonId.South, loaded.Steps[0].Button);

        var all = await store.LoadAllAsync();
        Assert.Single(all);
    }

    [Fact]
    public async Task Store_RejectsEmptyMacro_AndBadDelays()
    {
        var store = new JsonMacroStore(_dir);

        await Assert.ThrowsAsync<PicxyException>(() =>
            store.SaveAsync(Macro("empty")));

        await Assert.ThrowsAsync<PicxyException>(() =>
            store.SaveAsync(Macro("bad-delay",
                new MacroStep { DelayMs = -5, Button = ButtonId.South })));
    }

    // ===== Player =====

    [Fact]
    public async Task Player_PlaysStepsInOrder_ThenReleasesEverything()
    {
        var sink = new FakeSink();
        var player = new MacroPlayer(sink);

        var macro = Macro("seq",
            new MacroStep { DelayMs = 10, Button = ButtonId.South, Press = true },
            new MacroStep { DelayMs = 20, Button = ButtonId.East, Press = true },
            new MacroStep { DelayMs = 10, Button = ButtonId.South, Press = false },
            new MacroStep { DelayMs = 10, Button = ButtonId.East, Press = false });

        await player.PlayAsync(macro);

        // Completed playback always ends with a full release.
        Assert.Equal(0ul, sink.Mask);
        Assert.False(player.IsPlaying);
    }

    [Fact]
    public async Task Player_WhilePlaying_HoldsPressedButtons()
    {
        var sink = new FakeSink();
        var player = new MacroPlayer(sink);

        var macro = Macro("hold",
            new MacroStep { DelayMs = 0, Button = ButtonId.South, Press = true },
            new MacroStep { DelayMs = 400, Button = ButtonId.South, Press = false });

        var playback = player.PlayAsync(macro);

        Assert.True(player.IsPlaying);
        WaitUntil(() => (sink.Mask & Buttons.Mask(ButtonId.South)) != 0);

        await playback;
        Assert.Equal(0ul, sink.Mask);
    }

    [Fact]
    public async Task Player_Stop_ClearsOverlayPromptly()
    {
        var sink = new FakeSink();
        var player = new MacroPlayer(sink);

        var macro = Macro("long",
            new MacroStep { DelayMs = 0, Button = ButtonId.South, Press = true },
            new MacroStep { DelayMs = 5000, Button = ButtonId.South, Press = false });

        var playback = player.PlayAsync(macro);
        WaitUntil(() => (sink.Mask & Buttons.Mask(ButtonId.South)) != 0);

        player.Stop();
        await playback.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(0ul, sink.Mask);
        Assert.False(player.IsPlaying);
    }

    [Fact]
    public async Task Player_SecondPlay_SupersedesFirst_WithoutWipingItsOverlay()
    {
        var sink = new FakeSink();
        var player = new MacroPlayer(sink);

        var first = Macro("first",
            new MacroStep { DelayMs = 0, Button = ButtonId.South, Press = true },
            new MacroStep { DelayMs = 5000, Button = ButtonId.South, Press = false });
        var second = Macro("second",
            new MacroStep { DelayMs = 0, Button = ButtonId.East, Press = true },
            new MacroStep { DelayMs = 20, Button = ButtonId.East, Press = false });

        var firstTask = player.PlayAsync(first);
        WaitUntil(() => (sink.Mask & Buttons.Mask(ButtonId.South)) != 0);

        var secondTask = player.PlayAsync(second);

        // The new macro's press must actually land (the old one must not wipe it).
        WaitUntil(() => (sink.Mask & Buttons.Mask(ButtonId.East)) != 0);

        await secondTask;
        await firstTask.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(0ul, sink.Mask);
        Assert.False(player.IsPlaying);
    }

    [Fact]
    public void Service_Facade_PlaysThroughStore()
    {
        var sink = new FakeSink();
        var store = new JsonMacroStore(_dir);
        var service = new MacroService(store, new MacroPlayer(sink));

        var macro = Macro("via-service",
            new MacroStep { DelayMs = 0, Button = ButtonId.North, Press = true },
            new MacroStep { DelayMs = 15, Button = ButtonId.North, Press = false });

        service.SaveAsync(macro).GetAwaiter().GetResult();
        service.PlayAsync("via-service").GetAwaiter().GetResult();

        Assert.Equal(0ul, sink.Mask);
        Assert.False(service.IsPlaying);
        Assert.ThrowsAsync<PicxyException>(() => service.PlayAsync("missing"))
            .GetAwaiter().GetResult();
    }
}
