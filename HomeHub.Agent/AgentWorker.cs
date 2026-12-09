using System.Net;
using System.Text.Json;
using HomeHub.Agent.Api;
using HomeHub.Agent.Collectors;
using HomeHub.Agent.Setup;
using Microsoft.Extensions.Options;

namespace HomeHub.Agent;

/// <summary>
/// Hlavní smyčka agenta: připojení (ping) → heartbeat každých N sekund.
/// <list type="bullet">
/// <item>Server nejde → zkouší to znovu s rostoucí pauzou (5 s, 10 s, 20 s … max. 5 min)
/// a po 3 neúspěších hledá server v síti (mohl změnit IP).</item>
/// <item>Agent nemá klíč nebo ho server opakovaně odmítá (zařízení smazané, nový klíč, nová databáze)
/// → sám požádá o registraci a čeká na schválení v HomeHubu.</item>
/// </list>
/// </summary>
public sealed class AgentWorker : BackgroundService
{
    private static readonly TimeSpan InvalidKeyDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan DisabledDelay = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ConflictDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan EnrollPollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan NoServerDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan RejectedDelay = TimeSpan.FromHours(1);

    /// <summary>Po kolika neúspěšných pokusech za sebou hledat server znovu v síti (mohl změnit IP).</summary>
    private const int RediscoverAfterFailures = 3;

    /// <summary>Po kolika odmítnutích klíče (401) za sebou se agent zkusí zaregistrovat znovu.</summary>
    private const int ReenrollAfterUnauthorized = 3;

    private readonly HomeHubApiClient _api;
    private readonly MetricsCollector _collector;
    private readonly IOptionsMonitor<AgentOptions> _options;
    private readonly ILogger<AgentWorker> _logger;
    private readonly IDisposable? _optionsChangeSubscription;

    /// <summary>Upozornění od serveru, která už jsme zalogovali (aby se neopakovala každých 15 s).</summary>
    private readonly HashSet<string> _loggedWarnings = new();

    // Mění se i z vlákna, které hlídá konfigurační soubor.
    private volatile int _unauthorizedInRow;
    private volatile bool _enrollmentRejected;

    public AgentWorker(HomeHubApiClient api, MetricsCollector collector, IOptionsMonitor<AgentOptions> options,
        ILogger<AgentWorker> logger)
    {
        _api = api;
        _collector = collector;
        _options = options;
        _logger = logger;

        // Někdo změnil appsettings (ručně, nebo agent sám po registraci / přesunu serveru):
        // od teď platí hodnoty ze souboru a vše se zkusí znovu.
        _optionsChangeSubscription = options.OnChange(_ =>
        {
            _api.ClearOverrides();
            _unauthorizedInRow = 0;
            _enrollmentRejected = false;
        });
    }

    public override void Dispose()
    {
        _optionsChangeSubscription?.Dispose();
        base.Dispose();
    }

    /// <summary>Chybí klíč, nebo ho server opakovaně odmítá → je potřeba registrace.</summary>
    private bool NeedsEnrollment =>
        string.IsNullOrWhiteSpace(_api.CurrentApiKey) || _unauthorizedInRow >= ReenrollAfterUnauthorized;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("HomeHub Agent {Version} – {Os} ({Arch})",
            MetricsCollector.AgentVersion, _collector.OsName, MetricsCollector.Architecture);

        _collector.Prime();

        var interval = ToInterval(_options.CurrentValue.IntervalSeconds);
        var connected = false;
        var failures = 0;
        var nextComponentsAtUtc = DateTime.MinValue;

        while (!stoppingToken.IsCancellationRequested)
        {
            // --- Registrace (nový počítač, smazané zařízení, nový klíč…)
            if (NeedsEnrollment)
            {
                if (_enrollmentRejected)
                {
                    await DelayAsync(RejectedDelay, stoppingToken);
                    continue;
                }

                if (await EnrollAsync(stoppingToken))
                {
                    connected = false;
                    failures = 0;
                }
                continue;
            }

            var serverUri = _api.CurrentServer;
            if (serverUri is null)
            {
                // Klíč máme, ale adresu ne (někdo ji smazal) – najít server v síti.
                if (!await TryRediscoverAsync(null, stoppingToken)) await DelayAsync(NoServerDelay, stoppingToken);
                continue;
            }

            var options = _options.CurrentValue;
            TimeSpan delay;

            try
            {
                if (!connected)
                {
                    var ping = await _api.PingAsync(stoppingToken);
                    _logger.LogInformation("Připojeno k {Server} jako zařízení „{Device}“ (ID {DeviceId}).",
                        serverUri, ping.DeviceName, ping.DeviceId);

                    interval = ToInterval(ping.HeartbeatIntervalSeconds);
                    connected = true;
                    _collector.ForgetSentComponents();
                    nextComponentsAtUtc = DateTime.MinValue;
                }

                var includeComponents = DateTime.UtcNow >= nextComponentsAtUtc;
                var request = _collector.Collect(includeComponents, serverUri.Host);
                var response = await _api.SendHeartbeatAsync(request, stoppingToken);

                _collector.MarkSent(request);
                if (includeComponents)
                {
                    nextComponentsAtUtc = DateTime.UtcNow.AddMinutes(Math.Max(1, options.ComponentsRefreshMinutes));
                }

                if (failures > 0)
                {
                    _logger.LogInformation("Spojení se serverem obnoveno po {Failures} neúspěšných pokusech.", failures);
                }
                failures = 0;
                _unauthorizedInRow = 0;

                LogServerWarnings(response.Warnings);
                _logger.LogDebug("Heartbeat odeslán: {Accepted} metrik, komponenty: {Components}.",
                    response.AcceptedMetrics, request.Components?.Count ?? 0);

                interval = ToInterval(response.HeartbeatIntervalSeconds);
                delay = interval;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (AgentApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
            {
                connected = false;
                failures++;
                _unauthorizedInRow++;
                delay = InvalidKeyDelay;
                _logger.LogError("Server odmítl API klíč ({Message}). Pokus {Attempt}/{Max} – pak agent požádá o novou registraci.",
                    ex.Message, _unauthorizedInRow, ReenrollAfterUnauthorized);
                if (NeedsEnrollment) delay = TimeSpan.Zero;
            }
            catch (AgentApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
            {
                connected = false;
                failures++;
                delay = DisabledDelay;
                _logger.LogWarning("Zařízení nebo agent je v HomeHubu deaktivovaný. Další pokus za {Delay} min.",
                    delay.TotalMinutes);
            }
            catch (AgentApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                // Souběžný zápis na serveru – stačí to za chvíli zkusit znovu.
                delay = ConflictDelay;
                _logger.LogDebug("Server vrátil 409 Conflict, opakuji za {Delay} s.", delay.TotalSeconds);
            }
            catch (AgentApiException ex) when (ex.StatusCode == HttpStatusCode.Locked)
            {
                // Stejný klíč právě používá jiný počítač (zkopírovaný appsettings.Local.json).
                connected = false;
                failures++;
                delay = RetryDelay(failures, options);
                _logger.LogError("{Message} Další pokus za {Delay} s.", ex.Message, (int)delay.TotalSeconds);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or AgentApiException
                                           or JsonException or UriFormatException)
            {
                // Server neběží, síť je dole, timeout, chyba 5xx…
                connected = false;
                failures++;
                delay = RetryDelay(failures, options);
                _logger.LogWarning("Server {Server} není dostupný ({Error}). Pokus č. {Attempt}, další za {Delay} s.",
                    serverUri, Describe(ex), failures, (int)delay.TotalSeconds);

                if (failures >= RediscoverAfterFailures && await TryRediscoverAsync(serverUri, stoppingToken))
                {
                    delay = TimeSpan.FromSeconds(1); // hned se připojit na novou adresu
                }
            }

            await DelayAsync(delay, stoppingToken);
        }

        _logger.LogInformation("HomeHub Agent se ukončuje.");
    }

    // ------------------------------------------------------------------ Registrace

    /// <summary>
    /// Požádá server o registraci a čeká, až ji uživatel schválí na stránce Zařízení.
    /// Po schválení uloží adresu serveru a nový klíč do appsettings.Local.json.
    /// </summary>
    /// <returns>true = agent má nový klíč a může posílat data.</returns>
    private async Task<bool> EnrollAsync(CancellationToken ct)
    {
        var server = _api.CurrentServer;
        if (server is null)
        {
            _logger.LogInformation("Hledám HomeHub server v síti…");
            var found = await FindServersAsync(ct);
            if (found.Count == 0)
            {
                _logger.LogWarning("HomeHub server v síti nenalezen (běží? je povolený UDP port 5225?). Další pokus za minutu.");
                await DelayAsync(NoServerDelay, ct);
                return false;
            }
            if (found.Count > 1)
            {
                _logger.LogWarning("V síti je víc HomeHub serverů ({Servers}), registruji se u {Server}. " +
                                   "Jiný server nastavíš v „Agent:ServerUrl“ nebo příkazem „setup“.",
                    string.Join(", ", found), found[0]);
            }
            server = found[0];
        }

        var request = new EnrollRequest(Guid.NewGuid(), Dns.GetHostName(), _collector.OsName,
            MetricsCollector.Architecture, MetricsCollector.AgentVersion);
        _logger.LogWarning("Agent není připojený k HomeHubu. Schval počítač „{Host}“ na stránce Zařízení: {Url}",
            request.Hostname, new Uri(server, "Devices"));

        var failures = 0;
        while (!ct.IsCancellationRequested && NeedsEnrollment)
        {
            try
            {
                var response = await _api.EnrollAsync(server, request, ct);
                failures = 0;

                if (response.Status == EnrollResponse.Approved && !string.IsNullOrEmpty(response.ApiKey))
                {
                    _api.ServerOverride = server;
                    _api.ApiKeyOverride = response.ApiKey;
                    _unauthorizedInRow = 0;
                    try
                    {
                        LocalConfig.Save(server.ToString().TrimEnd('/'), response.ApiKey);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        _logger.LogWarning("Klíč se nepodařilo uložit ({Message}) – platí jen do restartu agenta.", ex.Message);
                    }

                    _logger.LogInformation("Schváleno jako zařízení „{Device}“ (ID {DeviceId}).", response.DeviceName, response.DeviceId);
                    return true;
                }

                if (response.Status == EnrollResponse.Rejected)
                {
                    _enrollmentRejected = true;
                    _logger.LogWarning("Registrace byla v HomeHubu odmítnuta. Agent se odmlčí – pro nový pokus ho restartuj " +
                                       "nebo spusť příkaz „setup“.");
                    return false;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return false;
            }
            catch (AgentApiException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
            {
                _logger.LogWarning("Server má automatickou registraci vypnutou (Nastavení). Další pokus za {Delay} min.",
                    DisabledDelay.TotalMinutes);
                await DelayAsync(DisabledDelay, ct);
                return false;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or AgentApiException or JsonException)
            {
                failures++;
                _logger.LogDebug("Registrace: server {Server} neodpovídá ({Error}).", server, Describe(ex));

                // Server se možná přestěhoval – když adresa nepochází z nastavení, hledat znovu.
                if (failures >= RediscoverAfterFailures && _api.CurrentServer is null) return false;
            }

            await DelayAsync(EnrollPollInterval, ct);
        }
        return false;
    }

    // ------------------------------------------------------------- Hledání serveru

    /// <summary>
    /// Server dlouho neodpovídá – možná dostal jinou IP adresu nebo se přestěhoval na jiný počítač.
    /// Prohledá místní síť a přejde jen na server, který <b>přijme náš klíč</b> – v síti může běžet
    /// i jiný HomeHub (např. vývojová verze v Rideru), ke kterému agent nepatří.
    /// </summary>
    private async Task<bool> TryRediscoverAsync(Uri? current, CancellationToken ct)
    {
        foreach (var candidate in await FindServersAsync(ct))
        {
            if (current is not null && SameServer(candidate, current)) continue;

            try
            {
                await _api.PingAsync(ct, candidate);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or AgentApiException or JsonException)
            {
                _logger.LogDebug("Server {Candidate} náš klíč nepřijal nebo neodpovídá ({Error}).", candidate, Describe(ex));
                continue;
            }

            _logger.LogInformation("HomeHub nalezen v síti na nové adrese {New} (dřív {Old}).", candidate,
                current?.ToString() ?? "—");
            _api.ServerOverride = candidate;
            try
            {
                LocalConfig.SaveServerUrl(candidate.ToString().TrimEnd('/'));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Agent poběží s novou adresou aspoň do restartu.
                _logger.LogWarning("Novou adresu serveru se nepodařilo uložit ({Message}).", ex.Message);
            }
            return true;
        }
        return false;
    }

    private async Task<IReadOnlyList<Uri>> FindServersAsync(CancellationToken ct)
    {
        try
        {
            return await ServerDiscovery.FindAllAsync(TimeSpan.FromSeconds(5), ct);
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or InvalidOperationException)
        {
            _logger.LogDebug(ex, "Hledání serveru v síti selhalo.");
            return Array.Empty<Uri>();
        }
    }

    private static bool SameServer(Uri a, Uri b) =>
        a.Scheme == b.Scheme && a.Port == b.Port && string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------------ Pomocné

    private void LogServerWarnings(IEnumerable<string> warnings)
    {
        foreach (var warning in warnings)
        {
            if (_loggedWarnings.Add(warning))
            {
                _logger.LogWarning("Server: {Warning}", warning);
            }
        }
    }

    /// <summary>Exponenciální čekání: 5, 10, 20, 40 … s, nejvýš MaxRetryDelaySeconds.</summary>
    private static TimeSpan RetryDelay(int failures, AgentOptions options)
    {
        var max = Math.Clamp(options.MaxRetryDelaySeconds, 5, 3600);
        var seconds = 5 * Math.Pow(2, Math.Min(failures - 1, 10));
        return TimeSpan.FromSeconds(Math.Min(seconds, max));
    }

    private static TimeSpan ToInterval(int seconds) => TimeSpan.FromSeconds(Math.Clamp(seconds, 5, 3600));

    private static string Describe(Exception ex) => ex switch
    {
        TaskCanceledException => "vypršel časový limit",
        HttpRequestException { InnerException: { } inner } => inner.Message,
        _ => ex.Message
    };

    private static async Task DelayAsync(TimeSpan delay, CancellationToken ct)
    {
        if (delay <= TimeSpan.Zero) return;
        try
        {
            await Task.Delay(delay, ct);
        }
        catch (OperationCanceledException)
        {
            // Agent se vypíná.
        }
    }
}
