namespace PICXY.Pad.Profiles.Storage;

using System.Text.Json;
using System.Text.Json.Serialization;
using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Profiles.Validation;

/// <summary>
/// JSON profile store with versioned schema, strict validation,
/// atomic writes (temp file + rename), and automatic .bak backups.
/// </summary>
public sealed class JsonProfileStore : IProfileStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
        // Imported profiles are data only — never polymorphic type metadata.
        TypeInfoResolver = null,
    };

    private readonly string _directory;

    public JsonProfileStore(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }

    private string PathFor(string id)
    {
        // Sanitize: profiles are identified by GUID-ish ids; refuse path traversal.
        var safe = string.Concat(id.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
        if (safe.Length == 0)
            throw new ProfileValidationException(["Profile id contains no safe characters."]);
        return Path.Combine(_directory, safe + ".json");
    }

    public async Task<IReadOnlyList<ProfileDocument>> LoadAllAsync(CancellationToken ct = default)
    {
        var result = new List<ProfileDocument>();
        foreach (var file in Directory.EnumerateFiles(_directory, "*.json"))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var doc = await ReadFileAsync(file, ct).ConfigureAwait(false);
                if (doc is not null) result.Add(doc);
            }
            catch (JsonException)
            {
                // Corrupt file: skip it (backup remains on disk); do not crash.
            }
            catch (ProfileValidationException)
            {
                // Parses but fails validation: treat as missing so one bad file
                // can never take down the whole profile list.
            }
        }
        return result;
    }

    public async Task<ProfileDocument?> GetAsync(string id, CancellationToken ct = default)
    {
        var path = PathFor(id);
        if (!File.Exists(path)) return null;
        return await ReadFileAsync(path, ct).ConfigureAwait(false);
    }

    public async Task SaveAsync(ProfileDocument profile, CancellationToken ct = default)
    {
        ProfileValidator.EnsureValid(profile);
        profile.ModifiedUtc = DateTimeOffset.UtcNow;
        if (profile.CreatedUtc == default) profile.CreatedUtc = profile.ModifiedUtc;

        var path = PathFor(profile.Id);
        var tmp = path + ".tmp";

        // Backup the previous version before overwrite.
        if (File.Exists(path))
            File.Copy(path, path + ".bak", overwrite: true);

        await using (var stream = new FileStream(
            tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true))
        {
            await JsonSerializer.SerializeAsync(stream, profile, Options, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }

        // Atomic publish: replace destination with the temp file.
        File.Move(tmp, path, overwrite: true);
    }

    public Task DeleteAsync(string id, CancellationToken ct = default)
    {
        var path = PathFor(id);
        if (File.Exists(path)) File.Delete(path);
        if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
        return Task.CompletedTask;
    }

    public async Task ExportAsync(string id, string filePath, CancellationToken ct = default)
    {
        var profile = await GetAsync(id, ct).ConfigureAwait(false)
            ?? throw new PicxyException($"Profile '{id}' not found.");
        ProfileValidator.EnsureValid(profile);
        var json = JsonSerializer.Serialize(profile, Options);
        await File.WriteAllTextAsync(filePath, json, ct).ConfigureAwait(false);
    }

    public async Task<ProfileDocument> ImportAsync(string filePath, CancellationToken ct = default)
    {
        var json = await File.ReadAllTextAsync(filePath, ct).ConfigureAwait(false);

        ProfileDocument? profile;
        try
        {
            profile = JsonSerializer.Deserialize<ProfileDocument>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new ProfileValidationException([$"File is not a valid profile: {ex.Message}"]);
        }
        if (profile is null)
            throw new ProfileValidationException(["File is not a valid profile."]);

        // Migration hook: older schema versions upgrade here (v1 is current).
        if (profile.SchemaVersion < ProfileDocument.CurrentVersion)
            profile = Migrate(profile);

        ProfileValidator.EnsureValid(profile);
        return profile;
    }

    private static ProfileDocument Migrate(ProfileDocument profile)
    {
        // Future migrations: match on profile.SchemaVersion and upgrade step by step.
        // Never silently rewrite without validation after migration.
        profile.SchemaVersion = ProfileDocument.CurrentVersion;
        return profile;
    }

    private static async Task<ProfileDocument?> ReadFileAsync(string path, CancellationToken ct)
    {
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        var doc = await JsonSerializer.DeserializeAsync<ProfileDocument>(stream, Options, ct)
            .ConfigureAwait(false);
        if (doc is null) return null;

        if (doc.SchemaVersion > ProfileDocument.CurrentVersion)
            throw new ProfileValidationException(
                [$"Profile '{doc.Name}' requires a newer version of PICXY PAD."]);

        if (doc.SchemaVersion < ProfileDocument.CurrentVersion)
            doc = Migrate(doc);

        // Validate on load: corrupt-but-parseable files must not go live.
        ProfileValidator.EnsureValid(doc);
        return doc;
    }
}
