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

    /// <summary>Odpovídat agentům, kteří hledají server v síti (UDP broadcast).</summary>
    public bool EnableDiscovery { get; set; } = true;

    /// <summary>UDP port pro hledání serveru. Musí být povolený ve firewallu.</summary>
    public int DiscoveryPort { get; set; } = 5225;

    /// <summary>Povolit agentům požádat o registraci (POST /api/agent/enroll). Vždy ji musí schválit uživatel.</summary>
    public bool EnableEnrollment { get; set; } = true;

    /// <summary>Po kolika sekundách bez ozvání agenta zmizí čekající registrace.</summary>
    public int EnrollmentPendingTimeoutSeconds { get; set; } = 60;

    /// <summary>Kolik dní se uchovávají naměřené hodnoty. 0 = nikdy nemazat.</summary>
    public int MetricRetentionDays { get; set; } = 7;

    /// <summary>Jak často (v minutách) mazat staré naměřené hodnoty.</summary>
    public int RetentionCleanupIntervalMinutes { get; set; } = 60;
}
