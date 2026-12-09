namespace HomeHub.Models.Metrics;

/// <summary>
/// Klíče metrik, které aplikace používá v kódu, a výchozí obsah tabulky MetricDefinitions.
/// </summary>
public static class MetricKeys
{
    public const string CpuUsage = "cpu.usage";
    public const string MemoryUsed = "memory.used";
    public const string MemoryTotal = "memory.total";
    public const string DiskUsed = "disk.used";
    public const string DiskTotal = "disk.total";
    public const string SystemUptime = "system.uptime";
    public const string GpuUsage = "gpu.usage";
    public const string GpuMemoryUsed = "gpu.vram.used";
    public const string GpuMemoryTotal = "gpu.vram.total";

    /// <summary>Výchozí metriky – vkládají se do databáze migrací (HasData). Id se nesmí měnit.</summary>
    public static readonly MetricDefinition[] Seed =
    {
        Def(1, "cpu.usage", "CPU Usage", MetricCategory.Usage, "%"),
        Def(2, "cpu.temperature", "CPU Temperature", MetricCategory.Temperature, "°C"),
        Def(3, "cpu.clock", "CPU Clock", MetricCategory.Frequency, "MHz"),
        Def(4, "gpu.usage", "GPU Usage", MetricCategory.Usage, "%"),
        Def(5, "gpu.temperature", "GPU Temperature", MetricCategory.Temperature, "°C"),
        Def(6, "gpu.vram.used", "GPU VRAM Usage", MetricCategory.Capacity, "B"),
        Def(7, "gpu.fan.speed", "GPU Fan Speed", MetricCategory.Speed, "RPM"),
        Def(8, "gpu.power", "GPU Power Consumption", MetricCategory.Power, "W"),
        Def(9, "disk.read.rate", "Disk Read Speed", MetricCategory.Throughput, "B/s"),
        Def(10, "disk.write.rate", "Disk Write Speed", MetricCategory.Throughput, "B/s"),
        Def(11, "network.receive.rate", "Network Download", MetricCategory.Throughput, "B/s"),
        Def(12, "network.transmit.rate", "Network Upload", MetricCategory.Throughput, "B/s"),
        Def(13, "memory.used", "Memory Usage", MetricCategory.Capacity, "B"),
        Def(14, "fan.speed", "Fan Speed", MetricCategory.Speed, "RPM"),
        Def(15, "memory.total", "Memory Total", MetricCategory.Capacity, "B"),
        Def(16, "disk.used", "Disk Used", MetricCategory.Capacity, "B"),
        Def(17, "disk.total", "Disk Total", MetricCategory.Capacity, "B"),
        Def(18, "gpu.vram.total", "GPU VRAM Total", MetricCategory.Capacity, "B"),
        Def(19, "system.uptime", "System Uptime", MetricCategory.Other, "s"),
    };

    private static MetricDefinition Def(int id, string key, string name, MetricCategory category, string? unit,
        MetricValueType type = MetricValueType.Numeric) => new()
    {
        Id = id,
        Key = key,
        DisplayName = name,
        Category = category,
        Unit = unit,
        ValueType = type
    };
}
