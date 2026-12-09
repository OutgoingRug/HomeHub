using System.ComponentModel.DataAnnotations;
using HomeHub.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HomeHub.ViewModels;

/// <summary>Formulář stránky Nastavení (sekce DeviceMonitoring).</summary>
public class SettingsViewModel : IValidatableObject
{
    // --- Agenti a stav zařízení

    [Range(5, 3600, ErrorMessage = "Zadej 5 až 3600 sekund.")]
    [Display(Name = "Interval heartbeatu (s)", Description = "Jak často agenti posílají data. Agenti si nový interval převezmou při dalším heartbeatu.")]
    public int HeartbeatIntervalSeconds { get; set; }

    [Range(10, 86400, ErrorMessage = "Zadej 10 až 86 400 sekund.")]
    [Display(Name = "„Nereaguje“ po (s)", Description = "Po jaké době bez heartbeatu se zařízení označí jako nereagující.")]
    public int StaleAfterSeconds { get; set; }

    [Range(10, 86400, ErrorMessage = "Zadej 10 až 86 400 sekund.")]
    [Display(Name = "„Offline“ po (s)", Description = "Po jaké době bez heartbeatu je zařízení offline.")]
    public int OfflineAfterSeconds { get; set; }

    // --- Připojování nových počítačů

    [Display(Name = "Povolit registraci nových agentů", Description = "Agent bez klíče se může přihlásit a čekat na schválení na stránce Zařízení.")]
    public bool EnableEnrollment { get; set; }

    [Display(Name = "Odpovídat agentům hledajícím server v síti", Description = "Bez toho musí agenti znát adresu serveru předem.")]
    public bool EnableDiscovery { get; set; }

    [Range(1024, 65535, ErrorMessage = "Zadej port 1024 až 65 535.")]
    [Display(Name = "UDP port pro hledání serveru", Description = "Musí být povolený ve firewallu. Změna platí po restartu serveru.")]
    public int DiscoveryPort { get; set; }

    [Range(15, 3600, ErrorMessage = "Zadej 15 až 3600 sekund.")]
    [Display(Name = "Čekající registrace zmizí po (s)", Description = "Když se agent tak dlouho neozve (byl vypnut).")]
    public int EnrollmentPendingTimeoutSeconds { get; set; }

    // --- Data

    [Range(0, 3650, ErrorMessage = "Zadej 0 až 3650 dní.")]
    [Display(Name = "Uchovávat naměřená data (dny)", Description = "Starší hodnoty se mažou. 0 = nikdy nemazat (databáze poroste).")]
    public int MetricRetentionDays { get; set; }

    [Range(5, 1440, ErrorMessage = "Zadej 5 až 1440 minut.")]
    [Display(Name = "Mazat stará data každých (min)")]
    public int RetentionCleanupIntervalMinutes { get; set; }

    // --- Pokročilé

    [Range(10, 5000, ErrorMessage = "Zadej 10 až 5000.")]
    [Display(Name = "Max. metrik v jednom heartbeatu")]
    public int MaxMetricsPerHeartbeat { get; set; }

    [Range(10, 1000, ErrorMessage = "Zadej 10 až 1000.")]
    [Display(Name = "Max. komponent v jednom heartbeatu")]
    public int MaxComponentsPerHeartbeat { get; set; }

    // --- Jen pro zobrazení (neodesílá se ve formuláři)

    [BindNever] public string? DatabaseDescription { get; set; }
    [BindNever] public string? SettingsFilePath { get; set; }
    [BindNever] public bool HasCustomSettings { get; set; }
    [BindNever] public int? DiscoveryListeningPort { get; set; }
    [BindNever] public string? EnvironmentName { get; set; }

    public static SettingsViewModel From(DeviceMonitoringOptions o) => new()
    {
        HeartbeatIntervalSeconds = o.HeartbeatIntervalSeconds,
        StaleAfterSeconds = o.StaleAfterSeconds,
        OfflineAfterSeconds = o.OfflineAfterSeconds,
        EnableEnrollment = o.EnableEnrollment,
        EnableDiscovery = o.EnableDiscovery,
        DiscoveryPort = o.DiscoveryPort,
        EnrollmentPendingTimeoutSeconds = o.EnrollmentPendingTimeoutSeconds,
        MetricRetentionDays = o.MetricRetentionDays,
        RetentionCleanupIntervalMinutes = o.RetentionCleanupIntervalMinutes,
        MaxMetricsPerHeartbeat = o.MaxMetricsPerHeartbeat,
        MaxComponentsPerHeartbeat = o.MaxComponentsPerHeartbeat
    };

    public DeviceMonitoringOptions ToOptions() => new()
    {
        HeartbeatIntervalSeconds = HeartbeatIntervalSeconds,
        StaleAfterSeconds = StaleAfterSeconds,
        OfflineAfterSeconds = OfflineAfterSeconds,
        EnableEnrollment = EnableEnrollment,
        EnableDiscovery = EnableDiscovery,
        DiscoveryPort = DiscoveryPort,
        EnrollmentPendingTimeoutSeconds = EnrollmentPendingTimeoutSeconds,
        MetricRetentionDays = MetricRetentionDays,
        RetentionCleanupIntervalMinutes = RetentionCleanupIntervalMinutes,
        MaxMetricsPerHeartbeat = MaxMetricsPerHeartbeat,
        MaxComponentsPerHeartbeat = MaxComponentsPerHeartbeat
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StaleAfterSeconds <= HeartbeatIntervalSeconds)
        {
            yield return new ValidationResult("„Nereaguje“ musí být delší než interval heartbeatu, jinak by zařízení blikalo.",
                new[] { nameof(StaleAfterSeconds) });
        }
        if (OfflineAfterSeconds <= StaleAfterSeconds)
        {
            yield return new ValidationResult("„Offline“ musí být delší než „Nereaguje“.", new[] { nameof(OfflineAfterSeconds) });
        }
        if (EnrollmentPendingTimeoutSeconds <= 3)
        {
            yield return new ValidationResult("Agent se hlásí každé 3 s, čas musí být delší.", new[] { nameof(EnrollmentPendingTimeoutSeconds) });
        }
    }
}
