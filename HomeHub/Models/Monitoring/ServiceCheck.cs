namespace HomeHub.Models.Monitoring;

/// <summary>Výsledek jedné kontroly dostupnosti služby. Tabulka ServiceChecks.</summary>
public class ServiceCheck
{
    public long Id { get; set; }

    public int ServiceId { get; set; }
    public Service Service { get; set; } = null!;

    public bool IsAvailable { get; set; }
    public int? ResponseTimeMs { get; set; }

    /// <summary>smallint – jen u HTTP kontrol.</summary>
    public short? HttpStatusCode { get; set; }

    public DateTime CheckedAtUtc { get; set; }

    /// <summary>nvarchar(500)</summary>
    public string? ErrorMessage { get; set; }
}
