using System.Text.Json;
using System.Text.Json.Nodes;

namespace HomeHub.Agent.Setup;

/// <summary>Zápis adresy serveru a API klíče do appsettings.Local.json vedle agenta.</summary>
public static class LocalConfig
{
    public const string FileName = "appsettings.Local.json";

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, FileName);

    public static void Save(string serverUrl, string apiKey) => Update(agent =>
    {
        agent["ServerUrl"] = serverUrl;
        agent["ApiKey"] = apiKey;
    });

    /// <summary>Změní jen adresu serveru (agent ho našel v síti na nové adrese), klíč zůstane.</summary>
    public static void SaveServerUrl(string serverUrl) => Update(agent => agent["ServerUrl"] = serverUrl);

    private static void Update(Action<JsonObject> change)
    {
        // Zachovat případná další nastavení, která už v souboru jsou.
        JsonObject root;
        try
        {
            root = File.Exists(FilePath) ? JsonNode.Parse(File.ReadAllText(FilePath)) as JsonObject ?? new JsonObject() : new JsonObject();
        }
        catch (JsonException)
        {
            root = new JsonObject();
        }

        if (root["Agent"] is not JsonObject agent)
        {
            agent = new JsonObject();
            root["Agent"] = agent;
        }
        change(agent);

        // Zapsat do dočasného souboru a přejmenovat: agent soubor hlídá a za běhu načítá,
        // nesmí nikdy vidět napůl zapsaný JSON.
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

        // Klíč smí číst jen vlastník souboru.
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.Move(temp, FilePath, overwrite: true);
    }
}
