using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace HomeHub.Agent.Platforms;

/// <summary>Linux – vše se čte ze souborů v /proc a /sys.</summary>
[SupportedOSPlatform("linux")]
internal sealed class LinuxPlatform : PlatformInfo
{
    private static readonly HashSet<string> IgnoredFileSystems = new(StringComparer.OrdinalIgnoreCase)
    {
        "squashfs", "overlay", "tmpfs", "devtmpfs", "ramfs", "proc", "sysfs", "cgroup", "cgroup2",
        "nsfs", "efivarfs", "autofs", "fuse.snapfuse", "fuse.portal", "fuse.gvfsd-fuse"
    };

    private static readonly string[] IgnoredMountPoints =
        { "/snap", "/var/snap", "/var/lib/docker", "/run", "/sys", "/proc", "/dev", "/boot/efi" };

    private static readonly string[] IgnoredInterfacePrefixes = { "lo", "veth", "docker", "br-", "virbr", "cni", "flannel" };

    /// <summary>Ovladače senzorů, které měří teplotu procesoru (Intel, AMD, Raspberry Pi).</summary>
    private static readonly string[] CpuSensorNames = { "coretemp", "k10temp", "zenpower", "cpu_thermal", "soc_thermal" };

    private readonly Lazy<string> _osName = new(ReadOsName);
    private readonly Lazy<string?> _cpuName = new(ReadCpuName);

    public override string OsName => _osName.Value;
    public override string? CpuName => _cpuName.Value;

    public override CpuTimes? ReadCpuTimes()
    {
        // První řádek /proc/stat: "cpu  user nice system idle iowait irq softirq steal guest guest_nice"
        var line = File.ReadLines("/proc/stat").FirstOrDefault(l => l.StartsWith("cpu ", StringComparison.Ordinal));
        if (line is null) return null;

        var values = line.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Skip(1)
            .Take(8) // guest je už započítaný v user
            .Select(v => ulong.Parse(v, CultureInfo.InvariantCulture))
            .ToArray();
        if (values.Length < 4) return null;

        var idle = values[3] + (values.Length > 4 ? values[4] : 0); // idle + iowait
        var total = values.Aggregate(0UL, (sum, v) => sum + v);
        return new CpuTimes(idle, total);
    }

    public override MemoryInfo? ReadMemory()
    {
        var info = new Dictionary<string, ulong>();
        foreach (var line in File.ReadLines("/proc/meminfo"))
        {
            // "MemTotal:       32768000 kB"
            var parts = line.Split(':', 2);
            if (parts.Length != 2) continue;
            var number = parts[1].Trim().Split(' ')[0];
            if (ulong.TryParse(number, CultureInfo.InvariantCulture, out var kb)) info[parts[0]] = kb * 1024;
        }

        if (!info.TryGetValue("MemTotal", out var total)) return null;
        // MemAvailable = kolik paměti můžou programy dostat (včetně uvolnitelné cache).
        var available = info.TryGetValue("MemAvailable", out var a) ? a : info.GetValueOrDefault("MemFree");
        return new MemoryInfo(total, total - Math.Min(total, available));
    }

    public override double? ReadCpuTemperature()
    {
        const string hwmon = "/sys/class/hwmon";
        if (Directory.Exists(hwmon))
        {
            foreach (var dir in Directory.EnumerateDirectories(hwmon))
            {
                var name = TryReadFile(Path.Combine(dir, "name"))?.Trim();
                if (name is null || !CpuSensorNames.Contains(name)) continue;
                if (ParseMilliCelsius(TryReadFile(Path.Combine(dir, "temp1_input"))) is { } t) return t;
            }
        }

        // Záloha (např. starší Raspberry Pi)
        return ParseMilliCelsius(TryReadFile("/sys/class/thermal/thermal_zone0/temp"));
    }

    public override BoardInfo? ReadBoard()
    {
        // /sys/class/dmi/id jde číst bez roota (na Raspberry Pi neexistuje – tam je model v cpuinfo).
        string? Dmi(string file) => TryReadFile($"/sys/class/dmi/id/{file}");
        return BuildBoard(Dmi("sys_vendor"), Dmi("product_name"), Dmi("product_family"),
            Dmi("board_vendor"), Dmi("board_name"));
    }

    public override bool IncludeDrive(DriveInfo drive) =>
        base.IncludeDrive(drive)
        && !IgnoredFileSystems.Contains(drive.DriveFormat)
        && !IgnoredMountPoints.Any(p => drive.Name == p || drive.Name.StartsWith(p + "/", StringComparison.Ordinal));

    public override bool IncludeNetworkInterface(NetworkInterface ni) =>
        base.IncludeNetworkInterface(ni)
        && !IgnoredInterfacePrefixes.Any(p => ni.Name.StartsWith(p, StringComparison.Ordinal));

    private static double? ParseMilliCelsius(string? text) =>
        long.TryParse(text?.Trim(), CultureInfo.InvariantCulture, out var milli) && milli > 0
            ? Math.Round(milli / 1000.0, 1)
            : null;

    private static string ReadOsName()
    {
        // /etc/os-release: PRETTY_NAME="Ubuntu 24.04.1 LTS"
        var text = TryReadFile("/etc/os-release") ?? TryReadFile("/usr/lib/os-release");
        const string prefix = "PRETTY_NAME=";
        var line = text?.Split('\n').FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal));
        var pretty = line?.Substring(prefix.Length).Trim().Trim('"');
        return string.IsNullOrWhiteSpace(pretty) ? RuntimeInformation.OSDescription : pretty;
    }

    private static string? ReadCpuName()
    {
        var text = TryReadFile("/proc/cpuinfo");
        if (text is null) return null;

        // x86: "model name", ARM (Raspberry Pi): "Model" nebo "Hardware"
        foreach (var key in new[] { "model name", "Model", "Hardware" })
        {
            var line = text.Split('\n').FirstOrDefault(l => l.StartsWith(key, StringComparison.Ordinal) && l.Contains(':'));
            var value = line?.Split(':', 2)[1].Trim();
            if (!string.IsNullOrEmpty(value)) return value;
        }
        return null;
    }
}
