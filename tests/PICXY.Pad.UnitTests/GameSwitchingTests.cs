namespace PICXY.Pad.UnitTests;

using System.Diagnostics;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Games;
using PICXY.Pad.Games.Detection;
using PICXY.Pad.Profiles;
using PICXY.Pad.Profiles.Storage;
using Xunit;

public class GameSwitchingTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "picxy-games-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }

    private static void WaitUntil(Func<bool> condition, int timeoutMs = 3000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition() && DateTime.UtcNow < deadline)
            Thread.Sleep(10);
        Assert.True(condition(), "Condition not met within timeout.");
    }

    [Fact]
    public async Task Store_RoundTrip_UpdateAndDelete()
    {
        var store = new GameLibraryStore(Path.Combine(_dir, "games.json"));

        var entry = new GameLibraryEntry
        {
            Name = "Elden Ring",
            ProcessName = "eldenring",
            ProfileId = "profile-1",
        };
        await store.SaveAsync(entry);

        var all = await store.LoadAllAsync();
        Assert.Single(all);
        Assert.Equal("eldenring", all[0].ProcessName);

        // Update (same id) does not duplicate.
        entry.AutoSwitch = false;
        await store.SaveAsync(entry);
        all = await store.LoadAllAsync();
        Assert.Single(all);
        Assert.False(all[0].AutoSwitch);

        await store.DeleteAsync(entry.Id);
        Assert.Empty(await store.LoadAllAsync());
    }

    [Fact]
    public async Task Store_EmptyNames_Rejected_CorruptFileYieldsEmptyList()
    {
        var path = Path.Combine(_dir, "games.json");
        var store = new GameLibraryStore(path);

        await Assert.ThrowsAsync<Core.Exceptions.PicxyException>(() =>
            store.SaveAsync(new GameLibraryEntry { Name = " ", ProcessName = "x" }));

        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(path, "{ definitely not json");
        Assert.Empty(await store.LoadAllAsync());
    }

    /// <summary>
    /// End-to-end (no hardware, no games): watch the CURRENT test process as if
    /// it were a game, verify profile activation on detection and revert on exit.
    /// </summary>
    [Fact]
    public async Task DetectedProcess_ActivatesAssignedProfile_ThenRevertsOnExit()
    {
        var libraryPath = Path.Combine(_dir, "games.json");
        var profileDir = Path.Combine(_dir, "profiles");
        Directory.CreateDirectory(profileDir);

        var profileStore = new JsonProfileStore(profileDir);
        await profileStore.SaveAsync(new ProfileDocument { Id = "default-p", Name = "Default" });
        await profileStore.SaveAsync(new ProfileDocument { Id = "game-p", Name = "For Game" });

        var resolver = new ProfileResolver(profileStore, Path.Combine(_dir, "resolver.json"));
        await resolver.SetDefaultAsync("default-p");
        Assert.Equal("default-p", resolver.ActiveProfile?.Id);

        var library = new GameLibraryStore(libraryPath);
        var detection = new ProcessGameDetectionService();
        using var switching = new GameProfileSwitchingService(library, detection, resolver);

        await switching.ReloadAsync(); // empty watch list

        // "Launch the game": register the currently running test process.
        var processName = Process.GetCurrentProcess().ProcessName;
        var entry = new GameLibraryEntry
        {
            Name = "Test Game",
            ProcessName = processName,
            ProfileId = "game-p",
        };
        await library.SaveAsync(entry);
        await switching.ReloadAsync();

        await detection.ScanAsync();
        WaitUntil(() => resolver.ActiveProfile?.Id == "game-p");
        Assert.Equal("game", resolver.Reason);
        // ActiveGame reports the library's display name, not the raw process name.
        Assert.Equal("Test Game", detection.ActiveGame);

        // "Close the game": remove the entry → no watched process → revert.
        await library.DeleteAsync(entry.Id);
        await switching.ReloadAsync();
        await detection.ScanAsync();
        WaitUntil(() => resolver.ActiveProfile?.Id == "default-p");
        Assert.Equal("default", resolver.Reason);
        Assert.Null(detection.ActiveGame);
    }

    [Fact]
    public async Task WatchedProcess_WithoutProfile_KeepsCurrentProfile()
    {
        var library = new GameLibraryStore(Path.Combine(_dir, "games2.json"));
        var profileDir = Path.Combine(_dir, "profiles2");
        Directory.CreateDirectory(profileDir);
        var profileStore = new JsonProfileStore(profileDir);
        await profileStore.SaveAsync(new ProfileDocument { Id = "p1", Name = "P1" });

        var resolver = new ProfileResolver(profileStore, Path.Combine(_dir, "resolver2.json"));
        await resolver.SetActiveAsync("p1");

        var detection = new ProcessGameDetectionService();
        using var switching = new GameProfileSwitchingService(library, detection, resolver);

        await library.SaveAsync(new GameLibraryEntry
        {
            Name = "No Profile Game",
            ProcessName = Process.GetCurrentProcess().ProcessName,
            ProfileId = null,
        });
        await switching.ReloadAsync();

        await detection.ScanAsync();
        WaitUntil(() => detection.ActiveGame is not null);

        // Still the same profile — no assignment means no switch.
        Assert.Equal("p1", resolver.ActiveProfile?.Id);
        Assert.Equal("manual", resolver.Reason);
    }
}
