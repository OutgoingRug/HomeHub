using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using HomeHub.Agent.Api;
using HomeHub.Agent.Platforms;

namespace HomeHub.Agent.Collectors;

/// <summary>
/// Sbírá data o počítači a skládá z nich heartbeat.
/// Využití CPU a rychlost sítě se počítají jako rozdíl od minulého měření,
/// takže hodnota je průměr za celý interval mezi heartbeaty.
/// </summary>
public sealed class MetricsCollector
{
    public const string CpuIdentifier = "cpu0";

    private readonly PlatformInfo _platform;
    private readonly NvidiaSmi _nvidia;
    private readonly ILogger<MetricsCollector> _logger;

    /// <summary>Části, které selhaly – každá chyba se zaloguje jen jednou, ne při každém heartbeatu.</summary>
    private readonly HashSet<string> _failedSections = new();

    private CpuTimes? _lastCpu;
    private Dictionary<string, (long Received, long Sent)>? _lastNetwork;
    private long _lastNetworkTimestamp;

    /// <summary>Komponenty, které server už zná z posledního úspěšného heartbeatu.</summary>
    private HashSet<string> _sentComponents = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Seznam grafik a deska se nemění – čtou se z registru jen jednou za čas.</summary>
    private IReadOnlyList<GpuInfo>? _gpus;
    private BoardInfo? _board;
    private DateTime _hardwareReadAtUtc = DateTime.MinValue;

    public MetricsCollector(PlatformInfo platform, NvidiaSmi nvidia, ILogger<MetricsCollector> logger)
    {
        _platform = platform;
        _nvidia = nvidia;
        _logger = logger;
    }

    public static string AgentVersion { get; } =
        (typeof(MetricsCollector).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
         ?? "0.0.0").Split('+')[0];

    public static string Architecture => RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();

    public string OsName => _platform.OsName;

    /// <summary>První měření CPU a sítě, aby už první heartbeat měl s čím porovnávat.</summary>
    public void Prime()
    {
        Try("CPU", () => _lastCpu = _platform.ReadCpuTimes());
        Try("síť", () => CollectNetwork(new List<ComponentDto>(), new List<MetricDto>()));
    }

    /// <param name="includeComponents">Poslat seznam komponent, i když se nezměnil.</param>
    /// <param name="serverHost">Host serveru – podle něj se určí IP adresa, přes kterou agent komunikuje.</param>
    public HeartbeatRequest Collect(bool includeComponents, string? serverHost)
    {
        var components = new List<ComponentDto>();
        var metrics = new List<MetricDto>();

        if (includeComponents || DateTime.UtcNow - _hardwareReadAtUtc > TimeSpan.FromMinutes(10))
        {
            Try("základní deska", () => _board = _platform.ReadBoard());
            Try("grafické karty", () => _gpus = _platform.ReadGpus());
            _hardwareReadAtUtc = DateTime.UtcNow;
        }

        if (_board is { } board)
        {
            components.Add(new ComponentDto("board", ComponentTypes.Motherboard, Truncate(board.Name, 100),
                TruncateOrNull(board.Manufacturer, 100), TruncateOrNull(board.Model, 100)));
        }
        Try("CPU", () => CollectCpu(components, metrics));
        Try("GPU", () => CollectGpus(components, metrics));
        Try("paměť", () => CollectMemory(metrics));
        Try("disky", () => CollectDisks(components, metrics));
        Try("síť", () => CollectNetwork(components, metrics));
        metrics.Add(new MetricDto("system.uptime", Environment.TickCount64 / 1000));

        // Komponenty se posílají jen když je potřeba – např. když se připojí nový disk nebo síťovka.
        var changed = !_sentComponents.IsSupersetOf(components.Select(c => c.Identifier));

        return new HeartbeatRequest
        {
            Version = AgentVersion,
            OperatingSystem = Truncate(_platform.OsName, 100),
            Architecture = Architecture,
            Hostname = Truncate(Dns.GetHostName(), 255),
            IpAddress = GetLocalIpAddress(serverHost),
            Components = includeComponents || changed ? components : null,
            Metrics = metrics
        };
    }

    /// <summary>Zavolá se po úspěšném odeslání heartbeatu.</summary>
    public void MarkSent(HeartbeatRequest request)
    {
        if (request.Components is { } components)
        {
            _sentComponents = new HashSet<string>(components.Select(c => c.Identifier), StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>Po výpadku spojení se komponenty pošlou znovu (server mohl mezitím přijít o data).</summary>
    public void ForgetSentComponents() => _sentComponents.Clear();

    // ------------------------------------------------------------------ CPU

    private void CollectCpu(List<ComponentDto> components, List<MetricDto> metrics)
    {
        var name = _platform.CpuName ?? "Procesor";
        components.Add(new ComponentDto(CpuIdentifier, ComponentTypes.Cpu, Truncate(name, 100), ManufacturerOf(name)));

        var now = _platform.ReadCpuTimes();
        if (now is { } current && _lastCpu is { } previous
            && current.Total > previous.Total && current.Idle >= previous.Idle)
        {
            var idleShare = (double)(current.Idle - previous.Idle) / (current.Total - previous.Total);
            metrics.Add(new MetricDto("cpu.usage", Math.Round(Math.Clamp(100 * (1 - idleShare), 0, 100), 1)));
        }
        _lastCpu = now;

        if (_platform.ReadCpuTemperature() is { } temperature)
        {
            metrics.Add(new MetricDto("cpu.temperature", temperature, CpuIdentifier));
        }
    }

    private static string? ManufacturerOf(string cpuName) =>
        cpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase) ? "AMD"
        : cpuName.Contains("Intel", StringComparison.OrdinalIgnoreCase) ? "Intel"
        : cpuName.Contains("Apple", StringComparison.OrdinalIgnoreCase) ? "Apple"
        : cpuName.Contains("ARM", StringComparison.OrdinalIgnoreCase) ? "ARM"
        : null;

    // ----------------------------------------------------------------- GPU

    /// <summary>
    /// Grafiky ze systému (název, VRAM) doplněné o živá data z nvidia-smi.
    /// Identifikátory gpu0, gpu1… podle pořadí, ve kterém je hlásí systém.
    /// </summary>
    private void CollectGpus(List<ComponentDto> components, List<MetricDto> metrics)
    {
        var nvidia = _nvidia.Read().ToList();
        var index = 0;

        void Add(string name, string? manufacturer, ulong? vramTotal, NvidiaGpuStatus? live)
        {
            var id = $"gpu{index++}";
            components.Add(new ComponentDto(id, ComponentTypes.Gpu, Truncate(name, 100), manufacturer));

            if (live?.UsagePercent is { } usage) metrics.Add(new MetricDto("gpu.usage", usage, id));
            if (live?.TemperatureCelsius is { } temp) metrics.Add(new MetricDto("gpu.temperature", temp, id));
            if (live?.MemoryUsedBytes is { } used) metrics.Add(new MetricDto("gpu.vram.used", used, id));
            if ((live?.MemoryTotalBytes ?? vramTotal) is { } total) metrics.Add(new MetricDto("gpu.vram.total", total, id));
            if (live?.PowerWatts is { } power) metrics.Add(new MetricDto("gpu.power", power, id));
        }

        foreach (var gpu in _gpus ?? Array.Empty<GpuInfo>())
        {
            // Spárovat s nvidia-smi podle názvu („NVIDIA GeForce RTX 3050 Laptop GPU“ je v obou).
            var live = nvidia.FirstOrDefault(n => n.Name.Equals(gpu.Name, StringComparison.OrdinalIgnoreCase)
                                                  || gpu.Name.Contains(n.Name, StringComparison.OrdinalIgnoreCase)
                                                  || n.Name.Contains(gpu.Name, StringComparison.OrdinalIgnoreCase));
            if (live is not null) nvidia.Remove(live);
            Add(gpu.Name, gpu.Manufacturer, gpu.VramBytes, live);
        }

        // Karty, které zná jen nvidia-smi (Linux – tam seznam grafik ze systému nečteme).
        foreach (var live in nvidia)
        {
            Add(live.Name, "NVIDIA", null, live);
        }
    }

    // --------------------------------------------------------------- Paměť

    private void CollectMemory(List<MetricDto> metrics)
    {
        if (_platform.ReadMemory() is not { } memory) return;
        metrics.Add(new MetricDto("memory.used", memory.UsedBytes));
        metrics.Add(new MetricDto("memory.total", memory.TotalBytes));
    }

    // --------------------------------------------------------------- Disky

    private void CollectDisks(List<ComponentDto> components, List<MetricDto> metrics)
    {
        // Jeden fyzický svazek bývá připojený víckrát (btrfs subvolumes, APFS) – stejná velikost
        // i volné místo = stejný disk, započítá se jen jednou.
        var seen = new HashSet<(long, long)>();

        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady || !_platform.IncludeDrive(drive)) continue;

                var total = drive.TotalSize;
                var free = drive.TotalFreeSpace;
                if (total <= 0 || !seen.Add((total, free))) continue;

                var id = DiskIdentifier(drive.Name);
                components.Add(new ComponentDto(id, ComponentTypes.Storage, DiskName(drive), Model: drive.DriveFormat));
                metrics.Add(new MetricDto("disk.used", total - free, id));
                metrics.Add(new MetricDto("disk.total", total, id));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Disk se mezitím odpojil nebo k němu nemáme přístup – přeskočit.
            }
        }
    }

    /// <summary>„C:\“ → „disk-c“, „/“ → „disk-root“, „/mnt/data“ → „disk-mnt-data“.</summary>
    private static string DiskIdentifier(string mountPoint)
    {
        if (OperatingSystem.IsWindows()) return "disk-" + Slug(mountPoint);
        return mountPoint == "/" ? "disk-root" : Truncate("disk-" + Slug(mountPoint), 255);
    }

    private static string DiskName(DriveInfo drive)
    {
        if (OperatingSystem.IsWindows())
        {
            var letter = drive.Name.TrimEnd('\\');
            var label = drive.VolumeLabel;
            return Truncate(string.IsNullOrWhiteSpace(label) ? $"Disk {letter}" : $"{label} ({letter})", 100);
        }
        return Truncate(drive.Name == "/" ? "Systémový disk (/)" : drive.Name, 100);
    }

    // ----------------------------------------------------------------- Síť

    private void CollectNetwork(List<ComponentDto> components, List<MetricDto> metrics)
    {
        var timestamp = Stopwatch.GetTimestamp();
        var seconds = _lastNetwork is null ? 0 : Stopwatch.GetElapsedTime(_lastNetworkTimestamp, timestamp).TotalSeconds;
        var current = new Dictionary<string, (long Received, long Sent)>();

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            IPInterfaceStatistics stats;
            try
            {
                if (ni.OperationalStatus != OperationalStatus.Up || !_platform.IncludeNetworkInterface(ni)) continue;
                stats = ni.GetIPStatistics();
            }
            catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException)
            {
                continue;
            }

            var id = Truncate("net-" + Slug(ni.Id), 255);
            current[id] = (stats.BytesReceived, stats.BytesSent);

            var model = !string.IsNullOrWhiteSpace(ni.Description) && ni.Description != ni.Name
                ? Truncate(ni.Description, 100)
                : null;
            components.Add(new ComponentDto(id, ComponentTypes.NetworkAdapter, Truncate(ni.Name, 100), Model: model));

            if (seconds > 0.5 && _lastNetwork!.TryGetValue(id, out var previous))
            {
                var received = stats.BytesReceived - previous.Received;
                var sent = stats.BytesSent - previous.Sent;
                // Záporný rozdíl = čítač se vynuloval (restart adaptéru) – tentokrát nic neposílat.
                if (received >= 0) metrics.Add(new MetricDto("network.receive.rate", Math.Round(received / seconds), id));
                if (sent >= 0) metrics.Add(new MetricDto("network.transmit.rate", Math.Round(sent / seconds), id));
            }
        }

        _lastNetwork = current;
        _lastNetworkTimestamp = timestamp;
    }

    /// <summary>
    /// IP adresa, přes kterou počítač mluví se serverem. UDP „connect“ nic neodesílá,
    /// jen nechá systém vybrat síťovku. Když server běží na stejném PC (localhost),
    /// zkusí se veřejná adresa, aby se v HomeHubu ukázala IP v domácí síti.
    /// </summary>
    private static string? GetLocalIpAddress(string? serverHost)
    {
        foreach (var target in new[] { serverHost, "8.8.8.8" })
        {
            if (string.IsNullOrWhiteSpace(target)) continue;
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Connect(target, 9);
                if (socket.LocalEndPoint is IPEndPoint endpoint && !IPAddress.IsLoopback(endpoint.Address))
                {
                    return endpoint.Address.ToString();
                }
            }
            catch (Exception ex) when (ex is SocketException or ArgumentException)
            {
                // Žádná síť nebo nejde přeložit název – zkusit další možnost.
            }
        }
        return null;
    }

    // ------------------------------------------------------------- Pomocné

    private void Try(string section, Action action)
    {
        try
        {
            action();
            if (_failedSections.Remove(section))
            {
                _logger.LogInformation("Načítání „{Section}“ zase funguje.", section);
            }
        }
        catch (Exception ex)
        {
            if (_failedSections.Add(section))
            {
                _logger.LogWarning(ex, "Nepodařilo se načíst „{Section}“, tato data se nebudou posílat.", section);
            }
        }
    }

    private static string Slug(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        var slug = sb.ToString().Trim('-');
        return slug.Length == 0 ? "x" : slug;
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private static string? TruncateOrNull(string? value, int max) =>
        value is null ? null : Truncate(value, max);
}
