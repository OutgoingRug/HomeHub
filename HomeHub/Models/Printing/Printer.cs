using HomeHub.Models.Devices;

namespace HomeHub.Models.Printing;

/// <summary>
/// Údaje specifické pro 3D tiskárnu. Tabulka Printers.
/// Tiskárna je zároveň evidovaná jako zařízení v tabulce Devices (vztah 1:1).
/// </summary>
public class Printer
{
    public int Id { get; set; }

    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;

    /// <summary>nvarchar(100)</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>nvarchar(50) – komunikační protokol tiskárny.</summary>
    public string Protocol { get; set; } = string.Empty;

    /// <summary>nvarchar(50)</summary>
    public string? FirmwareVersion { get; set; }

    public ICollection<PrintJob> PrintJobs { get; set; } = new List<PrintJob>();
}
