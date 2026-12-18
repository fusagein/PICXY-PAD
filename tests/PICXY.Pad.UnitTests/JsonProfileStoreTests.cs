namespace PICXY.Pad.UnitTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Profiles.Storage;
using Xunit;

public class JsonProfileStoreTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "picxy-tests-" + Guid.NewGuid().ToString("N"));

    private JsonProfileStore CreateStore() => new(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static ProfileDocument NewProfile(string id, string name) => new()
    {
        Id = id,
        Name = name,
    };

    [Fact]
    public async Task SaveAndLoad_RoundTrips()
    {
        var store = CreateStore();
        await store.SaveAsync(NewProfile("p1", "First"));

        var loaded = await store.GetAsync("p1");
        Assert.NotNull(loaded);
        Assert.Equal("First", loaded!.Name);
        Assert.Equal(ProfileDocument.CurrentVersion, loaded.SchemaVersion);
    }

    [Fact]
    public async Task LoadAll_ReturnsAllSaved()
    {
        var store = CreateStore();
        await store.SaveAsync(NewProfile("a", "A"));
        await store.SaveAsync(NewProfile("b", "B"));

        var all = await store.LoadAllAsync();
        Assert.Equal(2, all.Count);
    }

    [Fact]
    public async Task Delete_RemovesProfile()
    {
        var store = CreateStore();
        await store.SaveAsync(NewProfile("gone", "Gone"));
        await store.DeleteAsync("gone");
        Assert.Null(await store.GetAsync("gone"));
    }

    [Fact]
    public async Task Save_CreatesBackupOnOverwrite()
    {
        var store = CreateStore();
        await store.SaveAsync(NewProfile("p", "v1"));
        await store.SaveAsync(NewProfile("p", "v2"));

        var bak = Path.Combine(_dir, "p.json.bak");
        Assert.True(File.Exists(bak), "Overwrite must keep a .bak of the previous version");
        Assert.Contains("v1", await File.ReadAllTextAsync(bak));
    }

    [Fact]
    public async Task Import_RejectsInvalidJson()
    {
        var store = CreateStore();
        var file = Path.Combine(_dir, "broken.json");
        await File.WriteAllTextAsync(file, "{ not valid json");

        await Assert.ThrowsAsync<PICXY.Pad.Core.Exceptions.ProfileValidationException>(
            () => store.ImportAsync(file));
    }

    [Fact]
    public async Task ExportImport_RoundTrips()
    {
        var store = CreateStore();
        await store.SaveAsync(NewProfile("exp", "Exported"));

        var outPath = Path.Combine(_dir, "exported.json");
        await store.ExportAsync("exp", outPath);
        var imported = await store.ImportAsync(outPath);

        Assert.Equal("exp", imported.Id);
        Assert.Equal("Exported", imported.Name);
    }

    [Fact]
    public async Task PathTraversalId_IsSanitized()
    {
        var store = CreateStore();
        // The store strips unsafe characters — must not escape the directory.
        await store.SaveAsync(NewProfile("../../evil", "Escape"));
        var files = Directory.GetFiles(_dir, "*.json");
        Assert.Single(files);
        Assert.DoesNotContain(files, f => f.Contains(".."));
    }
}
