using HomeHub.Models.Devices;
using HomeHub.Models.Printing;

namespace HomeHub.Models.Metrics;

/// <summary>
/// Jedna naměřená hodnota metriky na komponentě. Tabulka DeviceMetricSamples.
/// Vyplněný je vždy právě jeden ze sloupců NumericValue / BooleanValue / TextValue
/// (hlídá check constraint) a musí odpovídat MetricDefinition.ValueType (hlídá aplikace).
/// </summary>
public class DeviceMetricSample
{
    public long Id { get; set; }

    public long ComponentId { get; set; }
    public DeviceComponent Component { get; set; } = null!;

    public int MetricDefinitionId { get; set; }
    public MetricDefinition MetricDefinition { get; set; } = null!;

    /// <summary>Agent, který hodnotu poslal. NULL = měřil přímo server.</summary>
    public int? AgentId { get; set; }
    public Agent? Agent { get; set; }

    /// <summary>Tisková úloha, ke které měření patří (teploty během tisku…).</summary>
    public long? PrintJobId { get; set; }
    public PrintJob? PrintJob { get; set; }

    /// <summary>decimal(20,4)</summary>
    public decimal? NumericValue { get; set; }
    public bool? BooleanValue { get; set; }

    /// <summary>nvarchar(200)</summary>
    public string? TextValue { get; set; }

    public DateTime RecordedAtUtc { get; set; }
}
