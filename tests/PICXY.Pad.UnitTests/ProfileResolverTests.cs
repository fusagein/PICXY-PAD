namespace PICXY.Pad.UnitTests;

using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Profiles;
using PICXY.Pad.Profiles.Storage;
using Xunit;

public class ProfileResolverTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "picxy-resolver-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }

    private JsonProfileStore NewStore() => new(_dir);

    private ProfileResolver NewResolver() =>
        new(NewStore(), Path.Combine(_dir, "resolver.json"));

    private static ProfileDocument Doc(string id, string name) => new() { Id = id, Name = name };

    [Fact]
    public async Task SetDefault_ActivatesImmediately_WhenNoGameIsRunning()
    {
        var store = NewStore();
        await store.SaveAsync(Doc("a", "Default One"));
        var resolver = NewResolver();

        await resolver.SetDefaultAsync("a");

        Assert.Equal("a", resolver.ActiveProfile?.Id);
        Assert.Equal("default", resolver.Reason);
        Assert.Equal("a", resolver.DefaultProfileId);
    }

    [Fact]
    public async Task GameActivation_ThenRevert_ReturnsToDefault()
    {
        var store = NewStore();
        await store.SaveAsync(Doc("a", "Default"));
        await store.SaveAsync(Doc("b", "For Game"));
        var resolver = NewResolver();
        await resolver.SetDefaultAsync("a");

        await resolver.SetActiveForGameAsync("b");
        Assert.Equal("b", resolver.ActiveProfile?.Id);
        Assert.Equal("game", resolver.Reason);

        await resolver.RevertToDefaultAsync();
        Assert.Equal("a", resolver.ActiveProfile?.Id);
        Assert.Equal("default", resolver.Reason);
    }

    [Fact]
    public async Task State_SurvivesRestart()
    {
        var store = NewStore();
        await store.SaveAsync(Doc("a", "Default"));
        await store.SaveAsync(Doc("b", "Active"));

        var first = NewResolver();
        await first.SetDefaultAsync("a");
        await first.SetActiveAsync("b");

        var second = NewResolver();          // fresh instance = app restart
        await second.LoadStateAsync();

        Assert.Equal("b", second.ActiveProfile?.Id);
        Assert.Equal("a", second.DefaultProfileId);
        Assert.Equal("manual", second.Reason);
    }

    [Fact]
    public async Task ActivatingMissingProfile_Throws()
    {
        var resolver = NewResolver();
        await Assert.ThrowsAsync<PicxyException>(() => resolver.SetActiveAsync("nope"));
    }

    [Fact]
    public async Task ReactivatingSameProfile_WithChangedContent_RaisesEvent_KeepsGameReason()
    {
        var store = NewStore();
        await store.SaveAsync(Doc("b", "For Game"));
        var resolver = NewResolver();
        await resolver.SetActiveForGameAsync("b");

        int events = 0;
        string? eventReason = null;
        resolver.ActiveProfileChanged += (_, e) => { events++; eventReason = e.Reason; };

        // Same id, same content → no event.
        await resolver.SetActiveAsync("b");
        Assert.Equal(0, events);

        // Content change (profile edited + saved) → refresh event, reason preserved.
        await Task.Delay(30); // ensure ModifiedUtc actually differs from the first save
        var edited = Doc("b", "For Game (edited)");
        await store.SaveAsync(edited);
        await resolver.SetActiveAsync("b");

        Assert.Equal(1, events);
        Assert.Equal("game", eventReason);
        Assert.Equal("For Game (edited)", resolver.ActiveProfile?.Name);
        Assert.Equal("game", resolver.Reason);
    }

    [Fact]
    public async Task CorruptStateFile_FallsBackToFreshState()
    {
        var store = NewStore();
        await store.SaveAsync(Doc("a", "Default"));
        await File.WriteAllTextAsync(Path.Combine(_dir, "resolver.json"), "{ not json");

        var resolver = NewResolver();
        await resolver.LoadStateAsync(); // must not throw

        Assert.Null(resolver.ActiveProfile);
    }
}
