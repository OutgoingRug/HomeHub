using HomeHub.Models.Metrics;

namespace HomeHub.Models.Devices;

/// <summary>
/// Agent nainstalovaný na zařízení. Tabulka Agents.
/// Jedno zařízení má nejvýš jednoho agenta.
/// </summary>
public class Agent
{
    public int Id { get; set; }

    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;

    /// <summary>uniqueidentifier, unikátní – veřejné ID agenta.</summary>
    public Guid AgentIdentifier { get; set; }

    /// <summary>
    /// SHA-256 hash API klíče (64 hex znaků, varchar(64), unikátní).
    /// Samotný klíč se neukládá – uživatel ho uvidí jen jednou při vygenerování.
    /// </summary>
    public string ApiKeyHash { get; set; } = string.Empty;

    /// <summary>nvarchar(50) – verze agenta. Vyplní agent při prvním heartbeatu.</summary>
    public string? Version { get; set; }

    /// <summary>nvarchar(100) – např. „Windows 11 Pro 24H2“. Vyplní agent.</summary>
    public string? OperatingSystem { get; set; }

    /// <summary>nvarchar(50) – např. „x64“, „arm64“. Vyplní agent.</summary>
    public string? Architecture { get; set; }

    public DateTime? LastHeartbeatAtUtc { get; set; }
    public DateTime RegisteredAtUtc { get; set; }
    public bool IsEnabled { get; set; } = true;

    public ICollection<DeviceMetricSample> MetricSamples { get; set; } = new List<DeviceMetricSample>();
}
