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
    private readonly IOptionsMonitor<DeviceMonitoringOptions> _optionsMonitor;

    /// <summary>Aktuální nastavení – změny ze stránky Nastavení se projeví hned.</summary>
    private DeviceMonitoringOptions _options => _optionsMonitor.CurrentValue;
    private readonly TimeProvider _time;

    public DeviceStatusService(IOptionsMonitor<DeviceMonitoringOptions> options, TimeProvider time)
    {
        _optionsMonitor = options;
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
