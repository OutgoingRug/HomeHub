using System.ComponentModel.DataAnnotations;
using HomeHub.Models.Metrics;

namespace HomeHub.Models.Printing;

public enum PrintJobStatus : byte
{
    [Display(Name = "Ve frontě")] Queued = 1,
    [Display(Name = "Tiskne")] Printing = 2,
    [Display(Name = "Pozastaveno")] Paused = 3,
    [Display(Name = "Dokončeno")] Completed = 4,
    [Display(Name = "Chyba")] Failed = 5,
    [Display(Name = "Zrušeno")] Cancelled = 6
}

/// <summary>Tisková úloha. Tabulka PrintJobs.</summary>
public class PrintJob
{
    public long Id { get; set; }

    public int PrinterId { get; set; }
    public Printer Printer { get; set; } = null!;

    /// <summary>nvarchar(100) – ID úlohy v tiskárně.</summary>
    public string? ExternalJobId { get; set; }

    /// <summary>nvarchar(255)</summary>
    public string? FileName { get; set; }

    public PrintJobStatus Status { get; set; } = PrintJobStatus.Queued;

    public DateTime? StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>nvarchar(500)</summary>
    public string? ErrorMessage { get; set; }

    public ICollection<DeviceMetricSample> MetricSamples { get; set; } = new List<DeviceMetricSample>();
}
