using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;

namespace HomeHub.Agent.Platforms;

/// <summary>macOS – údaje z jádra přes sysctl / mach API a z příkazu vm_stat.</summary>
[SupportedOSPlatform("macos")]
internal sealed partial class MacPlatform : PlatformInfo
{
    private const string LibSystem = "/usr/lib/libSystem.dylib";
    private const int HostCpuLoadInfo = 3; // HOST_CPU_LOAD_INFO
    private const int CpuStateCount = 4;   // user, system, idle, nice

    private readonly uint _host = mach_host_self();
    private readonly Lazy<string> _osName = new(() =>
        SysctlString("kern.osproductversion") is { } v ? $"macOS {v}" : RuntimeInformation.OSDescription);
    private readonly Lazy<string?> _cpuName = new(() => SysctlString("machdep.cpu.brand_string")); // „Apple M2 Pro“

    public override string OsName => _osName.Value;
    public override string? CpuName => _cpuName.Value;

    public override CpuTimes? ReadCpuTimes()
    {
        var ticks = new uint[CpuStateCount];
        var count = (uint)CpuStateCount;
        if (host_statistics(_host, HostCpuLoadInfo, ticks, ref count) != 0) return null;

        ulong total = 0;
        foreach (var t in ticks) total += t;
        return new CpuTimes(ticks[2], total);
    }

    public override MemoryInfo? ReadMemory()
    {
        var total = SysctlUInt64("hw.memsize");
        if (total is null) return null;

        // „Použitá paměť“ jako v Monitoru činnosti: aktivní + drátovaná (wired) + komprimovaná.
        var vmStat = RunCommand("vm_stat");
        if (vmStat is null) return null;

        var pageSizeMatch = PageSizeRegex().Match(vmStat);
        var pageSize = pageSizeMatch.Success ? ulong.Parse(pageSizeMatch.Groups[1].Value, CultureInfo.InvariantCulture) : 4096UL;

        ulong Pages(string label)
        {
            var line = vmStat.Split('\n').FirstOrDefault(l => l.StartsWith(label, StringComparison.Ordinal));
            var number = line?.Split(':', 2)[1].Trim().TrimEnd('.');
            return ulong.TryParse(number, CultureInfo.InvariantCulture, out var p) ? p : 0;
        }

        var used = (Pages("Pages active") + Pages("Pages wired down") + Pages("Pages occupied by compressor")) * pageSize;
        return new MemoryInfo(total.Value, Math.Min(used, total.Value));
    }

    /// <summary>Interní rozhraní macOS (AirDrop, VPN, sdílení internetu…).</summary>
    private static readonly string[] IgnoredInterfacePrefixes = { "awdl", "llw", "utun", "bridge", "anpi", "ap", "gif", "stf" };

    public override BoardInfo? ReadBoard() =>
        SysctlString("hw.model") is { } model ? new BoardInfo(model, "Apple", null) : null; // „MacBookPro18,3“

    public override bool IncludeNetworkInterface(NetworkInterface ni) =>
        base.IncludeNetworkInterface(ni)
        && !IgnoredInterfacePrefixes.Any(p => ni.Name.StartsWith(p, StringComparison.Ordinal));

    // Systémové svazky APFS (/System/Volumes/…) sdílejí místo s hlavním diskem „/“.
    public override bool IncludeDrive(DriveInfo drive) =>
        base.IncludeDrive(drive)
        && !drive.Name.StartsWith("/System/Volumes/", StringComparison.Ordinal)
        && !drive.Name.StartsWith("/private/var/vm", StringComparison.Ordinal)
        && !drive.Name.StartsWith("/Volumes/Recovery", StringComparison.Ordinal);

    // Teplota CPU na macOS je dostupná jen přes neveřejná API (SMC) – zatím se neposílá.

    private static string? RunCommand(string fileName)
    {
        try
        {
            return ProcessRunner.Run(fileName, string.Empty, TimeSpan.FromSeconds(3));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static string? SysctlString(string name)
    {
        nuint length = 0;
        if (sysctlbyname(name, null, ref length, IntPtr.Zero, 0) != 0 || length == 0) return null;

        var buffer = new byte[length];
        if (sysctlbyname(name, buffer, ref length, IntPtr.Zero, 0) != 0) return null;

        var value = Encoding.UTF8.GetString(buffer, 0, (int)length).TrimEnd('\0').Trim();
        return value.Length == 0 ? null : value;
    }

    private static ulong? SysctlUInt64(string name)
    {
        var buffer = new byte[8];
        nuint length = 8;
        return sysctlbyname(name, buffer, ref length, IntPtr.Zero, 0) == 0 ? BitConverter.ToUInt64(buffer) : null;
    }

    [GeneratedRegex(@"page size of (\d+) bytes")]
    private static partial Regex PageSizeRegex();

    // --- libSystem

    [DllImport(LibSystem)]
    private static extern uint mach_host_self();

    [DllImport(LibSystem)]
    private static extern int host_statistics(uint host, int flavor, [Out] uint[] info, ref uint count);

    [DllImport(LibSystem)]
    private static extern int sysctlbyname(string name, byte[]? oldValue, ref nuint oldLength, IntPtr newValue, nuint newLength);
}
