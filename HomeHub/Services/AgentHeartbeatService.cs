using System.Text.Json;
using HomeHub.Data;
using HomeHub.Models;
using HomeHub.Models.Devices;
using HomeHub.Models.Metrics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HomeHub.Services;

public enum HeartbeatResult
{
    Ok,
    InvalidKey,
    Disabled
}

/// <summary>
/// Zpracování heartbeatu od agenta: ověří klíč, aktualizuje údaje o agentovi a zařízení,
/// zapíše komponenty a uloží naměřené hodnoty do DeviceMetricSamples.
/// </summary>
public class AgentHeartbeatService
{
    private const decimal MaxNumericValue = 9_999_999_999_999_999m; // decimal(20,4) → 16 číslic před čárkou

    private readonly HomeHubDbContext _db;
    private readonly DeviceMonitoringOptions _options;
    private readonly ILogger<AgentHeartbeatService> _logger;

    public AgentHeartbeatService(HomeHubDbContext db, IOptions<DeviceMonitoringOptions> options, ILogger<AgentHeartbeatService> logger)
    {
        _db = db;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Najde aktivního agenta podle API klíče.</summary>
    public async Task<(HeartbeatResult Result, Agent? Agent)> AuthenticateAsync(string? apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return (HeartbeatResult.InvalidKey, null);

        var hash = ApiKeyGenerator.Hash(apiKey);
        var agent = await _db.Agents.Include(a => a.Device).FirstOrDefaultAsync(a => a.ApiKeyHash == hash, ct);

        if (agent is null) return (HeartbeatResult.InvalidKey, null);
        if (!agent.IsEnabled || !agent.Device.IsEnabled) return (HeartbeatResult.Disabled, agent);
        return (HeartbeatResult.Ok, agent);
    }

    public async Task<AgentHeartbeatResponse> ProcessAsync(Agent agent, AgentHeartbeatRequest request,
        string? remoteIp, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var warnings = new List<string>();
        var device = agent.Device;

        // --- Agent a zařízení
        agent.LastHeartbeatAtUtc = now;
        agent.Version = Clean(request.Version) ?? agent.Version;
        agent.OperatingSystem = Clean(request.OperatingSystem) ?? agent.OperatingSystem;
        agent.Architecture = Clean(request.Architecture) ?? agent.Architecture;
        device.Hostname = Clean(request.Hostname) ?? device.Hostname;
        device.IpAddress = Clean(request.IpAddress) ?? remoteIp ?? device.IpAddress;

        // --- Komponenty
        var components = await _db.DeviceComponents.Where(c => c.DeviceId == device.Id).ToListAsync(ct);
        var byIdentifier = components
            .Where(c => c.Identifier != null)
            .ToDictionary(c => c.Identifier!, StringComparer.OrdinalIgnoreCase);

        if (!byIdentifier.TryGetValue(DeviceComponent.SystemIdentifier, out var system))
        {
            system = new DeviceComponent
            {
                Device = device,
                ComponentType = ComponentType.System,
                Identifier = DeviceComponent.SystemIdentifier,
                Name = Truncate(device.Hostname ?? device.Name, 100)
            };
            _db.DeviceComponents.Add(system);
            byIdentifier[system.Identifier] = system;
        }

        if (request.Components is { Count: > 0 })
        {
            UpsertComponents(request.Components.Take(_options.MaxComponentsPerHeartbeat).ToList(),
                device, system, byIdentifier, warnings);
            if (request.Components.Count > _options.MaxComponentsPerHeartbeat)
            {
                warnings.Add($"Zpracováno jen prvních {_options.MaxComponentsPerHeartbeat} komponent.");
            }
        }

        // --- Metriky
        var definitions = await _db.MetricDefinitions.AsNoTracking()
            .ToDictionaryAsync(d => d.Key, StringComparer.OrdinalIgnoreCase, ct);

        var accepted = 0;
        foreach (var metric in request.Metrics.Take(_options.MaxMetricsPerHeartbeat))
        {
            if (!definitions.TryGetValue(metric.Key, out var definition))
            {
                warnings.Add($"Neznámá metrika „{metric.Key}“.");
                continue;
            }

            var componentKey = string.IsNullOrWhiteSpace(metric.Component) ? DeviceComponent.SystemIdentifier : metric.Component.Trim();
            if (!byIdentifier.TryGetValue(componentKey, out var component))
            {
                warnings.Add($"Metrika „{metric.Key}“: neznámá komponenta „{componentKey}“.");
                continue;
            }

            var sample = new DeviceMetricSample
            {
                Component = component,
                MetricDefinitionId = definition.Id,
                AgentId = agent.Id,
                RecordedAtUtc = now
            };

            if (!TrySetValue(sample, definition, metric.Value, out var error))
            {
                warnings.Add($"Metrika „{metric.Key}“: {error}");
                continue;
            }

            _db.DeviceMetricSamples.Add(sample);
            accepted++;
        }

        if (request.Metrics.Count > _options.MaxMetricsPerHeartbeat)
        {
            warnings.Add($"Zpracováno jen prvních {_options.MaxMetricsPerHeartbeat} metrik.");
        }

        await _db.SaveChangesAsync(ct);

        if (warnings.Count > 0)
        {
            _logger.LogInformation("Heartbeat od agenta {AgentId}: {Count} upozornění", agent.Id, warnings.Count);
        }

        return new AgentHeartbeatResponse(device.Id, device.Name, agent.AgentIdentifier, now,
            _options.HeartbeatIntervalSeconds, accepted, warnings.Take(50).ToList());
    }

    private void UpsertComponents(List<AgentComponentDto> dtos, Device device, DeviceComponent system,
        Dictionary<string, DeviceComponent> byIdentifier, List<string> warnings)
    {
        // 1. průchod: vytvořit / aktualizovat
        foreach (var dto in dtos)
        {
            var identifier = Clean(dto.Identifier);
            if (identifier is null || string.IsNullOrWhiteSpace(dto.Name))
            {
                warnings.Add("Komponenta bez identifikátoru nebo názvu byla přeskočena.");
                continue;
            }
            identifier = Truncate(identifier, 255);

            if (!byIdentifier.TryGetValue(identifier, out var component))
            {
                component = new DeviceComponent { Device = device, Identifier = identifier };
                _db.DeviceComponents.Add(component);
                byIdentifier[identifier] = component;
            }

            // Kořenová komponenta System zůstává typu System.
            if (component != system)
            {
                component.ComponentType = Enum.IsDefined(dto.Type) ? dto.Type : ComponentType.Other;
            }
            component.Name = Truncate(dto.Name.Trim(), 100);
            component.Manufacturer = Clean(dto.Manufacturer) is { } m ? Truncate(m, 100) : null;
            component.Model = Clean(dto.Model) is { } mo ? Truncate(mo, 100) : null;
        }

        // 2. průchod: rodiče (až když existují všechny komponenty)
        foreach (var dto in dtos)
        {
            var identifier = Clean(dto.Identifier);
            if (identifier is null || !byIdentifier.TryGetValue(identifier, out var component) || component == system)
            {
                continue;
            }

            var parentKey = Clean(dto.ParentIdentifier) ?? DeviceComponent.SystemIdentifier;
            if (!byIdentifier.TryGetValue(parentKey, out var parent))
            {
                warnings.Add($"Komponenta „{identifier}“: neznámý rodič „{parentKey}“, zařazena pod system.");
                parent = system;
            }

            if (CreatesCycle(component, parent))
            {
                warnings.Add($"Komponenta „{identifier}“: rodič „{parentKey}“ by vytvořil cyklus.");
                continue;
            }
            component.ParentComponent = parent;
        }
    }

    /// <summary>Vznikl by cyklus, kdyby se <paramref name="parent"/> stal rodičem <paramref name="component"/>?</summary>
    private static bool CreatesCycle(DeviceComponent component, DeviceComponent parent)
    {
        var current = parent;
        for (var depth = 0; current != null && depth < 50; depth++)
        {
            if (current == component) return true;
            current = current.ParentComponent;
        }
        return false;
    }

    /// <summary>Zapíše hodnotu do správného sloupce podle ValueType metriky.</summary>
    private static bool TrySetValue(DeviceMetricSample sample, MetricDefinition definition, JsonElement value, out string error)
    {
        error = string.Empty;
        switch (definition.ValueType)
        {
            case MetricValueType.Numeric:
                if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var number))
                {
                    error = "očekávána číselná hodnota.";
                    return false;
                }
                if (Math.Abs(number) > MaxNumericValue)
                {
                    error = "hodnota je mimo povolený rozsah.";
                    return false;
                }
                sample.NumericValue = Math.Round(number, 4);
                return true;

            case MetricValueType.Boolean:
                if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    error = "očekávána hodnota true/false.";
                    return false;
                }
                sample.BooleanValue = value.GetBoolean();
                return true;

            case MetricValueType.Text:
                if (value.ValueKind != JsonValueKind.String)
                {
                    error = "očekáván text.";
                    return false;
                }
                sample.TextValue = Truncate(value.GetString() ?? string.Empty, 200);
                return true;

            default:
                error = "neznámý typ hodnoty.";
                return false;
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
