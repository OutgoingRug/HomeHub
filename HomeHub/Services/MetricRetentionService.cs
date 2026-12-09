using HomeHub.Data;
using HomeHub.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HomeHub.Services;

/// <summary>
/// Maže staré naměřené hodnoty, aby databáze nerostla donekonečna.
/// Každý heartbeat uloží řádek za každou metriku (desítky řádků každých 15 s na počítač),
/// takže bez úklidu by tabulka DeviceMetricSamples rostla o stovky MB měsíčně.
/// Hodnoty patřící k tiskové úloze (PrintJobId) se nemažou – jsou součástí historie tisků.
/// </summary>
public class MetricRetentionService : BackgroundService
{
    private const int BatchSize = 5000;

    private readonly IServiceScopeFactory _scopes;
    private readonly IOptionsMonitor<DeviceMonitoringOptions> _optionsMonitor;

    /// <summary>Aktuální nastavení – změny ze stránky Nastavení se projeví hned.</summary>
    private DeviceMonitoringOptions _options => _optionsMonitor.CurrentValue;
    private readonly TimeProvider _time;
    private readonly ILogger<MetricRetentionService> _logger;

    public MetricRetentionService(IServiceScopeFactory scopes, IOptionsMonitor<DeviceMonitoringOptions> options,
        TimeProvider time, ILogger<MetricRetentionService> logger)
    {
        _scopes = scopes;
        _optionsMonitor = options;
        _time = time;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Nezdržovat start aplikace.
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                // Nastavení se čte pokaždé znovu – změny ze stránky Nastavení platí od dalšího kola.
                var interval = TimeSpan.FromMinutes(Math.Max(5, _options.RetentionCleanupIntervalMinutes));
                try
                {
                    if (_options.MetricRetentionDays > 0) await CleanupAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Mazání starých metrik selhalo, zkusím to znovu za {Minutes} min.", interval.TotalMinutes);
                }

                await Task.Delay(interval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Aplikace se vypíná.
        }
    }

    private async Task CleanupAsync(CancellationToken ct)
    {
        var cutoff = _time.GetUtcNow().UtcDateTime.AddDays(-_options.MetricRetentionDays);

        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HomeHubDbContext>();

        // Po dávkách, aby jedno velké DELETE nezamklo tabulku na dlouho.
        var total = 0;
        var deleted = 0;
        do
        {
            var ids = await db.DeviceMetricSamples
                .Where(s => s.RecordedAtUtc < cutoff && s.PrintJobId == null)
                .OrderBy(s => s.Id)
                .Select(s => s.Id)
                .Take(BatchSize)
                .ToListAsync(ct);
            if (ids.Count == 0) break;

            deleted = await db.DeviceMetricSamples.Where(s => ids.Contains(s.Id)).ExecuteDeleteAsync(ct);
            total += deleted;
        } while (deleted == BatchSize && !ct.IsCancellationRequested);

        if (total > 0)
        {
            _logger.LogInformation("Smazáno {Count} naměřených hodnot starších než {Days} dní.", total, _options.MetricRetentionDays);
        }
    }
}
