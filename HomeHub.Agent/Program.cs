using System.Text;
using HomeHub.Agent;
using HomeHub.Agent.Api;
using HomeHub.Agent.Collectors;
using HomeHub.Agent.Platforms;
using HomeHub.Agent.Setup;
using Microsoft.Extensions.Options;

// Příkazy:
//   HomeHub.Agent              – běh agenta (při prvním spuštění v terminálu průvodce připojením)
//   HomeHub.Agent setup        – znovu projít průvodce (nový klíč / jiný server)
//   HomeHub.Agent install      – nainstalovat jako službu (jako správce / sudo)
//   HomeHub.Agent uninstall    – odinstalovat službu
var command = args.FirstOrDefault()?.Trim().ToLowerInvariant();

try
{
    Console.OutputEncoding = Encoding.UTF8; // čeština v konzoli Windows
}
catch (IOException)
{
    // Žádná konzole (služba) – nevadí.
}

switch (command)
{
    case "install":
        return ServiceInstaller.Install(pauseAtEnd: args.Contains("--pause"));
    case "uninstall":
        return ServiceInstaller.Uninstall();
}

// Konfigurace se vždy hledá vedle spustitelného souboru – i když agent běží jako služba
// (služba Windows má jako pracovní složku C:\Windows\System32).
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args.Where(a => a is not ("setup" or "--pause")).ToArray(),
    ContentRootPath = AppContext.BaseDirectory
});

// Lokální soubor s API klíčem – je v .gitignore, takže klíč se nedostane na GitHub.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// --- Průvodce prvním spuštěním
var agentOptions = builder.Configuration.GetSection(AgentOptions.SectionName).Get<AgentOptions>() ?? new AgentOptions();
if (command == "setup" || (string.IsNullOrWhiteSpace(agentOptions.ApiKey) && SetupWizard.IsInteractive))
{
    if (command == "setup") agentOptions.ServerUrl = string.Empty; // hledat server znovu

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cts.Cancel();
    };

    if (await SetupWizard.RunAsync(agentOptions, cts.Token) == SetupResult.Exit) return 0;

    // Průvodce zapsal appsettings.Local.json – načíst ho hned, nečekat na hlídání souboru.
    ((IConfigurationRoot)builder.Configuration).Reload();
}

builder.Services.Configure<AgentOptions>(builder.Configuration.GetSection(AgentOptions.SectionName));

// Běh jako služba Windows / systemd. Při spuštění z konzole nebo z Rideru nic nedělají.
builder.Services.AddWindowsService(o => o.ServiceName = "HomeHubAgent");
builder.Services.AddSystemd();

builder.Services.AddHttpClient(HomeHubApiClient.HttpClientName)
    .ConfigureHttpClient((sp, client) =>
    {
        var options = sp.GetRequiredService<IOptionsMonitor<AgentOptions>>().CurrentValue;
        client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.RequestTimeoutSeconds, 2, 120));
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"HomeHub-Agent/{MetricsCollector.AgentVersion}");
    });

builder.Services.AddSingleton(PlatformInfo.Create());
builder.Services.AddSingleton<NvidiaSmi>();
builder.Services.AddSingleton<MetricsCollector>();
builder.Services.AddSingleton<HomeHubApiClient>();
builder.Services.AddHostedService<AgentWorker>();

await builder.Build().RunAsync();
return 0;
