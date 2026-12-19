namespace PICXY.Pad.Virtual;

using System.Text.Json;
using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Virtual.Backends;

/// <summary>Public snapshot of one virtual-controller slot.</summary>
public sealed record VirtualSlotInfo
{
    public required int SlotIndex { get; init; }
    public required bool Occupied { get; init; }
    public string? OutputType { get; init; }
    public string? SourceDeviceId { get; init; }
    public string? VirtualDeviceId { get; init; }
    public bool IsSimulated { get; init; }
}

/// <summary>
/// Application-side virtual controller manager (Phase 5):
/// • slot management (max <see cref="MaxSlots"/> controllers, deterministic assignment)
/// • lifecycle: initialize → attach → route → detach, with crash recovery from
///   an atomically-persisted state file
/// • output routing: engine states → attached controllers (hot path, non-blocking)
/// • feedback-loop prevention: re-entrant routing is refused and counted
/// • duplicate-input prevention: output devices are registered and reported so
///   the app never opens its own virtual device as an input source
/// • emergency release: detach everything + clear recovery state, immediately
/// </summary>
public sealed class VirtualControllerService : IAsyncDisposable
{
    public const int MaxSlots = 4;

    private sealed class SlotState
    {
        public required IVirtualController Controller { get; init; }
        public required VirtualControllerConfiguration Config { get; init; }
        public required string VirtualDeviceId { get; init; }
    }

    private sealed class PersistedSlot
    {
        public int Slot { get; set; }
        public string OutputType { get; set; } = "";
        public string SourceDeviceId { get; set; } = "";
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly object _gate = new();
    private readonly SlotState?[] _slots = new SlotState?[MaxSlots];
    private readonly HashSet<string> _outputDeviceIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _statePath;

    private IVirtualControllerBackend _backend;
    private bool _initialized;
    private int _routeDepth;

    public VirtualControllerService(IVirtualControllerBackend backend, string stateFilePath)
    {
        _backend = backend;
        _statePath = stateFilePath;
    }

    /// <summary>Master switch for engine → virtual routing (UI toggle).</summary>
    public bool RoutingEnabled { get; set; } = true;

    /// <summary>Re-entrant routing attempts refused (feedback-loop guard).</summary>
    public long FeedbackGuardTrips { get; private set; }

    /// <summary>Duplicate-input checks that identified an output device.</summary>
    public long DuplicateInputBlocks { get; private set; }

    /// <summary>States actually submitted to a controller (measured, not claimed).</summary>
    public long TotalRoutedStates { get; private set; }

    public IVirtualControllerBackend Backend
    {
        get { lock (_gate) return _backend; }
    }

    public event EventHandler? SlotsChanged;
    public event EventHandler<string>? EmergencyStopped;

    // ===== Status / lifecycle =====

    public Task<BackendStatusInfo> GetStatusAsync(CancellationToken ct = default)
    {
        IVirtualControllerBackend backend;
        lock (_gate) backend = _backend;
        return backend.GetStatusAsync(ct);
    }

    /// <summary>Initialize the backend once; honest failure when not configured.</summary>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        IVirtualControllerBackend backend;
        lock (_gate)
        {
            if (_initialized) return;
            backend = _backend;
        }

        await backend.InitializeAsync(ct).ConfigureAwait(false);
        lock (_gate) _initialized = true;
    }

    /// <summary>
    /// Swap the backend (e.g. enable simulation). Existing controllers are
    /// detached first so no slot can outlive its backend.
    /// </summary>
    public async Task UseBackendAsync(IVirtualControllerBackend backend, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(backend);
        await DetachAllAsync(ct).ConfigureAwait(false);
        lock (_gate)
        {
            _backend = backend;
            _initialized = false;
        }
    }

    // ===== Slots =====

    public IReadOnlyList<VirtualSlotInfo> GetSlots()
    {
        lock (_gate)
        {
            var result = new List<VirtualSlotInfo>(MaxSlots);
            for (int i = 0; i < MaxSlots; i++)
            {
                var state = _slots[i];
                result.Add(state is null
                    ? new VirtualSlotInfo { SlotIndex = i, Occupied = false }
                    : new VirtualSlotInfo
                    {
                        SlotIndex = i,
                        Occupied = true,
                        OutputType = state.Config.OutputType,
                        SourceDeviceId = state.Config.SourceDeviceId,
                        VirtualDeviceId = state.VirtualDeviceId,
                        IsSimulated = state.Controller is SimulatedVirtualController,
                    });
            }
            return result;
        }
    }

    /// <summary>Attach a virtual controller into a free slot. Returns the slot index.</summary>
    public async Task<int> AttachAsync(VirtualControllerConfiguration config, CancellationToken ct = default)
    {
        await InitializeAsync(ct).ConfigureAwait(false);

        IVirtualControllerBackend backend;
        lock (_gate) backend = _backend;

        int slot;
        lock (_gate)
        {
            slot = config.SlotIndex;
            if (slot < 0 || slot >= MaxSlots || _slots[slot] is not null)
            {
                slot = Array.FindIndex(_slots, s => s is null);
                if (slot < 0)
                    throw new PicxyException(
                        $"All {MaxSlots} virtual controller slots are occupied — detach one first.");
            }
        }

        var placed = config with { SlotIndex = slot };
        var controller = await backend.CreateAsync(placed, ct).ConfigureAwait(false);
        var virtualDeviceId = $"virtual:{controller.Id:N}";

        lock (_gate)
        {
            if (_slots[slot] is not null)
            {
                // Lost the race for this slot — clean up and fail honestly.
                controller.Dispose();
                throw new PicxyException($"Slot {slot} was taken concurrently.");
            }
            _slots[slot] = new SlotState
            {
                Controller = controller,
                Config = placed,
                VirtualDeviceId = virtualDeviceId,
            };
            _outputDeviceIds.Add(virtualDeviceId);
        }

        await PersistStateAsync(ct).ConfigureAwait(false);
        SlotsChanged?.Invoke(this, EventArgs.Empty);
        return slot;
    }

    public async Task DetachAsync(int slot, CancellationToken ct = default)
    {
        SlotState? state;
        lock (_gate)
        {
            if (slot < 0 || slot >= MaxSlots || _slots[slot] is null) return;
            state = _slots[slot];
            _slots[slot] = null;
            _outputDeviceIds.Remove(state!.VirtualDeviceId);
        }

        state!.Controller.ReleaseAll();
        state.Controller.Dispose();
        try
        {
            await Backend.RemoveAsync(state.Controller.Id, ct).ConfigureAwait(false);
        }
        catch (BackendException)
        {
            // Backend already gone — local cleanup is what matters.
        }

        await PersistStateAsync(ct).ConfigureAwait(false);
        SlotsChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task DetachAllAsync(CancellationToken ct = default)
    {
        for (int i = 0; i < MaxSlots; i++)
            await DetachAsync(i, ct).ConfigureAwait(false);
    }

    // ===== Output routing (hot path) =====

    /// <summary>
    /// Submit the engine's processed state to the first attached controller.
    /// Non-blocking; re-entrant calls (a backend that echoes state back into
    /// routing) are refused and counted as feedback-loop guard trips.
    /// </summary>
    public void RouteState(ControllerState state)
    {
        if (!RoutingEnabled) return;

        // Feedback-loop guard: only one routing call may be in flight.
        if (Interlocked.Increment(ref _routeDepth) != 1)
        {
            Interlocked.Decrement(ref _routeDepth);
            lock (_gate) FeedbackGuardTrips++;
            return;
        }

        try
        {
            SlotState? target;
            lock (_gate)
            {
                target = null;
                for (int i = 0; i < MaxSlots; i++)
                {
                    if (_slots[i] is { } occupied) { target = occupied; break; }
                }
                if (target is null) return;
                TotalRoutedStates++;
            }

            target.Controller.SubmitState(state);
        }
        finally
        {
            Interlocked.Decrement(ref _routeDepth);
        }
    }

    // ===== Duplicate-input prevention =====

    /// <summary>True when this device id is one of OUR virtual output devices —
    /// it must never be opened as an input source (that would close the loop).</summary>
    public bool IsOutputDevice(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId)) return false;
        lock (_gate)
        {
            if (_outputDeviceIds.Contains(deviceId)) { DuplicateInputBlocks++; return true; }
        }
        // Belt and braces: the id scheme itself is output-only.
        if (deviceId.StartsWith("virtual:", StringComparison.OrdinalIgnoreCase))
        {
            lock (_gate) DuplicateInputBlocks++;
            return true;
        }
        return false;
    }

    // ===== Crash recovery =====

    /// <summary>
    /// Restore slots persisted by a previous run. Devices died with the old
    /// process, so entries are recreated when the backend is usable and dropped
    /// (file rewritten) when it is not — never trusted blindly.
    /// </summary>
    public async Task RecoverAsync(CancellationToken ct = default)
    {
        var entries = await LoadStateAsync(ct).ConfigureAwait(false);
        if (entries.Count == 0) return;

        IVirtualControllerBackend backend;
        lock (_gate) backend = _backend;

        bool usable;
        try
        {
            await InitializeAsync(ct).ConfigureAwait(false);
            var status = await backend.GetStatusAsync(ct).ConfigureAwait(false);
            usable = status.Status is BackendStatus.Ready or BackendStatus.Running;
        }
        catch (BackendException)
        {
            usable = false; // unconfigured backend → stale entries are dropped
        }

        if (usable)
        {
            foreach (var entry in entries)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    await AttachAsync(new VirtualControllerConfiguration
                    {
                        OutputType = entry.OutputType,
                        SourceDeviceId = entry.SourceDeviceId,
                        SlotIndex = entry.Slot,
                    }, ct).ConfigureAwait(false);
                }
                catch (PicxyException)
                {
                    // Slot conflict or backend refusal: skip this entry; the
                    // rewritten file reflects reality below.
                }
            }
        }

        // Persist the true post-recovery state (empty when nothing recovered).
        await PersistStateAsync(ct).ConfigureAwait(false);
    }

    // ===== Emergency release =====

    /// <summary>
    /// Emergency release: detach every virtual controller, clear recovery state
    /// and notify. Used by the UI panic button; also a no-op-safe path when
    /// nothing is attached.
    /// </summary>
    public async Task EmergencyStopAsync(CancellationToken ct = default)
    {
        await DetachAllAsync(ct).ConfigureAwait(false);

        try
        {
            if (File.Exists(_statePath)) File.Delete(_statePath);
        }
        catch (IOException) { /* best effort — state was rewritten empty anyway */ }

        EmergencyStopped?.Invoke(this, "emergency-release");
    }

    public async ValueTask DisposeAsync() => await DetachAllAsync().ConfigureAwait(false);

    // ===== State persistence =====

    private async Task PersistStateAsync(CancellationToken ct)
    {
        List<PersistedSlot> entries;
        lock (_gate)
        {
            entries = [];
            for (int i = 0; i < MaxSlots; i++)
            {
                if (_slots[i] is { } state)
                    entries.Add(new PersistedSlot
                    {
                        Slot = i,
                        OutputType = state.Config.OutputType,
                        SourceDeviceId = state.Config.SourceDeviceId,
                    });
            }
        }

        var dir = Path.GetDirectoryName(_statePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var tmp = _statePath + ".tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(entries, JsonOpts), ct)
            .ConfigureAwait(false);
        File.Move(tmp, _statePath, overwrite: true);
    }

    private async Task<List<PersistedSlot>> LoadStateAsync(CancellationToken ct)
    {
        if (!File.Exists(_statePath)) return [];
        try
        {
            var json = await File.ReadAllTextAsync(_statePath, ct).ConfigureAwait(false);
            return JsonSerializer.Deserialize<List<PersistedSlot>>(json, JsonOpts) ?? [];
        }
        catch (JsonException)
        {
            return []; // corrupt → treat as no recovery state
        }
    }
}
