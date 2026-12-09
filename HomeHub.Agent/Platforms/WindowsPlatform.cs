using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace HomeHub.Agent.Platforms;

[SupportedOSPlatform("windows")]
internal sealed class WindowsPlatform : PlatformInfo
{
    private const string CurrentVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    private readonly Lazy<string> _osName = new(ReadOsName);
    private readonly Lazy<string?> _cpuName =
        new(() => ReadRegistry(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString"));

    public override string OsName => _osName.Value;
    public override string? CpuName => _cpuName.Value;

    public override CpuTimes? ReadCpuTimes()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return null;
        // Kernel time už v sobě obsahuje idle time.
        return new CpuTimes((ulong)idle, (ulong)(kernel + user));
    }

    public override MemoryInfo? ReadMemory()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status)) return null;
        return new MemoryInfo(status.TotalPhys, status.TotalPhys - status.AvailPhys);
    }

    /// <summary>Klíč třídy zařízení „Display adapters“ – jeden podklíč (0000, 0001…) na grafiku.</summary>
    private const string DisplayClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    /// <summary>Virtuální adaptéry (VPN, Hyper-V, VirtualBox…) mají MAC i IP, ale nejsou to síťovky.</summary>
    private static readonly string[] VirtualAdapterWords = { "Virtual", "Miniport", "Filter", "Scheduler", "Hyper-V", "VMware", "VirtualBox", "TAP-", "WireGuard", "Tailscale", "Bluetooth" };

    /// <summary>Virtuální „grafiky“ (vzdálená plocha, Parsec, výchozí ovladač…).</summary>
    private static readonly string[] VirtualGpuWords = { "Microsoft", "Virtual", "Remote", "Parsec", "Mirror", "Citrix" };

    public override IReadOnlyList<GpuInfo> ReadGpus()
    {
        var result = new List<GpuInfo>();
        try
        {
            using var classKey = Registry.LocalMachine.OpenSubKey(DisplayClassKey);
            if (classKey is null) return result;

            foreach (var subKeyName in classKey.GetSubKeyNames().Where(n => n.All(char.IsAsciiDigit)).Order())
            {
                try
                {
                    using var key = classKey.OpenSubKey(subKeyName);
                    var name = key?.GetValue("DriverDesc")?.ToString()?.Trim();
                    if (string.IsNullOrEmpty(name) || VirtualGpuWords.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
                    if (result.Any(g => g.Name == name)) continue; // starý ovladač stejné karty

                    result.Add(new GpuInfo(name, NormalizeVendor(key!.GetValue("ProviderName")?.ToString(), name), ReadVram(key)));
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException)
                {
                    // Některé podklíče jsou chráněné – přeskočit.
                }
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
        }
        return result;
    }

    public override BoardInfo? ReadBoard()
    {
        const string bios = @"HARDWARE\DESCRIPTION\System\BIOS";
        return BuildBoard(
            ReadRegistry(bios, "SystemManufacturer"),   // např. „HP“
            ReadRegistry(bios, "SystemProductName"),    // např. „Victus by HP Laptop 16-d0xxx“
            ReadRegistry(bios, "SystemFamily"),
            ReadRegistry(bios, "BaseBoardManufacturer"),
            ReadRegistry(bios, "BaseBoardProduct"));
    }

    public override bool IncludeNetworkInterface(NetworkInterface ni) =>
        base.IncludeNetworkInterface(ni)
        && !VirtualAdapterWords.Any(w => ni.Description.Contains(w, StringComparison.OrdinalIgnoreCase));

    /// <summary>Velikost VRAM: novější ovladače QWORD, starší DWORD nebo binární hodnota.</summary>
    private static ulong? ReadVram(RegistryKey key)
    {
        var value = key.GetValue("HardwareInformation.qwMemorySize") ?? key.GetValue("HardwareInformation.MemorySize");
        ulong? bytes = value switch
        {
            long l => (ulong)l,
            int i => (uint)i,
            byte[] { Length: >= 8 } b => BitConverter.ToUInt64(b),
            byte[] { Length: >= 4 } b => BitConverter.ToUInt32(b),
            _ => null
        };
        return bytes > 0 ? bytes : null;
    }

    private static string? NormalizeVendor(string? provider, string name)
    {
        var text = $"{provider} {name}";
        if (text.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return "NVIDIA";
        if (text.Contains("AMD", StringComparison.OrdinalIgnoreCase) || text.Contains("Advanced Micro", StringComparison.OrdinalIgnoreCase)) return "AMD";
        if (text.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return "Intel";
        return string.IsNullOrWhiteSpace(provider) ? null : provider.Trim();
    }

    // Teplota CPU na Windows vyžaduje admin práva a ovladač (WMI MSAcpi_ThermalZoneTemperature
    // na většině desek nevrací nic užitečného) – proto se zatím neposílá.

    private static string ReadOsName()
    {
        var product = ReadRegistry(CurrentVersionKey, "ProductName");
        if (product is null) return RuntimeInformation.OSDescription;

        // Windows 11 má v registru pořád „Windows 10 …“, rozliší se podle čísla buildu.
        if (int.TryParse(ReadRegistry(CurrentVersionKey, "CurrentBuildNumber"), out var build) && build >= 22000)
        {
            product = product.Replace("Windows 10", "Windows 11");
        }

        var displayVersion = ReadRegistry(CurrentVersionKey, "DisplayVersion"); // např. „24H2“
        return displayVersion is null ? product : $"{product} {displayVersion}";
    }

    private static string? ReadRegistry(string path, string name)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(path);
            var value = key?.GetValue(name)?.ToString()?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    // --- WinAPI (kernel32.dll)

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out long idleTime, out long kernelTime, out long userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }
}
