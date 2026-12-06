using HomeHub.Models.Metrics;

namespace HomeHub.Models.Devices;

/// <summary>
/// Hardwarová komponenta zařízení (CPU, GPU, disk, senzor…). Tabulka DeviceComponents.
/// Komponenty tvoří strom – např. GPU → teplotní senzor, ventilátor.
/// Každé zařízení s agentem má kořenovou komponentu typu System (Identifier = "system").
/// </summary>
public class DeviceComponent
{
    public const string SystemIdentifier = "system";

    public long Id { get; set; }

    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;

    public long? ParentComponentId { get; set; }
    public DeviceComponent? ParentComponent { get; set; }
    public ICollection<DeviceComponent> Children { get; set; } = new List<DeviceComponent>();

    public ComponentType ComponentType { get; set; }

    /// <summary>nvarchar(100)</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// nvarchar(255) – stabilní identifikátor, který posílá agent (např. "cpu0", "disk-C").
    /// V rámci zařízení je unikátní.
    /// </summary>
    public string? Identifier { get; set; }

    /// <summary>nvarchar(100)</summary>
    public string? Manufacturer { get; set; }

    /// <summary>nvarchar(100)</summary>
    public string? Model { get; set; }

    public ICollection<DeviceMetricSample> MetricSamples { get; set; } = new List<DeviceMetricSample>();
}
