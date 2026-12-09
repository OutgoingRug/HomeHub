using System.ComponentModel;
using System.Globalization;
using HomeHub.Agent.Platforms;
using Microsoft.Extensions.Options;

namespace HomeHub.Agent.Collectors;

/// <summary>Aktuální stav jedné NVIDIA karty.</summary>
public sealed record NvidiaGpuStatus(
    string Name,
    double? UsagePercent,
    double? TemperatureCelsius,
    ulong? MemoryUsedBytes,
    ulong? MemoryTotalBytes,
    double? PowerWatts);

/// <summary>
/// Vytížení, teplota a VRAM NVIDIA karet přes nástroj <c>nvidia-smi</c>, který se instaluje
/// s ovladačem NVIDIA na Windows i Linuxu. Funguje bez administrátorských práv.
/// Pro AMD a Intel grafiky takový nástroj standardně není – u nich se posílá jen název a VRAM.
/// </summary>
public sealed class NvidiaSmi
{
    private const string Query = "name,utilization.gpu,temperature.gpu,memory.used,memory.total,power.draw";

    private readonly ILogger<NvidiaSmi> _logger;
    private readonly IOptionsMonitor<AgentOptions> _options;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>Po zjištění, že nvidia-smi na počítači není, se už nezkouší.</summary>
    private bool _unavailable;

    /// <summary>Chyba se zaloguje jen jednou, ne každých 15 s.</summary>
    private bool _failureLogged;

    public NvidiaSmi(ILogger<NvidiaSmi> logger, IOptionsMonitor<AgentOptions> options)
    {
        _logger = logger;
        _options = options;
    }

    public IReadOnlyList<NvidiaGpuStatus> Read()
    {
        if (_unavailable || !_options.CurrentValue.ReadNvidiaGpu) return Array.Empty<NvidiaGpuStatus>();

        string? output;
        try
        {
            output = ProcessRunner.Run("nvidia-smi", $"--query-gpu={Query} --format=csv,noheader,nounits", Timeout);
        }
        catch (Win32Exception)
        {
            // Program neexistuje – počítač nemá NVIDIA kartu (nebo ovladač).
            _unavailable = true;
            _logger.LogInformation("nvidia-smi nenalezeno – údaje o vytížení GPU se nebudou posílat.");
            return Array.Empty<NvidiaGpuStatus>();
        }

        if (output is null)
        {
            // Zaseknutý nebo chybující ovladač – tentokrát bez GPU, příště se to zkusí znovu.
            if (!_failureLogged)
            {
                _failureLogged = true;
                _logger.LogWarning("nvidia-smi neodpověděl do {Seconds} s nebo skončil chybou – GPU data se teď nepošlou.",
                    Timeout.TotalSeconds);
            }
            return Array.Empty<NvidiaGpuStatus>();
        }
        _failureLogged = false;

        // Řádek: "NVIDIA GeForce RTX 3050 Laptop GPU, 12, 48, 512, 4096, 9.85"
        var result = new List<NvidiaGpuStatus>();
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var p = line.Split(',', StringSplitOptions.TrimEntries);
            if (p.Length < 6) continue;
            result.Add(new NvidiaGpuStatus(
                p[0],
                Number(p[1]),
                Number(p[2]),
                Number(p[3]) is { } used ? (ulong)(used * 1024 * 1024) : null,   // MiB → B
                Number(p[4]) is { } total ? (ulong)(total * 1024 * 1024) : null,
                Number(p[5])));
        }
        return result;
    }

    /// <summary>nvidia-smi vrací „[N/A]“, když údaj karta nepodporuje (např. příkon u notebooků).</summary>
    private static double? Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
}
