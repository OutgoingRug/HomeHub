using HomeHub.Services;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.RegularExpressions;
using HomeHub.Models.Devices;

namespace HomeHub.ViewModels;

/// <summary>Poslední známé hodnoty zařízení (z posledního heartbeatu agenta).</summary>
public class DeviceSnapshot
{
    public double? CpuUsagePercent { get; init; }
    public long? MemoryUsedBytes { get; init; }
    public long? MemoryTotalBytes { get; init; }
    public long? DiskUsedBytes { get; init; }
    public long? DiskTotalBytes { get; init; }
    public long? UptimeSeconds { get; init; }

    /// <summary>Vytížení grafiky (jen NVIDIA přes nvidia-smi). Při více kartách ta nejvytíženější.</summary>
    public double? GpuUsagePercent { get; init; }
    public long? GpuMemoryUsedBytes { get; init; }
    public long? GpuMemoryTotalBytes { get; init; }

    public double? MemoryUsagePercent => Percent(MemoryUsedBytes, MemoryTotalBytes);
    public double? DiskUsagePercent => Percent(DiskUsedBytes, DiskTotalBytes);

    public bool HasAnyValue => CpuUsagePercent.HasValue || MemoryUsagePercent.HasValue || DiskUsagePercent.HasValue
                               || GpuUsagePercent.HasValue;

    private static double? Percent(long? used, long? total) =>
        used.HasValue && total is > 0 ? Math.Round(used.Value * 100.0 / total.Value, 1) : null;
}

/// <summary>Zařízení + agent + stav + poslední hodnoty – pro seznamy a karty.</summary>
public record DeviceSummary(Device Device, Agent? Agent, DeviceStatus Status, DeviceSnapshot? Snapshot);

public class DashboardViewModel
{
    public IReadOnlyList<DeviceSummary> Devices { get; init; } = Array.Empty<DeviceSummary>();

    public int TotalCount => Devices.Count;
    public int OnlineCount => Devices.Count(d => d.Status == DeviceStatus.Online);
    public int ProblemCount => Devices.Count(d => d.Status is DeviceStatus.Stale or DeviceStatus.Offline);

    public double? AverageCpu
    {
        get
        {
            var values = Devices
                .Where(d => d.Status == DeviceStatus.Online && d.Snapshot?.CpuUsagePercent != null)
                .Select(d => d.Snapshot!.CpuUsagePercent!.Value)
                .ToList();
            return values.Count == 0 ? null : Math.Round(values.Average(), 1);
        }
    }
}

public class DeviceIndexViewModel
{
    public IReadOnlyList<DeviceSummary> Devices { get; init; } = Array.Empty<DeviceSummary>();
    public string? Search { get; init; }
    public DeviceStatus? StatusFilter { get; init; }
    public DeviceType? TypeFilter { get; init; }
    public bool ShowDisabled { get; init; }

    /// <summary>Nové počítače, které se samy zaregistrovaly a čekají na schválení.</summary>
    public IReadOnlyList<PendingEnrollment> PendingEnrollments { get; init; } = Array.Empty<PendingEnrollment>();

    /// <summary>Existující zařízení se stejným hostname jako čekající registrace (Id registrace → zařízení).</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<Device>> EnrollmentMatches { get; init; } =
        new Dictionary<Guid, IReadOnlyList<Device>>();
}

/// <summary>Bod grafu historie vytížení.</summary>
public record UsagePoint(DateTime TimestampUtc, double? CpuPercent, double? MemoryPercent);

/// <summary>Komponenta pro výpis stromu (Depth = úroveň zanoření).</summary>
public record ComponentRow(DeviceComponent Component, int Depth);

public class DeviceDetailsViewModel
{
    public required DeviceSummary Summary { get; init; }
    public Device Device => Summary.Device;
    public Agent? Agent => Summary.Agent;
    public DeviceStatus Status => Summary.Status;
    public DeviceSnapshot? Snapshot => Summary.Snapshot;

    public IReadOnlyList<UsagePoint> UsageHistory { get; init; } = Array.Empty<UsagePoint>();
    public IReadOnlyList<ComponentRow> Components { get; init; } = Array.Empty<ComponentRow>();

    /// <summary>Poslední hodnoty komponent (Id komponenty → text), viz ComponentValueFormatter.</summary>
    public IReadOnlyDictionary<long, string> ComponentValues { get; init; } = new Dictionary<long, string>();

    public int HeartbeatIntervalSeconds { get; init; }

    /// <summary>Nově vygenerovaný API klíč – zobrazí se jen jednou.</summary>
    public string? NewApiKey { get; init; }
}

/// <summary>Formulář pro přidání / úpravu zařízení.</summary>
public partial class DeviceFormViewModel : IValidatableObject
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Zadej název zařízení.")]
    [StringLength(100, ErrorMessage = "Název může mít nejvýš 100 znaků.")]
    [Display(Name = "Název")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Typ zařízení")]
    public DeviceType DeviceType { get; set; } = DeviceType.Computer;

    [StringLength(255)]
    [Display(Name = "Hostname", Prompt = "např. DESKTOP-ONDRA")]
    public string? Hostname { get; set; }

    [StringLength(45)]
    [Display(Name = "IP adresa", Prompt = "např. 192.168.1.20")]
    public string? IpAddress { get; set; }

    [StringLength(17)]
    [Display(Name = "MAC adresa", Prompt = "např. AA:BB:CC:DD:EE:FF")]
    public string? MacAddress { get; set; }

    [StringLength(100)]
    [Display(Name = "Umístění", Prompt = "např. Pracovna")]
    public string? Location { get; set; }

    [StringLength(500)]
    [Display(Name = "Poznámka")]
    public string? Description { get; set; }

    [GeneratedRegex(@"^([0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}$")]
    private static partial Regex MacRegex();

    /// <summary>MAC ve tvaru AA:BB:CC:DD:EE:FF, nebo null.</summary>
    public string? NormalizedMac =>
        string.IsNullOrWhiteSpace(MacAddress) ? null : MacAddress.Trim().Replace('-', ':').ToUpperInvariant();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(IpAddress) && !IPAddress.TryParse(IpAddress.Trim(), out _))
        {
            yield return new ValidationResult("Neplatná IP adresa.", new[] { nameof(IpAddress) });
        }
        if (!string.IsNullOrWhiteSpace(MacAddress) && !MacRegex().IsMatch(MacAddress.Trim()))
        {
            yield return new ValidationResult("MAC adresa musí mít tvar AA:BB:CC:DD:EE:FF.", new[] { nameof(MacAddress) });
        }
    }
}
