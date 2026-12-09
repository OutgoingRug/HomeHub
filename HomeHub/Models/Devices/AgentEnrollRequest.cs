using System.ComponentModel.DataAnnotations;

namespace HomeHub.Models.Devices;

/// <summary>
/// Agent bez API klíče se hlásí na <c>POST /api/agent/enroll</c>, dokud ho uživatel neschválí.
/// </summary>
public class AgentEnrollRequest
{
    /// <summary>Náhodné ID, které si agent vygeneroval při startu. Slouží jako tajemství pro vyzvednutí klíče.</summary>
    [Required] public Guid EnrollmentId { get; set; }

    [Required, StringLength(255, MinimumLength = 1)] public string Hostname { get; set; } = string.Empty;
    [StringLength(100)] public string? OperatingSystem { get; set; }
    [StringLength(50)] public string? Architecture { get; set; }
    [StringLength(50)] public string? Version { get; set; }
}

/// <param name="Status">pending | approved | rejected | busy</param>
/// <param name="ApiKey">Jen když je Status = approved (vydá se jednou).</param>
public record AgentEnrollResponse(
    string Status,
    int? DeviceId = null,
    string? DeviceName = null,
    string? ApiKey = null)
{
    public const string StatusPending = "pending";
    public const string StatusApproved = "approved";
    public const string StatusRejected = "rejected";
    public const string StatusBusy = "busy";
}
