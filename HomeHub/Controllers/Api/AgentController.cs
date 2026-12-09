using HomeHub.Models;
using HomeHub.Models.Devices;
using HomeHub.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HomeHub.Controllers.Api;

/// <summary>
/// API pro HomeHub Agenta.
/// Autentizace: hlavička <c>X-Api-Key</c> s klíčem ze stránky zařízení.
/// </summary>
[ApiController]
[Route("api/agent")]
public class AgentController : ControllerBase
{
    public const string ApiKeyHeader = "X-Api-Key";

    private readonly ILogger<AgentController> _logger;
    private readonly AgentHeartbeatService _heartbeats;
    private readonly EnrollmentService _enrollments;
    private readonly IOptionsMonitor<DeviceMonitoringOptions> _optionsMonitor;

    /// <summary>Aktuální nastavení – změny ze stránky Nastavení se projeví hned.</summary>
    private DeviceMonitoringOptions _options => _optionsMonitor.CurrentValue;

    public AgentController(AgentHeartbeatService heartbeats, EnrollmentService enrollments,
        IOptionsMonitor<DeviceMonitoringOptions> options, ILogger<AgentController> logger)
    {
        _logger = logger;
        _heartbeats = heartbeats;
        _enrollments = enrollments;
        _optionsMonitor = options;
    }

    /// <summary>
    /// Agent pravidelně posílá stav zařízení.
    /// <code>POST /api/agent/heartbeat</code>
    /// </summary>
    [HttpPost("heartbeat")]
    [ProducesResponseType<AgentHeartbeatResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Heartbeat([FromBody] AgentHeartbeatRequest request, CancellationToken ct)
    {
        var (result, agent) = await _heartbeats.AuthenticateAsync(Request.Headers[ApiKeyHeader], ct);
        if (result != HeartbeatResult.Ok || agent is null) return AuthError(result);

        var remoteIp = RemoteIp();
        try
        {
            return Ok(await _heartbeats.ProcessAsync(agent, request, remoteIp, ct));
        }
        catch (DbUpdateException)
        {
            // Typicky dva souběžné heartbeaty zakládající stejnou komponentu – agent to zkusí znovu.
            return Conflict(new { error = "Souběžný zápis, zkus heartbeat poslat znovu." });
        }
        catch (ApiKeyInUseException ex)
        {
            _logger.LogWarning("Klíč zařízení {DeviceId} poslal počítač {Other}, ale používá ho {Owner} – odmítnuto.",
                agent.DeviceId, ex.OtherHostname, ex.OwnerHostname);
            return StatusCode(StatusCodes.Status423Locked, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Ověření klíče a spojení se serverem (Agent volá při startu).
    /// <code>GET /api/agent/ping</code>
    /// </summary>
    [HttpGet("ping")]
    public async Task<IActionResult> Ping(CancellationToken ct)
    {
        var (result, agent) = await _heartbeats.AuthenticateAsync(Request.Headers[ApiKeyHeader], ct);
        if (result != HeartbeatResult.Ok || agent is null) return AuthError(result);

        return Ok(new
        {
            deviceId = agent.DeviceId,
            deviceName = agent.Device.Name,
            agentIdentifier = agent.AgentIdentifier,
            serverTimeUtc = DateTime.UtcNow,
            heartbeatIntervalSeconds = _options.HeartbeatIntervalSeconds
        });
    }

    /// <summary>
    /// Registrace nového agenta (bez API klíče). Agent volá opakovaně, dokud ho uživatel
    /// na stránce Zařízení neschválí – pak dostane jednou svůj API klíč.
    /// <code>POST /api/agent/enroll</code>
    /// </summary>
    [HttpPost("enroll")]
    [ProducesResponseType<AgentEnrollResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public IActionResult Enroll([FromBody] AgentEnrollRequest request)
    {
        if (!_options.EnableEnrollment)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Automatická registrace agentů je vypnutá." });
        }

        var response = _enrollments.Touch(request, RemoteIp());
        return response.Status == AgentEnrollResponse.StatusBusy
            ? StatusCode(StatusCodes.Status429TooManyRequests, new { error = "Příliš mnoho čekajících registrací." })
            : Ok(response);
    }

    private string? RemoteIp()
    {
        var ip = HttpContext.Connection.RemoteIpAddress;
        return ip is null ? null : (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();
    }

    private IActionResult AuthError(HeartbeatResult result) => result == HeartbeatResult.Disabled
        ? StatusCode(StatusCodes.Status403Forbidden, new { error = "Zařízení nebo agent je deaktivovaný." })
        : Unauthorized(new { error = "Neplatný nebo chybějící API klíč." });
}
