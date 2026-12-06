using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace HomeHub.Models.Devices;

/// <summary>
/// Data, která Agent posílá na <c>POST /api/agent/heartbeat</c>.
/// API klíč chodí v hlavičce <c>X-Api-Key</c>.
/// </summary>
/// <example>
/// {
///   "version": "0.1.0",
///   "operatingSystem": "Windows 11 Pro 24H2",
///   "architecture": "x64",
///   "hostname": "DESKTOP-ONDRA",
///   "components": [
///     { "identifier": "cpu0", "type": "Cpu", "name": "AMD Ryzen 7 7800X3D", "manufacturer": "AMD" },
///     { "identifier": "disk-c", "type": "Storage", "name": "Samsung 990 Pro" }
///   ],
///   "metrics": [
///     { "key": "cpu.usage", "value": 12.5 },
///     { "key": "cpu.temperature", "component": "cpu0", "value": 54 },
///     { "key": "memory.used", "value": 8589934592 },
///     { "key": "memory.total", "value": 34359738368 },
///     { "key": "disk.used", "component": "disk-c", "value": 512000000000 },
///     { "key": "disk.total", "component": "disk-c", "value": 2000000000000 }
///   ]
/// }
/// </example>
public class AgentHeartbeatRequest
{
    [StringLength(50)] public string? Version { get; set; }
    [StringLength(100)] public string? OperatingSystem { get; set; }
    [StringLength(50)] public string? Architecture { get; set; }
    [StringLength(255)] public string? Hostname { get; set; }
    [StringLength(45)] public string? IpAddress { get; set; }

    /// <summary>Hardwarové komponenty. Stačí posílat jednou za čas (při startu, při změně).</summary>
    public List<AgentComponentDto>? Components { get; set; }

    /// <summary>Naměřené hodnoty.</summary>
    public List<AgentMetricDto> Metrics { get; set; } = new();
}

public class AgentComponentDto
{
    /// <summary>Stabilní ID komponenty v rámci zařízení, např. "cpu0", "gpu0", "disk-c".</summary>
    [Required, StringLength(255)] public string Identifier { get; set; } = string.Empty;

    public ComponentType Type { get; set; } = ComponentType.Other;

    [Required, StringLength(100)] public string Name { get; set; } = string.Empty;
    [StringLength(100)] public string? Manufacturer { get; set; }
    [StringLength(100)] public string? Model { get; set; }

    /// <summary>Identifier rodičovské komponenty (např. senzor → "gpu0"). Bez rodiče = pod "system".</summary>
    [StringLength(255)] public string? ParentIdentifier { get; set; }
}

public class AgentMetricDto
{
    /// <summary>Klíč z tabulky MetricDefinitions, např. "cpu.usage".</summary>
    [Required, StringLength(100)] public string Key { get; set; } = string.Empty;

    /// <summary>Identifier komponenty. Prázdné = komponenta "system".</summary>
    [StringLength(255)] public string? Component { get; set; }

    /// <summary>Číslo, true/false nebo text – podle ValueType metriky.</summary>
    public JsonElement Value { get; set; }
}

public record AgentHeartbeatResponse(
    int DeviceId,
    string DeviceName,
    Guid AgentIdentifier,
    DateTime ServerTimeUtc,
    int HeartbeatIntervalSeconds,
    int AcceptedMetrics,
    IReadOnlyList<string> Warnings);
