namespace HomeHub.Agent.Api;

// Kopie DTO ze serveru (HomeHub/Models/Devices/AgentHeartbeatRequest.cs).
// Agent je samostatná aplikace, proto má vlastní třídy – při změně API je potřeba upravit obě strany.

/// <summary>Tělo požadavku <c>POST /api/agent/heartbeat</c>.</summary>
public sealed class HeartbeatRequest
{
    public string? Version { get; init; }
    public string? OperatingSystem { get; init; }
    public string? Architecture { get; init; }
    public string? Hostname { get; init; }
    public string? IpAddress { get; init; }

    /// <summary>Posílá se jen při startu, po obnovení spojení, při změně a jednou za čas.</summary>
    public List<ComponentDto>? Components { get; init; }

    public List<MetricDto> Metrics { get; init; } = new();
}

/// <param name="Identifier">Stabilní ID komponenty v rámci zařízení („cpu0“, „disk-c“…).</param>
/// <param name="Type">Název hodnoty enumu ComponentType na serveru („Cpu“, „Storage“…).</param>
public sealed record ComponentDto(
    string Identifier,
    string Type,
    string Name,
    string? Manufacturer = null,
    string? Model = null,
    string? ParentIdentifier = null);

/// <param name="Key">Klíč z tabulky MetricDefinitions („cpu.usage“…).</param>
/// <param name="Value">Číslo, bool nebo text.</param>
/// <param name="Component">Identifier komponenty; null = komponenta „system“.</param>
public sealed record MetricDto(string Key, object Value, string? Component = null);

/// <summary>Hodnoty enumu ComponentType na serveru (server přijímá enumy jako text).</summary>
public static class ComponentTypes
{
    public const string Cpu = "Cpu";
    public const string Gpu = "Gpu";
    public const string Motherboard = "Motherboard";
    public const string Memory = "Memory";
    public const string Storage = "Storage";
    public const string NetworkAdapter = "NetworkAdapter";
}

public sealed class HeartbeatResponse
{
    public int DeviceId { get; init; }
    public string DeviceName { get; init; } = string.Empty;
    public int HeartbeatIntervalSeconds { get; init; }
    public int AcceptedMetrics { get; init; }
    public List<string> Warnings { get; init; } = new();
}

public sealed class PingResponse
{
    public int DeviceId { get; init; }
    public string DeviceName { get; init; } = string.Empty;
    public int HeartbeatIntervalSeconds { get; init; }
}

// --- Registrace nového agenta (POST /api/agent/enroll)

public sealed record EnrollRequest(
    Guid EnrollmentId,
    string Hostname,
    string? OperatingSystem,
    string? Architecture,
    string? Version);

public sealed class EnrollResponse
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";

    public string Status { get; init; } = Pending;
    public int? DeviceId { get; init; }
    public string? DeviceName { get; init; }
    public string? ApiKey { get; init; }
}
