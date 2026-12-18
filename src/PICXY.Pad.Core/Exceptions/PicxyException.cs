namespace PICXY.Pad.Core.Exceptions;

/// <summary>Base exception for all PICXY PAD domain errors.</summary>
public class PicxyException : Exception
{
    public PicxyException(string message) : base(message) { }
    public PicxyException(string message, Exception? inner) : base(message, inner) { }
}

/// <summary>Device open/read/identity failures.</summary>
public class DeviceException : PicxyException
{
    public string? DeviceId { get; }
    public DeviceException(string message, string? deviceId = null, Exception? inner = null)
        : base(message, inner) => DeviceId = deviceId;
}

/// <summary>Profile schema validation or migration failures.</summary>
public class ProfileValidationException : PicxyException
{
    public IReadOnlyList<string> Errors { get; }
    public ProfileValidationException(IReadOnlyList<string> errors)
        : base($"Profile validation failed: {string.Join("; ", errors)}") => Errors = errors;
}

/// <summary>Virtual backend failures (never crash the whole application).</summary>
public class BackendException : PicxyException
{
    public string BackendName { get; }
    public BackendException(string backendName, string message, Exception? inner = null)
        : base($"[{backendName}] {message}", inner) => BackendName = backendName;
}

/// <summary>Driver/component operations that require elevation were attempted without it.</summary>
public class ElevationRequiredException : PicxyException
{
    public ElevationRequiredException(string operation)
        : base($"Operation '{operation}' requires Administrator elevation.") { }
}
