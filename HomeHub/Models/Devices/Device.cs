using HomeHub.Models.Monitoring;
using HomeHub.Models.Printing;

namespace HomeHub.Models.Devices;

/// <summary>Zařízení v domácí síti. Tabulka Devices.</summary>
public class Device
{
    public int Id { get; set; }

    /// <summary>nvarchar(100), NOT NULL</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>nvarchar(500)</summary>
    public string? Description { get; set; }

    public DeviceType DeviceType { get; set; } = DeviceType.Computer;

    /// <summary>nvarchar(255)</summary>
    public string? Hostname { get; set; }

    /// <summary>varchar(45) – IPv4 i IPv6</summary>
    public string? IpAddress { get; set; }

    /// <summary>varchar(17), formát AA:BB:CC:DD:EE:FF, unikátní</summary>
    public string? MacAddress { get; set; }

    /// <summary>nvarchar(100), např. „Pracovna“</summary>
    public string? Location { get; set; }

    /// <summary>Zařízení se nemaže, ale deaktivuje.</summary>
    public bool IsEnabled { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public Agent? Agent { get; set; }
    public Printer? Printer { get; set; }
    public ICollection<DeviceCheck> Checks { get; set; } = new List<DeviceCheck>();
    public ICollection<DeviceComponent> Components { get; set; } = new List<DeviceComponent>();
    public ICollection<Service> Services { get; set; } = new List<Service>();
}
