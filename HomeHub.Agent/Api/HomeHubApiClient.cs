using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace HomeHub.Agent.Api;

/// <summary>Chyba vrácená serverem (401, 403, 409, 500…).</summary>
public sealed class AgentApiException(HttpStatusCode statusCode, string message) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

/// <summary>
/// Volání HomeHub API. Adresa serveru a API klíč se čtou při každém požadavku,
/// takže změna v appsettings se projeví bez restartu.
/// </summary>
public sealed class HomeHubApiClient
{
    public const string HttpClientName = "HomeHub";
    private const string ApiKeyHeader = "X-Api-Key";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IHttpClientFactory _httpFactory;
    private readonly IOptionsMonitor<AgentOptions> _options;

    public HomeHubApiClient(IHttpClientFactory httpFactory, IOptionsMonitor<AgentOptions> options)
    {
        _httpFactory = httpFactory;
        _options = options;
    }

    /// <summary>
    /// Adresa serveru nalezená v síti za běhu – má přednost před appsettings,
    /// dokud se nová adresa nenačte ze souboru (nebo když se ji nepodaří uložit).
    /// </summary>
    public Uri? ServerOverride { get; set; }

    /// <summary>API klíč získaný registrací za běhu – stejně jako <see cref="ServerOverride"/>.</summary>
    public string? ApiKeyOverride { get; set; }

    /// <summary>Platná adresa serveru (přepsaná nebo z nastavení), null když není nastavená.</summary>
    public Uri? CurrentServer =>
        ServerOverride ?? (Uri.TryCreate(_options.CurrentValue.ServerUrl?.Trim(), UriKind.Absolute, out var uri)
                           && uri.Scheme is "http" or "https" ? uri : null);

    /// <summary>Platný API klíč (přepsaný nebo z nastavení).</summary>
    public string CurrentApiKey => ApiKeyOverride ?? _options.CurrentValue.ApiKey?.Trim() ?? string.Empty;

    /// <summary>Konfigurace se změnila (soubor znovu načten) – zase platí hodnoty ze souboru.</summary>
    public void ClearOverrides()
    {
        ServerOverride = null;
        ApiKeyOverride = null;
    }

    /// <summary><c>GET /api/agent/ping</c> – ověří spojení a API klíč (volitelně u jiného serveru).</summary>
    public Task<PingResponse> PingAsync(CancellationToken ct, Uri? server = null) =>
        SendAsync<PingResponse>(HttpMethod.Get, "api/agent/ping", null, server, includeApiKey: true, ct);

    /// <summary><c>POST /api/agent/heartbeat</c> – pošle naměřená data.</summary>
    public Task<HeartbeatResponse> SendHeartbeatAsync(HeartbeatRequest request, CancellationToken ct) =>
        SendAsync<HeartbeatResponse>(HttpMethod.Post, "api/agent/heartbeat",
            JsonContent.Create(request, options: Json), null, includeApiKey: true, ct);

    /// <summary><c>POST /api/agent/enroll</c> – žádost o registraci (bez klíče).</summary>
    public Task<EnrollResponse> EnrollAsync(Uri server, EnrollRequest request, CancellationToken ct) =>
        SendAsync<EnrollResponse>(HttpMethod.Post, "api/agent/enroll",
            JsonContent.Create(request, options: Json), server, includeApiKey: false, ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, HttpContent? content, Uri? server,
        bool includeApiKey, CancellationToken ct)
    {
        var target = server ?? CurrentServer
                     ?? throw new UriFormatException("Adresa serveru (Agent:ServerUrl) není nastavená.");
        var baseUri = new Uri(target.ToString().TrimEnd('/') + "/");

        using var request = new HttpRequestMessage(method, new Uri(baseUri, path)) { Content = content };
        if (includeApiKey) request.Headers.Add(ApiKeyHeader, CurrentApiKey);

        using var response = await _httpFactory.CreateClient(HttpClientName).SendAsync(request, ct);
        if (response.IsSuccessStatusCode)
        {
            return await response.Content.ReadFromJsonAsync<T>(Json, ct)
                   ?? throw new AgentApiException(response.StatusCode, "Server vrátil prázdnou odpověď.");
        }

        throw new AgentApiException(response.StatusCode, await ReadErrorAsync(response, ct));
    }

    /// <summary>Server vrací chyby jako <c>{ "error": "..." }</c>.</summary>
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var fallback = $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}";
        try
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("error", out var error) && error.GetString() is { } text
                ? $"{fallback}: {text}"
                : fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }
}
