namespace PICXY.Pad.Diagnostics.Logging;

/// <summary>Severity levels for structured logging.</summary>
public enum LogLevel { Debug = 0, Info = 1, Warn = 2, Error = 3 }

/// <summary>
/// Minimal structured logger: line-based JSON to a bounded rolling file.
/// Never logs personal data; callers redact serials before logging (spec §24).
/// </summary>
public sealed class RollingFileLogger : IDisposable
{
    private readonly string _directory;
    private readonly long _maxFileBytes;
    private readonly int _maxFiles;
    private readonly object _gate = new();
    private StreamWriter? _writer;
    private long _currentBytes;

    public LogLevel MinimumLevel { get; set; } = LogLevel.Info;

    public RollingFileLogger(string directory, long maxFileBytes = 5 * 1024 * 1024, int maxFiles = 5)
    {
        _directory = directory;
        _maxFileBytes = maxFileBytes;
        _maxFiles = maxFiles;
        Directory.CreateDirectory(_directory);
        OpenWriter();
    }

    public void Debug(string category, string message) => Write(LogLevel.Debug, category, message, null);
    public void Info(string category, string message) => Write(LogLevel.Info, category, message, null);
    public void Warn(string category, string message) => Write(LogLevel.Warn, category, message, null);
    public void Error(string category, string message, Exception? ex = null) =>
        Write(LogLevel.Error, category, message, ex);

    private void Write(LogLevel level, string category, string message, Exception? ex)
    {
        if (level < MinimumLevel) return;

        var line = System.Text.Json.JsonSerializer.Serialize(new
        {
            ts = DateTimeOffset.UtcNow.ToString("O"),
            level = level.ToString().ToLowerInvariant(),
            cat = category,
            msg = message,
            err = ex?.Message,
        });

        lock (_gate)
        {
            if (_writer is null) return;
            _writer.WriteLine(line);
            _writer.Flush();
            _currentBytes += line.Length + 2;

            if (_currentBytes >= _maxFileBytes) Rotate();
        }
    }

    private void OpenWriter()
    {
        var path = Path.Combine(_directory,
            $"picxy-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.log");
        _writer = new StreamWriter(new FileStream(
            path, FileMode.Append, FileAccess.Write, FileShare.Read));
        _currentBytes = 0;
    }

    private void Rotate()
    {
        _writer?.Dispose();
        _writer = null;

        // Bound disk usage: keep only the newest _maxFiles logs.
        var files = Directory.GetFiles(_directory, "picxy-*.log")
            .OrderBy(File.GetCreationTimeUtc)
            .ToList();
        while (files.Count >= _maxFiles)
        {
            try { File.Delete(files[0]); } catch { /* locked */ }
            files.RemoveAt(0);
        }

        OpenWriter();
    }

    public void Clear()
    {
        lock (_gate)
        {
            _writer?.Dispose();
            _writer = null;
            foreach (var file in Directory.GetFiles(_directory, "picxy-*.log"))
            {
                try { File.Delete(file); } catch { }
            }
            OpenWriter();
        }
    }

    public void Dispose()
    {
        lock (_gate) { _writer?.Dispose(); _writer = null; }
    }
}
