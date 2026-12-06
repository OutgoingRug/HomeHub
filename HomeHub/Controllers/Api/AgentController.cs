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

    private readonly AgentHeartbeatService _heartbeats;
    private readonly DeviceMonitoringOptions _options;

    public AgentController(AgentHeartbeatService heartbeats, IOptions<DeviceMonitoringOptions> options)
    {
        _heartbeats = heartbeats;
        _options = options.Value;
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

        var ip = HttpContext.Connection.RemoteIpAddress;
        var remoteIp = ip is null ? null : (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();
        try
        {
            return Ok(await _heartbeats.ProcessAsync(agent, request, remoteIp, ct));
        }
        catch (DbUpdateException)
        {
            // Typicky dva souběžné heartbeaty zakládající stejnou komponentu – agent to zkusí znovu.
            return Conflict(new { error = "Souběžný zápis, zkus heartbeat poslat znovu." });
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

    private IActionResult AuthError(HeartbeatResult result) => result == HeartbeatResult.Disabled
        ? StatusCode(StatusCodes.Status403Forbidden, new { error = "Zařízení nebo agent je deaktivovaný." })
        : Unauthorized(new { error = "Neplatný nebo chybějící API klíč." });
}
