using System.ComponentModel.DataAnnotations;
using HomeHub.Models.Devices;

namespace HomeHub.Models.Monitoring;

public enum ServiceCheckType : byte
{
    [Display(Name = "HTTP")] Http = 1,
    [Display(Name = "TCP")] Tcp = 2
}

/// <summary>
/// Služba běžící na zařízení, jejíž dostupnost se kontroluje (web, SSH, databáze…).
/// Tabulka Services.
/// </summary>
public class Service
{
    public int Id { get; set; }

    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;

    /// <summary>nvarchar(100)</summary>
    public string Name { get; set; } = string.Empty;

    public ServiceCheckType CheckType { get; set; }

    /// <summary>nvarchar(500) – URL pro HTTP, "host:port" pro TCP.</summary>
    public string Target { get; set; } = string.Empty;

    public int CheckIntervalSeconds { get; set; } = 60;
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<ServiceCheck> Checks { get; set; } = new List<ServiceCheck>();
}
