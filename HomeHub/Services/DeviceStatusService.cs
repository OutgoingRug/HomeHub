using HomeHub.Models;
using HomeHub.Models.Devices;
using Microsoft.Extensions.Options;

namespace HomeHub.Services;

/// <summary>
/// Určuje stav zařízení podle toho, jestli je aktivní, má agenta
/// a kdy se agent naposledy ozval.
/// </summary>
public class DeviceStatusService
{
    private readonly DeviceMonitoringOptions _options;
    private readonly TimeProvider _time;

    public DeviceStatusService(IOptions<DeviceMonitoringOptions> options, TimeProvider time)
    {
        _options = options.Value;
        _time = time;
    }

    public DeviceStatus GetStatus(Device device, Agent? agent)
    {
        if (!device.IsEnabled) return DeviceStatus.Disabled;
        if (agent is null) return DeviceStatus.NoAgent;
        if (!agent.IsEnabled) return DeviceStatus.Disabled;
        if (agent.LastHeartbeatAtUtc is null) return DeviceStatus.Pending;

        var age = _time.GetUtcNow().UtcDateTime - agent.LastHeartbeatAtUtc.Value;
        if (age.TotalSeconds <= _options.StaleAfterSeconds) return DeviceStatus.Online;
        if (age.TotalSeconds <= _options.OfflineAfterSeconds) return DeviceStatus.Stale;
        return DeviceStatus.Offline;
    }
}
