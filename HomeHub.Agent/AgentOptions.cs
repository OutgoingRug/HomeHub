namespace HomeHub.Agent;

/// <summary>
/// Nastavení agenta, sekce "Agent" v appsettings.json (případně appsettings.Local.json).
/// Změny v souboru se načtou za běhu, agent není potřeba restartovat.
/// </summary>
public class AgentOptions
{
    public const string SectionName = "Agent";

    /// <summary>Adresa HomeHub serveru, např. http://192.168.1.10:5224. Prázdné = najít v síti.</summary>
    public string ServerUrl { get; set; } = string.Empty;

    /// <summary>API klíč ze stránky zařízení v HomeHubu (posílá se v hlavičce X-Api-Key).</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Interval heartbeatu v sekundách, než ho agent dostane od serveru.</summary>
    public int IntervalSeconds { get; set; } = 15;

    /// <summary>Jak často znovu poslat seznam komponent (CPU, disky, síťovky), i když se nezměnil.</summary>
    public int ComponentsRefreshMinutes { get; set; } = 60;

    /// <summary>
    /// Číst vytížení NVIDIA karty přes nvidia-smi. Na noteboocích může dotaz probouzet
    /// dedikovanou grafiku a zvyšovat spotřebu – tam se dá vypnout.
    /// </summary>
    public bool ReadNvidiaGpu { get; set; } = true;

    /// <summary>Timeout jednoho HTTP požadavku.</summary>
    public int RequestTimeoutSeconds { get; set; } = 10;

    /// <summary>Nejdelší pauza mezi pokusy o spojení, když je server nedostupný.</summary>
    public int MaxRetryDelaySeconds { get; set; } = 300;
}
