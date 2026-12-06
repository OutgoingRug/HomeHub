using System.Diagnostics;
using HomeHub.Models;
using HomeHub.Services;
using HomeHub.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace HomeHub.Controllers;

/// <summary>Dashboard – hlavní přehled celé domácnosti.</summary>
public class HomeController : Controller
{
    private readonly DeviceService _devices;

    public HomeController(DeviceService devices)
    {
        _devices = devices;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        // Na dashboardu jen aktivní zařízení, seřazená podle stavu (online nahoře).
        var model = new DashboardViewModel
        {
            Devices = await _devices.GetSummariesAsync(includeDisabled: false, ct)
        };
        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    /// <summary>Stránka pro 404 a další stavové kódy (UseStatusCodePagesWithReExecute).</summary>
    [Route("/status/{code:int}")]
    public new IActionResult StatusCode(int code)
    {
        Response.StatusCode = code;
        return View("StatusCode", code);
    }
}
