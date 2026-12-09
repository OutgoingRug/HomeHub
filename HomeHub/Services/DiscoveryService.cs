using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using HomeHub.Models;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Options;

namespace HomeHub.Services;

/// <summary>
/// Odpovídá agentům, kteří hledají server v místní síti.
/// Agent pošle UDP broadcast „HOMEHUB_DISCOVER_V1“ na port 5225,
/// server odpoví JSONem s portem webu: <c>{"service":"HomeHub","scheme":"http","port":5224}</c>.
/// Adresu serveru si agent vezme z odesílatele odpovědi.
/// </summary>
public class DiscoveryService : BackgroundService
{
    public const string DiscoverMessage = "HOMEHUB_DISCOVER_V1";

    /// <summary>Port, na kterém discovery skutečně poslouchá (null = neběží). Pro stránku Nastavení.</summary>
    public static int? ListeningPort { get; private set; }

    private readonly IOptionsMonitor<DeviceMonitoringOptions> _optionsMonitor;

    /// <summary>Aktuální nastavení – změny ze stránky Nastavení se projeví hned.</summary>
    private DeviceMonitoringOptions _options => _optionsMonitor.CurrentValue;
    private readonly IServer _server;
    private readonly ILogger<DiscoveryService> _logger;

    public DiscoveryService(IOptionsMonitor<DeviceMonitoringOptions> options, IServer server, ILogger<DiscoveryService> logger)
    {
        _optionsMonitor = options;
        _server = server;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Port se čte jen při startu – jeho změna v Nastavení vyžaduje restart serveru.
        // Zapnutí / vypnutí funguje hned (kontroluje se u každého dotazu).
        UdpClient udp;
        try
        {
            udp = new UdpClient(new IPEndPoint(IPAddress.Any, _options.DiscoveryPort));
        }
        catch (SocketException ex)
        {
            _logger.LogWarning(ex, "Discovery: port UDP {Port} nejde otevřít, agenti server nenajdou automaticky.",
                _options.DiscoveryPort);
            return;
        }

        using (udp)
        {
            _logger.LogInformation("Discovery: čekám na agenty na UDP portu {Port}.", _options.DiscoveryPort);
            ListeningPort = _options.DiscoveryPort;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var request = await udp.ReceiveAsync(stoppingToken);
                    if (Encoding.UTF8.GetString(request.Buffer).Trim() != DiscoverMessage) continue;
                    if (!_options.EnableDiscovery) continue; // vypnuto v Nastavení

                    var (scheme, port) = GetHttpEndpoint();
                    var reply = JsonSerializer.SerializeToUtf8Bytes(new { service = "HomeHub", scheme, port });
                    await udp.SendAsync(reply, request.RemoteEndPoint, stoppingToken);

                    _logger.LogDebug("Discovery: odpověď pro {Remote}.", request.RemoteEndPoint);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (SocketException ex)
                {
                    // Např. ICMP „port unreachable“ od předchozího odesílatele – pokračovat.
                    _logger.LogDebug(ex, "Discovery: chyba socketu.");
                }
            }
        }
    }

    /// <summary>Port, na kterém běží web (z adres Kestrelu). Přednost má http.</summary>
    private (string Scheme, int Port) GetHttpEndpoint()
    {
        var addresses = _server.Features.Get<IServerAddressesFeature>()?.Addresses ?? Array.Empty<string>();
        var parsed = addresses
            .Select(a => a.Replace("://*", "://localhost").Replace("://+", "://localhost").Replace("://[::]", "://localhost"))
            .Select(a => Uri.TryCreate(a, UriKind.Absolute, out var uri) ? uri : null)
            .OfType<Uri>()
            .OrderBy(u => u.Scheme == "http" ? 0 : 1)
            .ToList();

        return parsed.Count > 0 ? (parsed[0].Scheme, parsed[0].Port) : ("http", 5224);
    }
}
