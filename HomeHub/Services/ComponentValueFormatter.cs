using System.Globalization;
using HomeHub.Models.Devices;
using HomeHub.Models.Metrics;

namespace HomeHub.Services;

/// <summary>Jedna naměřená hodnota z posledního heartbeatu.</summary>
public record ComponentSample(long ComponentId, ComponentType ComponentType, string Key, decimal? Numeric);

/// <summary>
/// Krátký text do sloupce „Aktuálně“ v tabulce komponent – podle typu komponenty:
/// disk → zaplnění, CPU / grafika → teplota, síťovka → rychlost.
/// Vytížení (CPU, RAM, GPU) se ukazuje v ukazatelích nahoře, tady se neopakuje.
/// </summary>
public static class ComponentValueFormatter
{
    private static readonly CultureInfo Cs = CultureInfo.GetCultureInfo("cs-CZ");

    public static string Format(ComponentType type, IEnumerable<ComponentSample> samples)
    {
        var values = samples
            .Where(s => s.Numeric.HasValue)
            .GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Numeric!.Value, StringComparer.OrdinalIgnoreCase);

        decimal? N(string key) => values.TryGetValue(key, out var v) ? v : null;

        return type switch
        {
            ComponentType.Storage => Fill(N(MetricKeys.DiskUsed), N(MetricKeys.DiskTotal)),
            ComponentType.Memory => Fill(N(MetricKeys.MemoryUsed), N(MetricKeys.MemoryTotal)),
            ComponentType.NetworkAdapter => Network(N("network.receive.rate"), N("network.transmit.rate")),
            ComponentType.Fan => (N("fan.speed") ?? N("gpu.fan.speed")) is { } rpm ? $"{Number(rpm)} RPM" : "",
            ComponentType.Cpu or ComponentType.Gpu or ComponentType.Sensor or ComponentType.Motherboard => Temperature(values),
            _ => ""
        };
    }

    /// <summary>„44 % zaplněno (412 GB / 931 GB)“</summary>
    private static string Fill(decimal? used, decimal? total) =>
        used is { } u && total is { } t && t > 0
            ? $"{Number(u / t * 100)} % zaplněno ({Bytes(u)} / {Bytes(t)})"
            : "";

    /// <summary>„↓ 1,2 MB/s · ↑ 80 KB/s“</summary>
    private static string Network(decimal? received, decimal? sent)
    {
        var parts = new List<string>();
        if (received is { } rx) parts.Add($"↓ {Bytes(rx)}/s");
        if (sent is { } tx) parts.Add($"↑ {Bytes(tx)}/s");
        return string.Join(" · ", parts);
    }

    /// <summary>Teplota – „52 °C“ (cpu.temperature, gpu.temperature, případně jiný *.temperature).</summary>
    private static string Temperature(Dictionary<string, decimal> values)
    {
        var temperature = values
            .Where(kv => kv.Key.EndsWith(".temperature", StringComparison.OrdinalIgnoreCase))
            .Select(kv => (decimal?)kv.Value)
            .FirstOrDefault();
        return temperature is { } t ? $"{Number(t)} °C" : "";
    }

    private static string Bytes(decimal value) => DisplayExtensions.FormatBytes((long)value);

    private static string Number(decimal value) => value.ToString("0", Cs);
}
