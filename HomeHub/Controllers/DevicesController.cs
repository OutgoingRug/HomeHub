using HomeHub.Models.Devices;
using HomeHub.Services;
using HomeHub.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace HomeHub.Controllers;

/// <summary>Správa zařízení v domácí síti.</summary>
public class DevicesController : Controller
{
    private const string NewApiKeyTempDataKey = "NewApiKey";

    private readonly DeviceService _devices;

    public DevicesController(DeviceService devices)
    {
        _devices = devices;
    }

    // GET /Devices?search=...&status=Online&type=Server&showDisabled=true
    public async Task<IActionResult> Index(string? search, DeviceStatus? status, DeviceType? type, bool showDisabled, CancellationToken ct)
    {
        IEnumerable<DeviceSummary> all = await _devices.GetSummariesAsync(showDisabled || status == DeviceStatus.Disabled, ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            all = all.Where(d =>
                d.Device.Name.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                (d.Device.Hostname?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (d.Device.IpAddress?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (d.Device.Location?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        if (status is not null) all = all.Where(d => d.Status == status);
        if (type is not null) all = all.Where(d => d.Device.DeviceType == type);

        return View(new DeviceIndexViewModel
        {
            Devices = all.ToList(),
            Search = search,
            StatusFilter = status,
            TypeFilter = type,
            ShowDisabled = showDisabled
        });
    }

    // GET /Devices/Details/5
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await _devices.GetDetailsAsync(id, TempData[NewApiKeyTempDataKey] as string, ct);
        return model is null ? NotFound() : View(model);
    }

    // GET /Devices/Create
    public IActionResult Create() => View("Form", new DeviceFormViewModel());

    // POST /Devices/Create
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DeviceFormViewModel form, CancellationToken ct)
    {
        await ValidateMacUniqueAsync(form, ct);
        if (!ModelState.IsValid) return View("Form", form);

        var (device, apiKey) = await _devices.CreateAsync(form, ct);

        if (apiKey is not null)
        {
            TempData[NewApiKeyTempDataKey] = apiKey;
            TempData["Success"] = $"Zařízení „{device.Name}“ bylo přidáno. Zkopíruj si API klíč pro agenta.";
        }
        else
        {
            TempData["Success"] = $"Zařízení „{device.Name}“ bylo přidáno.";
        }
        return RedirectToAction(nameof(Details), new { id = device.Id });
    }

    // GET /Devices/Edit/5
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var device = await _devices.GetDeviceAsync(id, ct);
        if (device is null) return NotFound();

        return View("Form", new DeviceFormViewModel
        {
            Id = device.Id,
            Name = device.Name,
            DeviceType = device.DeviceType,
            Hostname = device.Hostname,
            IpAddress = device.IpAddress,
            MacAddress = device.MacAddress,
            Location = device.Location,
            Description = device.Description
        });
    }

    // POST /Devices/Edit/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, DeviceFormViewModel form, CancellationToken ct)
    {
        if (form.Id != id) return BadRequest();

        await ValidateMacUniqueAsync(form, ct);
        if (!ModelState.IsValid) return View("Form", form);

        if (!await _devices.UpdateAsync(id, form, ct)) return NotFound();

        TempData["Success"] = "Změny byly uloženy.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST /Devices/GenerateAgentKey/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateAgentKey(int id, CancellationToken ct)
    {
        var apiKey = await _devices.GenerateAgentKeyAsync(id, ct);
        if (apiKey is null) return NotFound();

        TempData[NewApiKeyTempDataKey] = apiKey;
        TempData["Success"] = "Byl vygenerován nový API klíč. Případný starý klíč už nebude fungovat.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST /Devices/SetEnabled/5?enabled=false
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetEnabled(int id, bool enabled, CancellationToken ct)
    {
        if (!await _devices.SetEnabledAsync(id, enabled, ct)) return NotFound();

        TempData["Success"] = enabled
            ? "Zařízení bylo znovu aktivováno."
            : "Zařízení bylo deaktivováno. Agent se nepřipojí a zařízení se nezobrazuje na dashboardu.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // GET /Devices/Delete/5
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var device = await _devices.GetDeviceAsync(id, ct);
        return device is null ? NotFound() : View(device);
    }

    // POST /Devices/Delete/5
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        var device = await _devices.GetDeviceAsync(id, ct);
        if (device is null) return NotFound();

        await _devices.DeleteAsync(id, ct);
        TempData["Success"] = $"Zařízení „{device.Name}“ bylo trvale smazáno.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateMacUniqueAsync(DeviceFormViewModel form, CancellationToken ct)
    {
        var mac = form.NormalizedMac;
        if (mac is not null && ModelState.GetFieldValidationState(nameof(form.MacAddress)) != Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Invalid
            && await _devices.MacAddressExistsAsync(mac, form.Id, ct))
        {
            ModelState.AddModelError(nameof(form.MacAddress), "Zařízení s touto MAC adresou už existuje.");
        }
    }
}
