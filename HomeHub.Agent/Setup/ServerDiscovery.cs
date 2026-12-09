using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace HomeHub.Agent.Setup;

/// <summary>
/// Najde HomeHub server v místní síti: pošle UDP broadcast „HOMEHUB_DISCOVER_V1“ na port 5225
/// a server odpoví, na jakém portu běží web. Adresa serveru = odesílatel odpovědi.
/// Odpovědět může i víc serverů (ostrý + vývojový) – proto se vrací seznam.
/// </summary>
public static class ServerDiscovery
{
    public const int Port = 5225;
    private const string Message = "HOMEHUB_DISCOVER_V1";

    /// <summary>
    /// Najde všechny HomeHub servery, které v síti odpoví (např. ostrý server a vývojová verze na notebooku).
    /// Vrátí se po prvním kole, ve kterém někdo odpověděl, nejpozději po <paramref name="timeout"/>.
    /// </summary>
    public static async Task<IReadOnlyList<Uri>> FindAllAsync(TimeSpan timeout, CancellationToken ct)
    {
        using var udp = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
        var payload = Encoding.UTF8.GetBytes(Message);
        var deadline = DateTime.UtcNow + timeout;
        var found = new List<Uri>();

        while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
        {
            foreach (var target in BroadcastAddresses())
            {
                try
                {
                    await udp.SendAsync(payload, new IPEndPoint(target, Port), ct);
                }
                catch (SocketException)
                {
                    // Síťovka bez spojení apod. – zkusit další.
                }
            }

            // 2 s sbírat odpovědi (víc serverů odpoví zhruba současně).
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
            wait.CancelAfter(TimeSpan.FromSeconds(2));
            try
            {
                while (true)
                {
                    var reply = await udp.ReceiveAsync(wait.Token);
                    if (Parse(reply) is { } uri && !found.Contains(uri)) found.Add(uri);
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // Kolo skončilo.
            }
            catch (SocketException)
            {
            }

            if (found.Count > 0) break;
        }
        return found;
    }

    /// <summary>Odpověď serveru: {"service":"HomeHub","scheme":"http","port":5224}</summary>
    private static Uri? Parse(UdpReceiveResult reply)
    {
        try
        {
            using var doc = JsonDocument.Parse(reply.Buffer);
            var root = doc.RootElement;
            if (!root.TryGetProperty("service", out var service) || service.GetString() != "HomeHub") return null;

            var scheme = root.TryGetProperty("scheme", out var s) ? s.GetString() ?? "http" : "http";
            var port = root.TryGetProperty("port", out var p) && p.TryGetInt32(out var number) ? number : 5224;
            return new UriBuilder(scheme, reply.RemoteEndPoint.Address.ToString(), port).Uri;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// 255.255.255.255 + broadcast adresa každé síťovky (např. 192.168.68.255).
    /// Obecný broadcast jde na Windows jen přes jednu síťovku, proto se posílá i na každou zvlášť.
    /// </summary>
    private static IEnumerable<IPAddress> BroadcastAddresses()
    {
        var result = new HashSet<IPAddress> { IPAddress.Broadcast };

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            try
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                foreach (var address in ni.GetIPProperties().UnicastAddresses)
                {
                    if (address.Address.AddressFamily != AddressFamily.InterNetwork || address.IPv4Mask is null) continue;

                    var ip = address.Address.GetAddressBytes();
                    var mask = address.IPv4Mask.GetAddressBytes();
                    if (mask.All(b => b == 0)) continue;

                    var broadcast = new byte[4];
                    for (var i = 0; i < 4; i++) broadcast[i] = (byte)(ip[i] | ~mask[i]);
                    result.Add(new IPAddress(broadcast));
                }
            }
            catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException)
            {
            }
        }
        return result;
    }
}
