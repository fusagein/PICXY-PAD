namespace PICXY.Pad.Virtual.Backends;

using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;

/// <summary>
/// Placeholder backend used until a verified backend (e.g. HIDMaestro, after
/// license/signing audit) is integrated in Phase 5. It reports honest status —
/// it never fabricates virtual devices and never claims readiness.
/// </summary>
public sealed class UnconfiguredBackend : IVirtualControllerBackend
{
    public string Name => "Unconfigured";

    public Task<BackendStatusInfo> GetStatusAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new BackendStatusInfo
        {
            Status = BackendStatus.NotInstalled,
            Message = "No virtual-controller backend verified or integrated yet. " +
                      "See docs/DEPENDENCY-AUDIT.md (TD-005).",
        });

    public Task InitializeAsync(CancellationToken cancellationToken) =>
        throw new BackendException(Name, "Backend not configured. Integration happens in Phase 5.");

    public Task<IVirtualController> CreateAsync(
        VirtualControllerConfiguration configuration, CancellationToken cancellationToken) =>
        throw new BackendException(Name, "Backend not configured. Integration happens in Phase 5.");

    public Task RemoveAsync(Guid controllerId, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
