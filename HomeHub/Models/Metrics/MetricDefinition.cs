using System.ComponentModel.DataAnnotations;

namespace HomeHub.Models.Metrics;

public enum MetricCategory : byte
{
    [Display(Name = "Využití")] Usage = 1,
    [Display(Name = "Teplota")] Temperature = 2,
    [Display(Name = "Frekvence")] Frequency = 3,
    [Display(Name = "Kapacita")] Capacity = 4,
    [Display(Name = "Rychlost")] Speed = 5,
    [Display(Name = "Propustnost")] Throughput = 6,
    [Display(Name = "Příkon")] Power = 7,
    [Display(Name = "Napětí")] Voltage = 8,
    [Display(Name = "Stav")] State = 9,
    [Display(Name = "Jiné")] Other = 10
}

public enum MetricValueType : byte
{
    Numeric = 1,
    Boolean = 2,
    Text = 3
}

/// <summary>
/// Definice měřitelné hodnoty (cpu.usage, gpu.temperature…). Tabulka MetricDefinitions.
/// Nové metriky se přidávají jako nové řádky, bez změny struktury databáze.
/// </summary>
public class MetricDefinition
{
    public int Id { get; set; }

    /// <summary>nvarchar(100), unikátní – např. "cpu.usage".</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>nvarchar(100)</summary>
    public string DisplayName { get; set; } = string.Empty;

    public MetricCategory Category { get; set; }

    /// <summary>nvarchar(20) – %, °C, MHz, B, B/s, RPM, W, s…</summary>
    public string? Unit { get; set; }

    public MetricValueType ValueType { get; set; } = MetricValueType.Numeric;

    /// <summary>nvarchar(500)</summary>
    public string? Description { get; set; }

    public ICollection<DeviceMetricSample> Samples { get; set; } = new List<DeviceMetricSample>();
}
