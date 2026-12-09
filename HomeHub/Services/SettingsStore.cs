using System.Text.Json;
using HomeHub.Models;

namespace HomeHub.Services;

/// <summary>
/// Ukládá nastavení ze stránky Nastavení do souboru settings.json vedle aplikace.
/// Soubor se načítá po appsettings.json, takže jeho hodnoty mají přednost.
/// Po uložení se konfigurace hned znovu načte – služby používají IOptionsMonitor,
/// takže změna platí bez restartu.
/// Připojení k databázi zůstává v appsettings.json (bez něj by se aplikace nespustila).
/// </summary>
public class SettingsStore
{
    public const string FileName = "settings.json";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private static readonly object WriteLock = new();

    private readonly IConfiguration _configuration;

    public SettingsStore(IWebHostEnvironment environment, IConfiguration configuration)
    {
        FilePath = Path.Combine(environment.ContentRootPath, FileName);
        _configuration = configuration;
    }

    public string FilePath { get; }

    /// <summary>Bylo nastavení někdy změněno na webu (existuje settings.json)?</summary>
    public bool HasCustomSettings => File.Exists(FilePath);

    public void Save(DeviceMonitoringOptions options)
    {
        var content = JsonSerializer.Serialize(
            new Dictionary<string, object> { [DeviceMonitoringOptions.SectionName] = options }, Json);

        lock (WriteLock)
        {
            // Zapsat do dočasného souboru a pak přejmenovat – při pádu nezůstane poloviční JSON.
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, content);
            File.Move(temp, FilePath, overwrite: true);
        }
        Reload();
    }

    /// <summary>Smaže settings.json – platí zase hodnoty z appsettings.json.</summary>
    public void Reset()
    {
        lock (WriteLock)
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
        Reload();
    }

    private void Reload()
    {
        if (_configuration is IConfigurationRoot root) root.Reload();
    }
}
