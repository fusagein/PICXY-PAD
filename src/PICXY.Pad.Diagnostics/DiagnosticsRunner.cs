namespace PICXY.Pad.Diagnostics;

using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Devices.Providers;
using PICXY.Pad.Engine;
using PICXY.Pad.Infrastructure.Platform;
using PICXY.Pad.Profiles.Storage;
using PICXY.Pad.Profiles.Validation;
using PICXY.Pad.Virtual;

/// <summary>One diagnostics outcome: pass / fail / skip with a human detail line.</summary>
public sealed record DiagnosticResult(string Name, string Status, string Detail)
{
    public bool Passed => Status != "fail";

    public string StatusGlyph => Status switch
    {
        "pass" => "✓",
        "fail" => "✗",
        _ => "⏭",
    };
}

/// <summary>
/// Phase 6E: runs the app's own health checks and a real engine
/// micro-benchmark, and exports the results as JSON. Every check reports
/// what it actually observed — skipped checks say why (honesty rule §36).
/// </summary>
public static class DiagnosticsRunner
{
    public static async Task<IReadOnlyList<DiagnosticResult>> RunAsync(
        Action<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var results = new List<DiagnosticResult>();

        progress?.Invoke("Settings store…");
        results.Add(await CheckSettingsAsync(cancellationToken));

        progress?.Invoke("Profile store…");
        results.Add(await CheckProfilesAsync(cancellationToken));

        progress?.Invoke("Resource strings (en/fa)…");
        results.Add(CheckResources());

        progress?.Invoke("Engine micro-benchmark…");
        results.Add(CheckEngineBenchmark());

        progress?.Invoke("Virtual controller backend…");
        results.Add(await CheckVirtualAsync(cancellationToken));

        progress?.Invoke("Gamepad provider…");
        results.Add(CheckProvider());

        progress?.Invoke("Log files…");
        results.Add(CheckLogs());

        return results;
    }

    /// <summary>Serialize results to indented JSON (export button).</summary>
    public static string ToJson(IReadOnlyList<DiagnosticResult> results) =>
        JsonSerializer.Serialize(
            results,
            new JsonSerializerOptions { WriteIndented = true });

    private static async Task<DiagnosticResult> CheckSettingsAsync(CancellationToken ct)
    {
        await Task.Yield();
        try
        {
            string file = AppPaths.SettingsFile;
            if (!File.Exists(file))
                return new DiagnosticResult(
                    "Settings store", "pass",
                    "no settings.json yet (defaults in use)");

            var settings = JsonSerializer.Deserialize<AppSettings>(
                await File.ReadAllTextAsync(file, ct));
            if (settings is null)
                return new DiagnosticResult("Settings store", "fail", "settings.json deserialized to null");

            return new DiagnosticResult(
                "Settings store", "pass",
                $"loaded (theme={settings.Theme}, language={settings.Language})");
        }
        catch (Exception ex)
        {
            return new DiagnosticResult("Settings store", "fail", ex.Message);
        }
    }

    private static async Task<DiagnosticResult> CheckProfilesAsync(CancellationToken ct)
    {
        try
        {
            var store = new JsonProfileStore(AppPaths.ProfilesDirectory);
            var profiles = await store.LoadAllAsync(ct);
            if (profiles.Count == 0)
                return new DiagnosticResult("Profile store", "pass", "no saved profiles (defaults in use)");

            var invalid = profiles
                .Where(p => ProfileValidator.Validate(p).Count > 0)
                .Select(p => p.Name)
                .ToList();
            if (invalid.Count > 0)
                return new DiagnosticResult(
                    "Profile store", "fail",
                    $"{profiles.Count} profiles, invalid: {string.Join(", ", invalid)}");

            return new DiagnosticResult(
                "Profile store", "pass", $"{profiles.Count} profiles, all valid");
        }
        catch (Exception ex)
        {
            return new DiagnosticResult("Profile store", "fail", ex.Message);
        }
    }

    private static DiagnosticResult CheckResources()
    {
        // Works from a repo/dev layout; installed apps have no loose .resw on disk.
        string? root = FindRepoRoot();
        if (root is null)
        {
            return new DiagnosticResult(
                "Resource strings (en/fa)", "skip",
                "source .resw files not reachable from this install location");
        }

        string en = Path.Combine(root, "src", "PICXY.Pad.App", "Strings", "en-us", "Resources.resw");
        string fa = Path.Combine(root, "src", "PICXY.Pad.App", "Strings", "fa-ir", "Resources.resw");
        if (!File.Exists(en) || !File.Exists(fa))
            return new DiagnosticResult("Resource strings (en/fa)", "skip", "Strings folders not found in repo");

        var enKeys = LoadKeys(en);
        var faKeys = LoadKeys(fa);
        var missingInFa = enKeys.Except(faKeys).OrderBy(k => k).ToList();
        var missingInEn = faKeys.Except(enKeys).OrderBy(k => k).ToList();

        if (missingInFa.Count == 0 && missingInEn.Count == 0)
            return new DiagnosticResult(
                "Resource strings (en/fa)", "pass",
                $"{enKeys.Count} keys, full en↔fa parity");

        return new DiagnosticResult(
            "Resource strings (en/fa)", "fail",
            $"parity broken — missing in fa: [{string.Join(", ", missingInFa)}]; " +
            $"missing in en: [{string.Join(", ", missingInEn)}]");
    }

    private static HashSet<string> LoadKeys(string reswPath)
    {
        var doc = XDocument.Load(reswPath);
        return doc.Descendants("data")
            .Select(d => (string?)d.Attribute("name"))
            .Where(n => !string.IsNullOrEmpty(n))
            .Select(n => n!)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "PICXY-PAD.sln")))
                return dir.FullName;
        }
        return null;
    }

    private static DiagnosticResult CheckEngineBenchmark()
    {
        try
        {
            const int warmup = 2_000;
            const int measured = 20_000;

            using var pipeline = new InputPipeline();
            pipeline.ApplyProfile(new ProfileDocument { Id = "bench", Name = "benchmark" });

            var raw = new ControllerState
            {
                LeftStickX = 0.5f,
                LeftStickY = -0.25f,
                RightStickX = 0.1f,
                RightTrigger = 0.4f,
            };
            raw.Buttons = Buttons.Mask(ButtonId.South);

            for (int i = 0; i < warmup; i++)
                pipeline.Process(raw);

            var sw = Stopwatch.StartNew();
            for (int i = 0; i < measured; i++)
            {
                raw.LeftStickX = (i % 255) / 255f;
                raw.Buttons = (i & 1) == 0
                    ? Buttons.Mask(ButtonId.South)
                    : Buttons.Mask(ButtonId.East);
                pipeline.Process(raw);
            }
            sw.Stop();

            double avgUs = sw.Elapsed.TotalMilliseconds * 1000.0 / measured;
            // Budget: well under one 4 ms input tick, generous for CI runners.
            bool ok = avgUs < 500;
            return new DiagnosticResult(
                "Engine micro-benchmark",
                ok ? "pass" : "fail",
                $"{measured:N0} ticks in {sw.Elapsed.TotalMilliseconds:F1} ms " +
                $"(avg {avgUs:F2} µs/tick, budget < 500 µs)");
        }
        catch (Exception ex)
        {
            return new DiagnosticResult("Engine micro-benchmark", "fail", ex.Message);
        }
    }

    private static async Task<DiagnosticResult> CheckVirtualAsync(CancellationToken ct)
    {
        try
        {
            // Same wiring as App DI (TD-005: UnconfiguredBackend until a
            // hardware-verified driver ships).
            var service = new VirtualControllerService(
                new PICXY.Pad.Virtual.Backends.UnconfiguredBackend(),
                Path.Combine(AppPaths.DataDirectory, "virtual-controllers.json"));
            var status = await service.GetStatusAsync(ct);
            string detail = status.Message is null
                ? status.Status.ToString()
                : $"{status.Status} — {status.Message}";
            return new DiagnosticResult("Virtual controller backend", "pass", $"status: {detail}");
        }
        catch (Exception ex)
        {
            return new DiagnosticResult("Virtual controller backend", "fail", ex.Message);
        }
    }

    private static DiagnosticResult CheckProvider()
    {
        try
        {
            using var provider = new HidGamepadProvider();
            return new DiagnosticResult(
                "Gamepad provider", "pass",
                $"loaded ({typeof(HidGamepadProvider).FullName})");
        }
        catch (Exception ex)
        {
            return new DiagnosticResult("Gamepad provider", "fail", ex.Message);
        }
    }

    private static DiagnosticResult CheckLogs()
    {
        try
        {
            string dir = AppPaths.LogsDirectory;
            if (!Directory.Exists(dir))
                return new DiagnosticResult("Log files", "pass", "no log directory yet (clean state)");

            var files = Directory.GetFiles(dir, "*.log");
            long bytes = files.Sum(f => new FileInfo(f).Length);
            return new DiagnosticResult(
                "Log files", "pass",
                $"{files.Length} files, {bytes / 1024.0:F1} KB total in {dir}");
        }
        catch (Exception ex)
        {
            return new DiagnosticResult("Log files", "fail", ex.Message);
        }
    }
}
