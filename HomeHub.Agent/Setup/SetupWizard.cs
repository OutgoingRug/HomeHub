using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HomeHub.Agent.Api;
using HomeHub.Agent.Collectors;
using HomeHub.Agent.Platforms;
using Microsoft.Extensions.Hosting.Systemd;
using Microsoft.Extensions.Hosting.WindowsServices;

namespace HomeHub.Agent.Setup;

public enum SetupResult
{
    /// <summary>Nastavení hotové, agent má běžet v tomto okně.</summary>
    RunAgent,

    /// <summary>Agent se nainstaloval jako služba, nebo se nastavení nepovedlo – ukončit.</summary>
    Exit
}

/// <summary>
/// Průvodce prvním spuštěním v terminálu:
/// 1) najde HomeHub v síti, 2) zaregistruje počítač, 3) počká na schválení v HomeHubu,
/// 4) uloží klíč do appsettings.Local.json, 5) nabídne instalaci jako služby.
/// </summary>
public static class SetupWizard
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(3);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Běží agent v terminálu, kde se dá ptát uživatele? (ne jako služba)</summary>
    public static bool IsInteractive =>
        Environment.UserInteractive
        && !Console.IsInputRedirected
        && !(OperatingSystem.IsWindows() && WindowsServiceHelpers.IsWindowsService())
        && !SystemdHelpers.IsSystemdService();

    public static async Task<SetupResult> RunAsync(AgentOptions options, CancellationToken ct)
    {
        var platform = PlatformInfo.Create();
        var hostname = Dns.GetHostName();

        Console.WriteLine();
        Console.WriteLine($"HomeHub Agent {MetricsCollector.AgentVersion} – připojení počítače „{hostname}“ k HomeHubu");
        Console.WriteLine(new string('─', 60));

        // 1) Server
        var server = await FindServerAsync(options, ct);
        if (server is null) return SetupResult.Exit;

        // 2) + 3) Registrace a čekání na schválení
        var approved = await EnrollAsync(server, new EnrollRequest(
            Guid.NewGuid(), hostname, platform.OsName, MetricsCollector.Architecture, MetricsCollector.AgentVersion), ct);
        if (approved is null) return SetupResult.Exit;

        // 4) Uložit
        LocalConfig.Save(server.ToString().TrimEnd('/'), approved.ApiKey!);
        Console.WriteLine();
        Console.WriteLine($"✔ Schváleno jako zařízení „{approved.DeviceName}“ (ID {approved.DeviceId}).");
        Console.WriteLine($"  Nastavení je uložené v {LocalConfig.FilePath}");
        Console.WriteLine();

        // 5) Služba
        if (Ask("Nainstalovat agenta jako službu, aby běžel automaticky po každém startu počítače?", defaultYes: true))
        {
            if (ServiceInstaller.InstallWithElevation())
            {
                Console.WriteLine("Hotovo – agent běží na pozadí. Toto okno můžeš zavřít.");
                return SetupResult.Exit;
            }

            Console.WriteLine("Službu se nepodařilo nainstalovat. Můžeš to zkusit později příkazem „install“.");
        }

        Console.WriteLine();
        Console.WriteLine("Agent teď poběží v tomto okně. Ukončíš ho Ctrl+C.");
        Console.WriteLine();
        return SetupResult.RunAgent;
    }

    // ------------------------------------------------------------ 1) Server

    private static async Task<Uri?> FindServerAsync(AgentOptions options, CancellationToken ct)
    {
        // Adresa zadaná ručně v appsettings má přednost.
        if (TryParseServer(options.ServerUrl, out var configured))
        {
            Console.WriteLine($"Server z nastavení: {configured}");
            return configured;
        }

        while (!ct.IsCancellationRequested)
        {
            Console.Write("Hledám HomeHub server v síti… ");
            var found = await ServerDiscovery.FindAllAsync(TimeSpan.FromSeconds(10), ct);
            if (found.Count == 1)
            {
                Console.WriteLine($"nalezen: {found[0]}");
                return found[0];
            }
            if (found.Count > 1)
            {
                // Typicky ostrý server + vývojová verze spuštěná v Rideru.
                Console.WriteLine($"nalezeno {found.Count}:");
                for (var i = 0; i < found.Count; i++) Console.WriteLine($"  {i + 1}) {found[i]}");
                while (true)
                {
                    Console.Write($"Ke kterému se připojit? [1–{found.Count}] ");
                    var answer = Console.ReadLine();
                    if (answer is null) return null;
                    if (int.TryParse(answer.Trim(), out var choice) && choice >= 1 && choice <= found.Count)
                    {
                        return found[choice - 1];
                    }
                }
            }

            Console.WriteLine("nenalezen.");
            Console.WriteLine("  Běží server? Je na serveru ve firewallu povolený UDP port 5225?");
            Console.Write("Zadej adresu serveru ručně (např. http://192.168.1.10:5224), nebo Enter pro nové hledání: ");

            var input = Console.ReadLine();
            if (input is null) return null; // konec vstupu
            if (TryParseServer(input, out var manual)) return manual;
            if (!string.IsNullOrWhiteSpace(input)) Console.WriteLine("  To není platná adresa.");
        }
        return null;
    }

    private static bool TryParseServer(string? text, out Uri uri)
    {
        text = text?.Trim();
        if (!string.IsNullOrEmpty(text) && !text.Contains("://")) text = "http://" + text;

        if (Uri.TryCreate(text, UriKind.Absolute, out var parsed) && parsed.Scheme is "http" or "https")
        {
            uri = parsed;
            return true;
        }
        uri = null!;
        return false;
    }

    // ---------------------------------------------- 2) + 3) Registrace

    private static async Task<EnrollResponse?> EnrollAsync(Uri server, EnrollRequest request, CancellationToken ct)
    {
        using var http = new HttpClient { BaseAddress = server, Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"HomeHub-Agent/{MetricsCollector.AgentVersion}");

        var announced = false;
        var offline = false;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var response = await http.PostAsJsonAsync("api/agent/enroll", request, Json, ct);

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    Console.WriteLine();
                    Console.WriteLine("Server má automatickou registraci vypnutou (DeviceMonitoring:EnableEnrollment).");
                    Console.WriteLine("Přidej zařízení v HomeHubu ručně a klíč vlož do appsettings.Local.json.");
                    return null;
                }

                if (response.IsSuccessStatusCode)
                {
                    offline = false;
                    var result = await response.Content.ReadFromJsonAsync<EnrollResponse>(Json, ct);

                    switch (result?.Status)
                    {
                        case EnrollResponse.Approved when !string.IsNullOrEmpty(result.ApiKey):
                            return result;

                        case EnrollResponse.Rejected:
                            Console.WriteLine();
                            Console.WriteLine("✖ Registrace byla v HomeHubu odmítnuta.");
                            return null;

                        case EnrollResponse.Pending when !announced:
                            announced = true;
                            Console.WriteLine();
                            Console.WriteLine($"Teď otevři HomeHub → Zařízení ({new Uri(server, "Devices")})");
                            Console.WriteLine($"a schval nový počítač „{request.Hostname}“.");
                            Console.Write("Čekám na schválení (Ctrl+C = zrušit) ");
                            break;
                    }
                }

                if (announced) Console.Write(".");
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                                           || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                if (!offline)
                {
                    offline = true;
                    Console.WriteLine();
                    Console.WriteLine($"Server {server} neodpovídá ({ex.Message}). Zkouším to znovu…");
                }
            }

            try
            {
                await Task.Delay(PollInterval, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        Console.WriteLine();
        Console.WriteLine("Nastavení zrušeno.");
        return null;
    }

    // ------------------------------------------------------------ Pomocné

    private static bool Ask(string question, bool defaultYes)
    {
        while (true)
        {
            Console.Write($"{question} [{(defaultYes ? "A/n" : "a/N")}] ");
            var answer = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(answer)) return defaultYes;
            if (answer is "a" or "ano" or "y" or "yes") return true;
            if (answer is "n" or "ne" or "no") return false;
        }
    }
}
