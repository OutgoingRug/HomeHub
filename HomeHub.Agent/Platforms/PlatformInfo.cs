using System.Net.NetworkInformation;

namespace HomeHub.Agent.Platforms;

/// <summary>Kumulované časy procesoru od startu systému (v libovolných jednotkách).</summary>
public readonly record struct CpuTimes(ulong Idle, ulong Total);

public readonly record struct MemoryInfo(ulong TotalBytes, ulong UsedBytes);

/// <summary>Grafická karta, jak ji vidí operační systém.</summary>
public sealed record GpuInfo(string Name, string? Manufacturer, ulong? VramBytes);

/// <summary>Základní deska / model počítače.</summary>
public sealed record BoardInfo(string Name, string? Manufacturer, string? Model);

/// <summary>
/// Údaje, které se na každém operačním systému zjišťují jinak.
/// Disky, síť a uptime jsou společné (DriveInfo, NetworkInterface) – řeší je MetricsCollector.
/// </summary>
public abstract class PlatformInfo
{
    /// <summary>Např. „Windows 11 Pro 24H2“, „Ubuntu 24.04.1 LTS“, „macOS 15.2“.</summary>
    public abstract string OsName { get; }

    /// <summary>Např. „AMD Ryzen 7 7800X3D 8-Core Processor“.</summary>
    public abstract string? CpuName { get; }

    public abstract CpuTimes? ReadCpuTimes();

    public abstract MemoryInfo? ReadMemory();

    /// <summary>Teplota CPU ve °C, pokud ji systém zpřístupňuje bez administrátorských práv.</summary>
    public virtual double? ReadCpuTemperature() => null;

    /// <summary>Seznam grafických karet (bez vytížení – to řeší NvidiaSmi).</summary>
    public virtual IReadOnlyList<GpuInfo> ReadGpus() => Array.Empty<GpuInfo>();

    /// <summary>Základní deska nebo model počítače.</summary>
    public virtual BoardInfo? ReadBoard() => null;

    /// <summary>Které disky posílat. Výchozí: jen pevné (žádné USB, síťové, optické).</summary>
    public virtual bool IncludeDrive(DriveInfo drive) => drive.DriveType == DriveType.Fixed;

    /// <summary>
    /// Které síťové adaptéry posílat: jen skutečné síťovky – musí mít MAC adresu a IP adresu.
    /// Tím vypadnou filtry, miniporty a VPN tunely, které systém taky hlásí jako „adaptér“.
    /// </summary>
    public virtual bool IncludeNetworkInterface(NetworkInterface ni)
    {
        if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) return false;

        var mac = ni.GetPhysicalAddress().GetAddressBytes();
        if (mac.Length != 6 || mac.All(b => b == 0)) return false;

        return ni.GetIPProperties().UnicastAddresses.Count > 0;
    }

    public static PlatformInfo Create()
    {
        if (OperatingSystem.IsWindows()) return new WindowsPlatform();
        if (OperatingSystem.IsLinux()) return new LinuxPlatform();
        if (OperatingSystem.IsMacOS()) return new MacPlatform();
        throw new PlatformNotSupportedException("HomeHub Agent podporuje jen Windows, Linux a macOS.");
    }

    /// <summary>
    /// Výchozí texty, které výrobci nechávají v BIOSu místo skutečného názvu
    /// („Standard“, „To Be Filled By O.E.M.“, „Default string“…).
    /// </summary>
    private static readonly string[] BiosPlaceholders =
    {
        "standard", "default string", "system product name", "system manufacturer", "system version",
        "base board product name", "not applicable", "not specified", "none", "n/a", "oem", "invalid", "unknown", "0"
    };

    /// <summary>Vrátí text z BIOSu, nebo null, když je prázdný nebo je to jen výplň.</summary>
    protected static string? CleanBiosValue(string? value)
    {
        var v = value?.Trim();
        if (string.IsNullOrEmpty(v)) return null;
        if (v.Contains("O.E.M", StringComparison.OrdinalIgnoreCase)) return null;
        return BiosPlaceholders.Contains(v.ToLowerInvariant()) ? null : v;
    }

    /// <summary>Složí komponentu „model počítače / deska“ z údajů BIOSu, výplně přeskočí.</summary>
    protected static BoardInfo? BuildBoard(string? systemVendor, string? systemProduct, string? systemFamily,
        string? boardVendor, string? boardProduct)
    {
        var product = CleanBiosValue(systemProduct) ?? CleanBiosValue(systemFamily);
        var board = CleanBiosValue(boardProduct);
        var name = product ?? board;
        if (name is null) return null;

        var vendor = CleanBiosValue(systemVendor) ?? CleanBiosValue(boardVendor);
        return new BoardInfo(name, vendor, name == board ? null : board);
    }

    protected static string? TryReadFile(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
