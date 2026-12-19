namespace PICXY.Pad.Profiles.Macros;

using System.Text.Json;
using System.Text.Json.Serialization;
using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Models;

/// <summary>JSON macro store: versionless data files, atomic writes, .bak backups.</summary>
public sealed class JsonMacroStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _directory;

    public JsonMacroStore(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }

    public async Task<IReadOnlyList<MacroDefinition>> LoadAllAsync(CancellationToken ct = default)
    {
        var result = new List<MacroDefinition>();
        foreach (var file in Directory.EnumerateFiles(_directory, "*.json"))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var macro = await ReadFileAsync(file, ct).ConfigureAwait(false);
                if (macro is not null) result.Add(macro);
            }
            catch (JsonException)
            {
                // Corrupt file: skip (backup remains on disk).
            }
        }
        return result;
    }

    public async Task<MacroDefinition?> GetAsync(string id, CancellationToken ct = default)
    {
        var path = PathFor(id);
        if (!File.Exists(path)) return null;
        return await ReadFileAsync(path, ct).ConfigureAwait(false);
    }

    public async Task SaveAsync(MacroDefinition macro, CancellationToken ct = default)
    {
        Validate(macro);
        macro.ModifiedUtc = DateTimeOffset.UtcNow;

        var path = PathFor(macro.Id);
        if (File.Exists(path)) File.Copy(path, path + ".bak", overwrite: true);

        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(macro, Options), ct)
            .ConfigureAwait(false);
        File.Move(tmp, path, overwrite: true);
    }

    public Task DeleteAsync(string id, CancellationToken ct = default)
    {
        var path = PathFor(id);
        if (File.Exists(path)) File.Delete(path);
        if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
        return Task.CompletedTask;
    }

    private static void Validate(MacroDefinition macro)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(macro.Id)) errors.Add("Macro id must not be empty.");
        if (string.IsNullOrWhiteSpace(macro.Name)) errors.Add("Macro name must not be empty.");
        else if (macro.Name.Length > 100) errors.Add("Macro name must be 100 characters or fewer.");
        if (macro.Steps.Count == 0) errors.Add("Macro must contain at least one step.");
        if (macro.Steps.Count > 256) errors.Add("Macro may contain at most 256 steps.");
        foreach (var step in macro.Steps)
        {
            if (step.DelayMs < 0 || step.DelayMs > 60_000)
                errors.Add($"Step delay {step.DelayMs} ms is outside 0–60000 ms.");
            if (!Enum.IsDefined(step.Button))
                errors.Add($"Step references unknown button '{step.Button}'.");
        }
        if (errors.Count > 0) throw new PicxyException(string.Join(" ", errors));
    }

    private string PathFor(string id)
    {
        var safe = string.Concat(id.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
        if (safe.Length == 0) throw new PicxyException("Macro id contains no safe characters.");
        return Path.Combine(_directory, safe + ".json");
    }

    private static async Task<MacroDefinition?> ReadFileAsync(string path, CancellationToken ct)
    {
        var json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
        var macro = JsonSerializer.Deserialize<MacroDefinition>(json, Options);
        if (macro is null) return null;
        Validate(macro);
        return macro;
    }
}
