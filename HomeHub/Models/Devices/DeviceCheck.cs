namespace HomeHub.Models.Devices;

/// <summary>Výsledek jedné kontroly dostupnosti zařízení. Tabulka DeviceChecks.</summary>
public class DeviceCheck
{
    public long Id { get; set; }

    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;

    public bool IsOnline { get; set; }
    public int? ResponseTimeMs { get; set; }
    public DateTime CheckedAtUtc { get; set; }

    /// <summary>nvarchar(500)</summary>
    public string? ErrorMessage { get; set; }
}
