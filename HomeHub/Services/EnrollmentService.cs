using System.Collections.Concurrent;
using HomeHub.Models;
using HomeHub.Models.Devices;
using Microsoft.Extensions.Options;

namespace HomeHub.Services;

/// <summary>Registrace čekající na schválení (zobrazuje se na stránce Zařízení).</summary>
public record PendingEnrollment(
    Guid Id,
    string Hostname,
    string? OperatingSystem,
    string? Architecture,
    string? Version,
    string? IpAddress,
    DateTime FirstSeenUtc,
    DateTime LastSeenUtc);

/// <summary>
/// Automatická registrace nových agentů.
/// Agent bez API klíče se každých pár sekund hlásí na <c>POST /api/agent/enroll</c>
/// se svým náhodným ID. Uživatel registraci v HomeHubu schválí → vytvoří se zařízení
/// a agent si při dalším dotazu vyzvedne svůj API klíč (jen jednou).
///
/// Čekající registrace jsou jen v paměti – po restartu serveru se agent prostě přihlásí znovu,
/// proto není potřeba nová tabulka ani migrace.
/// </summary>
public class EnrollmentService
{
    private const int MaxPending = 20;

    private readonly ConcurrentDictionary<Guid, Entry> _entries = new();
    private readonly TimeProvider _time;
    private readonly IOptionsMonitor<DeviceMonitoringOptions> _optionsMonitor;

    /// <summary>Aktuální nastavení – změny ze stránky Nastavení se projeví hned.</summary>
    private DeviceMonitoringOptions _options => _optionsMonitor.CurrentValue;

    public EnrollmentService(TimeProvider time, IOptionsMonitor<DeviceMonitoringOptions> options)
    {
        _time = time;
        _optionsMonitor = options;
    }

    /// <summary>Agent se ohlásil. Vrátí aktuální stav jeho registrace.</summary>
    public AgentEnrollResponse Touch(AgentEnrollRequest request, string? remoteIp)
    {
        RemoveExpired();
        var now = _time.GetUtcNow().UtcDateTime;

        if (_entries.TryGetValue(request.EnrollmentId, out var existing))
        {
            lock (existing)
            {
                switch (existing.State)
                {
                    case EnrollmentState.Approved:
                        // Klíč se vydá jen jednou.
                        _entries.TryRemove(request.EnrollmentId, out _);
                        return new AgentEnrollResponse(AgentEnrollResponse.StatusApproved,
                            existing.DeviceId, existing.DeviceName, existing.ApiKey);
                    case EnrollmentState.Rejected:
                        return new AgentEnrollResponse(AgentEnrollResponse.StatusRejected);
                    default:
                        existing.Info = Describe(request, remoteIp, existing.Info.FirstSeenUtc, now);
                        return new AgentEnrollResponse(AgentEnrollResponse.StatusPending);
                }
            }
        }

        if (_entries.Count(e => e.Value.State == EnrollmentState.Pending) >= MaxPending)
        {
            return new AgentEnrollResponse(AgentEnrollResponse.StatusBusy);
        }

        _entries[request.EnrollmentId] = new Entry { Info = Describe(request, remoteIp, now, now) };
        return new AgentEnrollResponse(AgentEnrollResponse.StatusPending);
    }

    /// <summary>Registrace, které čekají na schválení, od nejstarší.</summary>
    public IReadOnlyList<PendingEnrollment> GetPending()
    {
        RemoveExpired();
        return _entries.Values
            .Where(e => e.State == EnrollmentState.Pending)
            .Select(e => e.Info)
            .OrderBy(e => e.FirstSeenUtc)
            .ToList();
    }

    public PendingEnrollment? FindPending(Guid id) =>
        _entries.TryGetValue(id, out var e) && e.State == EnrollmentState.Pending ? e.Info : null;

    /// <summary>Zařízení bylo vytvořeno – agent si při dalším dotazu vyzvedne klíč.</summary>
    public bool Approve(Guid id, int deviceId, string deviceName, string apiKey)
    {
        if (!_entries.TryGetValue(id, out var entry)) return false;
        lock (entry)
        {
            if (entry.State != EnrollmentState.Pending) return false;
            entry.State = EnrollmentState.Approved;
            entry.DeviceId = deviceId;
            entry.DeviceName = deviceName;
            entry.ApiKey = apiKey;
            entry.DecidedAtUtc = _time.GetUtcNow().UtcDateTime;
            return true;
        }
    }

    public bool Reject(Guid id)
    {
        if (!_entries.TryGetValue(id, out var entry)) return false;
        lock (entry)
        {
            if (entry.State != EnrollmentState.Pending) return false;
            entry.State = EnrollmentState.Rejected;
            entry.DecidedAtUtc = _time.GetUtcNow().UtcDateTime;
            return true;
        }
    }

    /// <summary>
    /// Čekající registrace zmizí, když se agent dlouho neozval (vypnul ho někdo).
    /// Schválené / odmítnuté se drží, dokud si agent nevyzvedne výsledek (max. pár minut).
    /// </summary>
    private void RemoveExpired()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var pendingTimeout = TimeSpan.FromSeconds(Math.Max(15, _options.EnrollmentPendingTimeoutSeconds));
        var decidedTimeout = TimeSpan.FromMinutes(10);

        foreach (var (id, entry) in _entries)
        {
            var expired = entry.State == EnrollmentState.Pending
                ? now - entry.Info.LastSeenUtc > pendingTimeout
                : now - entry.DecidedAtUtc > decidedTimeout;
            if (expired) _entries.TryRemove(id, out _);
        }
    }

    private static PendingEnrollment Describe(AgentEnrollRequest r, string? remoteIp, DateTime firstSeen, DateTime now) => new(
        r.EnrollmentId,
        Truncate(r.Hostname.Trim(), 255),
        Clean(r.OperatingSystem, 100),
        Clean(r.Architecture, 50),
        Clean(r.Version, 50),
        Clean(remoteIp, 45),
        firstSeen,
        now);

    private static string? Clean(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : Truncate(value.Trim(), max);

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private enum EnrollmentState { Pending, Approved, Rejected }

    private sealed class Entry
    {
        public PendingEnrollment Info { get; set; } = null!;
        public EnrollmentState State { get; set; } = EnrollmentState.Pending;
        public int? DeviceId { get; set; }
        public string? DeviceName { get; set; }
        public string? ApiKey { get; set; }
        public DateTime DecidedAtUtc { get; set; }
    }
}
