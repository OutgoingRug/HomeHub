using HomeHub.Data;
using HomeHub.Models;
using HomeHub.Models.Devices;
using HomeHub.Models.Metrics;
using HomeHub.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HomeHub.Services;

/// <summary>
/// Práce se zařízeními pro webové rozhraní: výpisy, detail, vytváření, úpravy, agenti.
/// </summary>
public class DeviceService
{
    private static readonly string[] SnapshotKeys =
    {
        MetricKeys.CpuUsage, MetricKeys.MemoryUsed, MetricKeys.MemoryTotal,
        MetricKeys.DiskUsed, MetricKeys.DiskTotal, MetricKeys.SystemUptime,
        MetricKeys.GpuUsage, MetricKeys.GpuMemoryUsed, MetricKeys.GpuMemoryTotal
    };

    private readonly HomeHubDbContext _db;
    private readonly DeviceStatusService _status;
    private readonly IOptionsMonitor<DeviceMonitoringOptions> _optionsMonitor;

    /// <summary>Aktuální nastavení – změny ze stránky Nastavení se projeví hned.</summary>
    private DeviceMonitoringOptions _options => _optionsMonitor.CurrentValue;

    public DeviceService(HomeHubDbContext db, DeviceStatusService status, IOptionsMonitor<DeviceMonitoringOptions> options)
    {
        _db = db;
        _status = status;
        _optionsMonitor = options;
    }

    // ---------------------------------------------------------------- čtení

    public async Task<List<DeviceSummary>> GetSummariesAsync(bool includeDisabled, CancellationToken ct = default)
    {
        var query = _db.Devices.AsNoTracking().Include(d => d.Agent).AsQueryable();
        if (!includeDisabled)
        {
            query = query.Where(d => d.IsEnabled);
        }
        var devices = await query.ToListAsync(ct);

        var snapshots = await LoadSnapshotsAsync(devices.Select(d => d.Agent).OfType<Agent>().ToList(), ct);

        return devices
            .Select(d => new DeviceSummary(
                d, d.Agent, _status.GetStatus(d, d.Agent),
                d.Agent != null && snapshots.TryGetValue(d.Agent.Id, out var s) ? s : null))
            .OrderBy(s => s.Status)
            .ThenBy(s => s.Device.Name)
            .ToList();
    }

    public async Task<DeviceDetailsViewModel?> GetDetailsAsync(int id, string? newApiKey, CancellationToken ct = default)
    {
        var device = await _db.Devices.AsNoTracking()
            .Include(d => d.Agent)
            .FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device is null) return null;

        var agent = device.Agent;
        DeviceSnapshot? snapshot = null;
        IReadOnlyList<UsagePoint> history = Array.Empty<UsagePoint>();

        if (agent is not null)
        {
            var snapshots = await LoadSnapshotsAsync(new List<Agent> { agent }, ct);
            snapshots.TryGetValue(agent.Id, out snapshot);
            history = await LoadUsageHistoryAsync(agent, ct);
        }

        var components = await _db.DeviceComponents.AsNoTracking()
            .Where(c => c.DeviceId == id)
            .OrderBy(c => c.ComponentType).ThenBy(c => c.Name)
            .ToListAsync(ct);

        var componentValues = agent is null
            ? new Dictionary<long, string>()
            : await LoadComponentValuesAsync(agent, ct);

        return new DeviceDetailsViewModel
        {
            Summary = new DeviceSummary(device, agent, _status.GetStatus(device, agent), snapshot),
            UsageHistory = history,
            Components = BuildComponentTree(components),
            ComponentValues = componentValues,
            HeartbeatIntervalSeconds = _options.HeartbeatIntervalSeconds,
            NewApiKey = newApiKey
        };
    }

    public Task<Device?> GetDeviceAsync(int id, CancellationToken ct = default) =>
        _db.Devices.AsNoTracking().Include(d => d.Agent).FirstOrDefaultAsync(d => d.Id == id, ct);

    /// <summary>Zařízení se stejným hostname – při schvalování registrace se nabídne připojení k nim.</summary>
    public async Task<List<Device>> FindByHostnamesAsync(IEnumerable<string> hostnames, CancellationToken ct = default)
    {
        // Porovnává se jen první část („ondras-mbp.local“ = „Ondras-MBP“), bez ohledu na velikost písmen.
        var shortNames = hostnames.Select(h => h.Split('.')[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (shortNames.Count == 0) return new List<Device>();

        // Zařízení je doma pár – porovnat v paměti je jednodušší a spolehlivější než skládat SQL.
        var withHostname = await _db.Devices.AsNoTracking()
            .Where(d => d.Hostname != null)
            .ToListAsync(ct);
        return withHostname
            .Where(d => shortNames.Contains(d.Hostname!.Split('.')[0], StringComparer.OrdinalIgnoreCase))
            .ToList();
    }

    public Task<bool> MacAddressExistsAsync(string mac, int? exceptDeviceId, CancellationToken ct = default) =>
        _db.Devices.AnyAsync(d => d.MacAddress == mac && d.Id != exceptDeviceId, ct);

    // ---------------------------------------------------------------- zápis

    /// <summary>
    /// Vytvoří zařízení. U počítačů a serverů rovnou vytvoří i agenta a vrátí jeho nový API klíč.
    /// </summary>
    public async Task<(Device Device, string? ApiKey)> CreateAsync(DeviceFormViewModel form, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var device = new Device { CreatedAtUtc = now, UpdatedAtUtc = now, IsEnabled = true };
        Apply(device, form);
        _db.Devices.Add(device);

        string? apiKey = null;
        if (device.DeviceType is DeviceType.Computer or DeviceType.Server)
        {
            apiKey = ApiKeyGenerator.Generate();
            device.Agent = NewAgent(apiKey, now);
        }

        await _db.SaveChangesAsync(ct);
        return (device, apiKey);
    }

    public async Task<bool> UpdateAsync(int id, DeviceFormViewModel form, CancellationToken ct = default)
    {
        var device = await _db.Devices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device is null) return false;

        Apply(device, form);
        device.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> SetEnabledAsync(int id, bool enabled, CancellationToken ct = default)
    {
        var device = await _db.Devices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device is null) return false;

        device.IsEnabled = enabled;
        device.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>
    /// Vytvoří agenta (pokud ještě není) nebo mu vygeneruje nový API klíč.
    /// Vrací nový klíč v čitelné podobě, nebo null, když zařízení neexistuje.
    /// </summary>
    public async Task<string?> GenerateAgentKeyAsync(int deviceId, CancellationToken ct = default)
    {
        var device = await _db.Devices.Include(d => d.Agent).FirstOrDefaultAsync(d => d.Id == deviceId, ct);
        if (device is null) return null;

        var apiKey = ApiKeyGenerator.Generate();
        if (device.Agent is null)
        {
            device.Agent = NewAgent(apiKey, DateTime.UtcNow);
        }
        else
        {
            device.Agent.ApiKeyHash = ApiKeyGenerator.Hash(apiKey);
        }

        await _db.SaveChangesAsync(ct);
        return apiKey;
    }

    /// <summary>
    /// Trvale smaže zařízení i se vší historií. Běžně se používá deaktivace (IsEnabled).
    /// Mazání probíhá postupně v transakci, aby nezáleželo na kaskádových pravidlech.
    /// </summary>
    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!await _db.Devices.AnyAsync(d => d.Id == id, ct)) return false;

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        await _db.DeviceMetricSamples
            .Where(s => s.Component.DeviceId == id || (s.Agent != null && s.Agent.DeviceId == id))
            .ExecuteDeleteAsync(ct);

        await _db.DeviceComponents
            .Where(c => c.DeviceId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ParentComponentId, (long?)null), ct);
        await _db.DeviceComponents.Where(c => c.DeviceId == id).ExecuteDeleteAsync(ct);

        await _db.DeviceChecks.Where(c => c.DeviceId == id).ExecuteDeleteAsync(ct);
        await _db.ServiceChecks.Where(c => c.Service.DeviceId == id).ExecuteDeleteAsync(ct);
        await _db.Services.Where(s => s.DeviceId == id).ExecuteDeleteAsync(ct);

        // Měření z jiných zařízení, která odkazují na tiskové úlohy této tiskárny, jen odpojíme.
        await _db.DeviceMetricSamples
            .Where(s => s.PrintJob != null && s.PrintJob.Printer.DeviceId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PrintJobId, (long?)null), ct);
        await _db.PrintJobs.Where(j => j.Printer.DeviceId == id).ExecuteDeleteAsync(ct);
        await _db.Printers.Where(p => p.DeviceId == id).ExecuteDeleteAsync(ct);

        await _db.Agents.Where(a => a.DeviceId == id).ExecuteDeleteAsync(ct);
        await _db.Devices.Where(d => d.Id == id).ExecuteDeleteAsync(ct);

        await tx.CommitAsync(ct);
        return true;
    }

    // ---------------------------------------------------------------- pomocné

    private static Agent NewAgent(string apiKey, DateTime now) => new()
    {
        AgentIdentifier = Guid.NewGuid(),
        ApiKeyHash = ApiKeyGenerator.Hash(apiKey),
        RegisteredAtUtc = now,
        IsEnabled = true
    };

    private static void Apply(Device device, DeviceFormViewModel form)
    {
        device.Name = form.Name.Trim();
        device.DeviceType = form.DeviceType;
        device.Hostname = Normalize(form.Hostname);
        device.IpAddress = Normalize(form.IpAddress);
        device.MacAddress = form.NormalizedMac;
        device.Location = Normalize(form.Location);
        device.Description = Normalize(form.Description);
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Načte hodnoty z posledního heartbeatu každého agenta.
    /// Heartbeat ukládá všechny hodnoty se stejným RecordedAtUtc = Agents.LastHeartbeatAtUtc,
    /// takže stačí hledat podle (AgentId, RecordedAtUtc) – na to je index.
    /// </summary>
    private async Task<Dictionary<int, DeviceSnapshot>> LoadSnapshotsAsync(List<Agent> agents, CancellationToken ct)
    {
        var withHeartbeat = agents.Where(a => a.LastHeartbeatAtUtc != null).ToList();
        if (withHeartbeat.Count == 0) return new Dictionary<int, DeviceSnapshot>();

        var agentIds = withHeartbeat.Select(a => a.Id).ToList();
        var times = withHeartbeat.Select(a => a.LastHeartbeatAtUtc!.Value).Distinct().ToList();

        var rows = await _db.DeviceMetricSamples.AsNoTracking()
            .Where(s => s.AgentId != null && agentIds.Contains(s.AgentId.Value)
                        && times.Contains(s.RecordedAtUtc)
                        && SnapshotKeys.Contains(s.MetricDefinition.Key))
            .Select(s => new SampleRow(
                s.AgentId!.Value, s.RecordedAtUtc, s.MetricDefinition.Key,
                s.Component.ComponentType, s.NumericValue, s.ComponentId))
            .ToListAsync(ct);

        var lastTimes = withHeartbeat.ToDictionary(a => a.Id, a => a.LastHeartbeatAtUtc!.Value);
        return rows
            .Where(r => lastTimes[r.AgentId] == r.RecordedAtUtc)
            .GroupBy(r => r.AgentId)
            .ToDictionary(g => g.Key, g => BuildSnapshot(g.ToList()));
    }

    private record SampleRow(int AgentId, DateTime RecordedAtUtc, string Key, ComponentType ComponentType, decimal? Value,
        long ComponentId);

    private static DeviceSnapshot BuildSnapshot(List<SampleRow> rows)
    {
        // Hodnota z komponenty System má přednost; jinak průměr (CPU) nebo součet (paměť, disky).
        decimal? FromSystemOr(string key, Func<IEnumerable<decimal>, decimal> combine)
        {
            var values = rows.Where(r => r.Key == key && r.Value.HasValue).ToList();
            if (values.Count == 0) return null;
            var system = values.FirstOrDefault(r => r.ComponentType == ComponentType.System);
            return system?.Value ?? combine(values.Select(v => v.Value!.Value));
        }

        decimal? Sum(string key)
        {
            var values = rows.Where(r => r.Key == key && r.Value.HasValue).Select(r => r.Value!.Value).ToList();
            return values.Count == 0 ? null : values.Sum();
        }

        // Disky: buď celkový součet na System, nebo součet jednotlivých disků (ne obojí).
        decimal? Disk(string key)
        {
            var nonSystem = rows.Where(r => r.Key == key && r.Value.HasValue && r.ComponentType != ComponentType.System).ToList();
            return nonSystem.Count > 0 ? nonSystem.Sum(r => r.Value!.Value) : Sum(key);
        }

        // Grafika: když jich je víc (integrovaná + dedikovaná), ta nejvytíženější.
        // Vytížení hlásí jen NVIDIA (nvidia-smi), VRAM se bere ze stejné karty.
        var gpu = rows
            .Where(r => r.Key == MetricKeys.GpuUsage && r.Value.HasValue)
            .OrderByDescending(r => r.Value)
            .FirstOrDefault();
        decimal? GpuValue(string key) => gpu is null
            ? null
            : rows.FirstOrDefault(r => r.ComponentId == gpu.ComponentId && r.Key == key)?.Value;

        return new DeviceSnapshot
        {
            GpuUsagePercent = (double?)gpu?.Value,
            GpuMemoryUsedBytes = (long?)GpuValue(MetricKeys.GpuMemoryUsed),
            GpuMemoryTotalBytes = (long?)GpuValue(MetricKeys.GpuMemoryTotal),
            CpuUsagePercent = (double?)FromSystemOr(MetricKeys.CpuUsage, v => v.Average()),
            MemoryUsedBytes = (long?)FromSystemOr(MetricKeys.MemoryUsed, v => v.Sum()),
            MemoryTotalBytes = (long?)FromSystemOr(MetricKeys.MemoryTotal, v => v.Sum()),
            DiskUsedBytes = (long?)Disk(MetricKeys.DiskUsed),
            DiskTotalBytes = (long?)Disk(MetricKeys.DiskTotal),
            UptimeSeconds = (long?)FromSystemOr(MetricKeys.SystemUptime, v => v.Max())
        };
    }

    /// <summary>
    /// Poslední hodnoty každé komponenty (z posledního heartbeatu) jako krátký text podle typu:
    /// disk → „44 % zaplněno (…)“, CPU / GPU → „52 °C“, síťovka → „↓ 1,2 MB/s · ↑ 80 KB/s“.
    /// </summary>
    private async Task<Dictionary<long, string>> LoadComponentValuesAsync(Agent agent, CancellationToken ct)
    {
        if (agent.LastHeartbeatAtUtc is not { } last) return new Dictionary<long, string>();

        var samples = await _db.DeviceMetricSamples.AsNoTracking()
            .Where(s => s.AgentId == agent.Id && s.RecordedAtUtc == last)
            .Select(s => new ComponentSample(s.ComponentId, s.Component.ComponentType, s.MetricDefinition.Key, s.NumericValue))
            .ToListAsync(ct);

        return samples
            .GroupBy(s => s.ComponentId)
            .ToDictionary(g => g.Key, g => ComponentValueFormatter.Format(g.First().ComponentType, g));
    }

    /// <summary>Historie CPU a RAM za posledních 30 minut (max. 120 bodů).</summary>
    private async Task<IReadOnlyList<UsagePoint>> LoadUsageHistoryAsync(Agent agent, CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddMinutes(-30);
        var keys = new[] { MetricKeys.CpuUsage, MetricKeys.MemoryUsed, MetricKeys.MemoryTotal };

        var rows = await _db.DeviceMetricSamples.AsNoTracking()
            .Where(s => s.AgentId == agent.Id && s.RecordedAtUtc >= since && keys.Contains(s.MetricDefinition.Key))
            .Select(s => new SampleRow(agent.Id, s.RecordedAtUtc, s.MetricDefinition.Key, s.Component.ComponentType,
                s.NumericValue, s.ComponentId))
            .ToListAsync(ct);

        return rows
            .GroupBy(r => r.RecordedAtUtc)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var snap = BuildSnapshot(g.ToList());
                return new UsagePoint(g.Key, snap.CpuUsagePercent, snap.MemoryUsagePercent);
            })
            .TakeLast(120)
            .ToList();
    }

    /// <summary>Seřadí komponenty do stromu (rodič, pod ním děti).</summary>
    private static IReadOnlyList<ComponentRow> BuildComponentTree(List<DeviceComponent> components)
    {
        var byParent = components.ToLookup(c => c.ParentComponentId);
        var ids = components.Select(c => c.Id).ToHashSet();
        var result = new List<ComponentRow>();
        var visited = new HashSet<long>();

        void Walk(long? parentId, int depth)
        {
            foreach (var c in byParent[parentId])
            {
                if (!visited.Add(c.Id)) continue;
                result.Add(new ComponentRow(c, depth));
                Walk(c.Id, depth + 1);
            }
        }

        // Kořeny = bez rodiče nebo s rodičem, který mezi komponentami není.
        foreach (var root in components.Where(c => c.ParentComponentId is null || !ids.Contains(c.ParentComponentId.Value)))
        {
            if (!visited.Add(root.Id)) continue;
            result.Add(new ComponentRow(root, 0));
            Walk(root.Id, 1);
        }
        return result;
    }
}
