namespace HomeHub.Models;

/// <summary>
/// Nastavení z appsettings.json, sekce "DeviceMonitoring".
/// </summary>
public class DeviceMonitoringOptions
{
    public const string SectionName = "DeviceMonitoring";

    /// <summary>Jak často má Agent posílat data (sekundy).</summary>
    public int HeartbeatIntervalSeconds { get; set; } = 15;

    /// <summary>Po kolika sekundách bez heartbeatu je zařízení „nereagující“.</summary>
    public int StaleAfterSeconds { get; set; } = 45;

    /// <summary>Po kolika sekundách bez heartbeatu je zařízení offline.</summary>
    public int OfflineAfterSeconds { get; set; } = 120;

    /// <summary>Maximální počet hodnot metrik v jednom heartbeatu.</summary>
    public int MaxMetricsPerHeartbeat { get; set; } = 500;

    /// <summary>Maximální počet komponent v jednom heartbeatu.</summary>
    public int MaxComponentsPerHeartbeat { get; set; } = 200;
}
