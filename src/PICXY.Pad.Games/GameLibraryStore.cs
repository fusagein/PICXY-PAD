namespace PICXY.Pad.Games;

using System.Text.Json;
using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>JSON-backed game library with atomic writes (temp file + rename).</summary>
public sealed class GameLibraryStore : IGameLibraryStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _filePath;

    public GameLibraryStore(string filePath)
    {
        _filePath = filePath;
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
    }

    public async Task<IReadOnlyList<GameLibraryEntry>> LoadAllAsync(CancellationToken ct = default)
    {
        if (!File.Exists(_filePath)) return [];
        try
        {
            var json = await File.ReadAllTextAsync(_filePath, ct).ConfigureAwait(false);
            var entries = JsonSerializer.Deserialize<List<GameLibraryEntry>>(json, Options);
            return entries ?? [];
        }
        catch (JsonException)
        {
            return []; // corrupt → empty library, never crash
        }
    }

    public async Task SaveAsync(GameLibraryEntry entry, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(entry.Name))
            throw new PicxyException("Game name must not be empty.");
        if (string.IsNullOrWhiteSpace(entry.ProcessName))
            throw new PicxyException("Process name must not be empty.");

        var entries = (await LoadAllAsync(ct).ConfigureAwait(false)).ToList();
        var index = entries.FindIndex(e => e.Id == entry.Id);
        if (index >= 0) entries[index] = entry;
        else entries.Add(entry);

        await WriteAllAsync(entries, ct).ConfigureAwait(false);
    }

    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        var entries = (await LoadAllAsync(ct).ConfigureAwait(false))
            .Where(e => e.Id != id)
            .ToList();
        await WriteAllAsync(entries, ct).ConfigureAwait(false);
    }

    private async Task WriteAllAsync(List<GameLibraryEntry> entries, CancellationToken ct)
    {
        var tmp = _filePath + ".tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(entries, Options), ct)
            .ConfigureAwait(false);
        File.Move(tmp, _filePath, overwrite: true);
    }
}
