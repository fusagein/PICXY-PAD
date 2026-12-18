namespace PICXY.Pad.Devices;

using System.Text.Json;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>
/// Central device registry: merges all providers, overlays persisted metadata
/// (alias / priority / slot), aggregates attach/detach events, and opens
/// input sources through the owning provider.
/// </summary>
public sealed class DeviceManager : IDeviceManager
{
    private sealed class DeviceMeta
    {
        public string DeviceId { get; set; } = "";
        public string? Alias { get; set; }
        public int Priority { get; set; }
        public int Slot { get; set; } = -1;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly List<IDeviceProvider> _providers;
    private readonly string _storageFile;
    private readonly Dictionary<string, ControllerDeviceInfo> _devices = [];
    private readonly Dictionary<string, IDeviceProvider> _owners = [];
    private readonly Dictionary<string, DeviceMeta> _metas = [];
    private readonly object _gate = new();

    public event EventHandler<DevicesChangedEventArgs>? DeviceChanged;

    public DeviceManager(string storageDirectory, IEnumerable<IDeviceProvider> providers)
    {
        _providers = providers.ToList();
        Directory.CreateDirectory(storageDirectory);
        _storageFile = Path.Combine(storageDirectory, "devices.json");
        LoadMetas();

        foreach (var provider in _providers)
            provider.DevicesChanged += OnProviderDeviceChanged;
    }

    public IReadOnlyList<ControllerDeviceInfo> Devices
    {
        get
        {
            lock (_gate)
                return _devices.Values
                    .OrderByDescending(d => GetMeta(d.DeviceId).Priority)
                    .ThenBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
        }
    }

    public ControllerDeviceInfo? GetDevice(string deviceId)
    {
        lock (_gate) return _devices.GetValueOrDefault(deviceId);
    }

    private void OnProviderDeviceChanged(object? sender, DevicesChangedEventArgs e)
    {
        lock (_gate)
        {
            if (e.Kind == DeviceChangeKind.Attached)
            {
                _devices[e.Device.DeviceId] = ApplyMeta(e.Device);
                _owners[e.Device.DeviceId] = (IDeviceProvider)sender!;
            }
            else
            {
                _devices.Remove(e.Device.DeviceId);
                _owners.Remove(e.Device.DeviceId);
            }
        }
        DeviceChanged?.Invoke(this, e);
    }

    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        foreach (var provider in _providers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<ControllerDeviceInfo> found;
            try { found = provider.Enumerate(); }
            catch { continue; } // one broken provider must not break the refresh

            lock (_gate)
            {
                foreach (var info in found)
                {
                    _devices[info.DeviceId] = ApplyMeta(info);
                    _owners[info.DeviceId] = provider;
                }
            }
        }

        // Notify listeners that the list may have changed (UI refresh).
        var first = Devices.FirstOrDefault();
        if (first is not null)
            DeviceChanged?.Invoke(this, new DevicesChangedEventArgs
            {
                Device = first,
                Kind = DeviceChangeKind.Attached,
            });
        return Task.CompletedTask;
    }

    public IControllerInputSource? Open(string deviceId)
    {
        IDeviceProvider? provider;
        lock (_gate) _owners.TryGetValue(deviceId, out provider);
        return provider?.Open(deviceId);
    }

    public void SetAlias(string deviceId, string? alias)
    {
        lock (_gate)
        {
            var meta = GetMeta(deviceId);
            meta.Alias = string.IsNullOrWhiteSpace(alias) ? null : alias.Trim();
            PersistMetas();

            if (_devices.TryGetValue(deviceId, out var info))
                _devices[deviceId] = info with { UserAlias = meta.Alias };
        }
        RaiseMetaChanged(deviceId);
    }

    public void SetPriority(string deviceId, int priority)
    {
        lock (_gate)
        {
            GetMeta(deviceId).Priority = priority;
            PersistMetas();
        }
        RaiseMetaChanged(deviceId);
    }

    public void SetSlot(string deviceId, int slot)
    {
        lock (_gate)
        {
            GetMeta(deviceId).Slot = slot;
            PersistMetas();
        }
        RaiseMetaChanged(deviceId);
    }

    private void RaiseMetaChanged(string deviceId)
    {
        ControllerDeviceInfo? info = GetDevice(deviceId);
        if (info is null) return;
        DeviceChanged?.Invoke(this, new DevicesChangedEventArgs
        {
            Device = info,
            Kind = DeviceChangeKind.Attached, // metadata refresh
        });
    }

    private DeviceMeta GetMeta(string deviceId)
    {
        if (!_metas.TryGetValue(deviceId, out var meta))
        {
            meta = new DeviceMeta { DeviceId = deviceId };
            _metas[deviceId] = meta;
        }
        return meta;
    }

    private ControllerDeviceInfo ApplyMeta(ControllerDeviceInfo info)
    {
        var meta = GetMeta(info.DeviceId);
        return meta.Alias is null ? info : info with { UserAlias = meta.Alias };
    }

    private void LoadMetas()
    {
        try
        {
            if (!File.Exists(_storageFile)) return;
            var metas = JsonSerializer.Deserialize<List<DeviceMeta>>(
                File.ReadAllText(_storageFile), JsonOptions);
            if (metas is null) return;
            foreach (var meta in metas)
                _metas[meta.DeviceId] = meta;
        }
        catch (Exception)
        {
            // Corrupt metadata file: start fresh rather than crash (no user input lost
            // except cosmetic aliases — logged via diagnostics in Phase 6).
        }
    }

    private void PersistMetas()
    {
        try
        {
            var tmp = _storageFile + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_metas.Values.ToList(), JsonOptions));
            File.Move(tmp, _storageFile, overwrite: true);
        }
        catch (Exception)
        {
            // Persistence failure must never break device handling.
        }
    }

    public void Dispose()
    {
        foreach (var provider in _providers)
        {
            provider.DevicesChanged -= OnProviderDeviceChanged;
            provider.Dispose();
        }
        lock (_gate)
        {
            _devices.Clear();
            _owners.Clear();
        }
    }
}
