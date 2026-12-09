using HomeHub.Models;
using HomeHub.Services;
using HomeHub.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace HomeHub.Controllers;

/// <summary>Nastavení serveru (ukládá se do settings.json, platí hned).</summary>
public class SettingsController : Controller
{
    private readonly IOptionsMonitor<DeviceMonitoringOptions> _options;
    private readonly SettingsStore _store;
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public SettingsController(IOptionsMonitor<DeviceMonitoringOptions> options, SettingsStore store,
        IConfiguration configuration, IWebHostEnvironment environment)
    {
        _options = options;
        _store = store;
        _configuration = configuration;
        _environment = environment;
    }

    // GET /Settings
    public IActionResult Index() => View(WithInfo(SettingsViewModel.From(_options.CurrentValue)));

    // POST /Settings
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Index(SettingsViewModel form)
    {
        if (!ModelState.IsValid) return View(WithInfo(form));

        var portChanged = form.DiscoveryPort != _options.CurrentValue.DiscoveryPort;
        try
        {
            _store.Save(form.ToOptions());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ModelState.AddModelError(string.Empty, $"Nastavení se nepodařilo uložit: {ex.Message}");
            return View(WithInfo(form));
        }

        TempData["Success"] = portChanged
            ? "Nastavení uloženo. Nový UDP port pro hledání serveru začne platit po restartu serveru."
            : "Nastavení uloženo a platí hned.";
        return RedirectToAction(nameof(Index));
    }

    // POST /Settings/Reset
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Reset()
    {
        _store.Reset();
        TempData["Success"] = "Obnoveno výchozí nastavení z appsettings.json.";
        return RedirectToAction(nameof(Index));
    }

    private SettingsViewModel WithInfo(SettingsViewModel model)
    {
        model.SettingsFilePath = _store.FilePath;
        model.HasCustomSettings = _store.HasCustomSettings;
        model.DiscoveryListeningPort = DiscoveryService.ListeningPort;
        model.EnvironmentName = _environment.EnvironmentName;
        model.DatabaseDescription = DescribeDatabase();
        return model;
    }

    /// <summary>„HomeHub na .\SQLEXPRESS“ – bez hesla, jen pro informaci.</summary>
    private string DescribeDatabase()
    {
        var connectionString = _configuration.GetConnectionString("HomeHub");
        if (string.IsNullOrWhiteSpace(connectionString)) return "—";
        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            return $"{builder.InitialCatalog} na {builder.DataSource}";
        }
        catch (ArgumentException)
        {
            return "(neplatný connection string)";
        }
    }
}
