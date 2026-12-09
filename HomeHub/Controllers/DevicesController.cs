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
    private readonly EnrollmentService _enrollments;

    public DevicesController(DeviceService devices, EnrollmentService enrollments)
    {
        _devices = devices;
        _enrollments = enrollments;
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

        var pending = _enrollments.GetPending();
        var existing = await _devices.FindByHostnamesAsync(pending.Select(p => p.Hostname), ct);
        var matches = pending.ToDictionary(
            p => p.Id,
            p => (IReadOnlyList<Device>)existing
                .Where(d => string.Equals(d.Hostname!.Split('.')[0], p.Hostname.Split('.')[0], StringComparison.OrdinalIgnoreCase))
                .ToList());

        return View(new DeviceIndexViewModel
        {
            Devices = all.ToList(),
            Search = search,
            StatusFilter = status,
            TypeFilter = type,
            ShowDisabled = showDisabled,
            PendingEnrollments = pending,
            EnrollmentMatches = matches
        });
    }

    // GET /Devices/PendingEnrollments – stránka se podle toho sama obnoví, když se objeví nový počítač
    [HttpGet]
    public IActionResult PendingEnrollments() =>
        Json(_enrollments.GetPending().Select(e => e.Id));

    // POST /Devices/ApproveEnrollment/{guid}?deviceId=5
    // deviceId = připojit k existujícímu zařízení (přeinstalovaný agent, nový klíč) – historie zůstane.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveEnrollment(Guid id, int? deviceId, CancellationToken ct)
    {
        var pending = _enrollments.FindPending(id);
        if (pending is null)
        {
            TempData["Error"] = "Registrace už neexistuje – agent se mezitím vypnul nebo ji někdo vyřídil.";
            return RedirectToAction(nameof(Index));
        }

        Device device;
        string? apiKey;
        if (deviceId is { } existingId)
        {
            var existing = await _devices.GetDeviceAsync(existingId, ct);
            if (existing is null) return NotFound();

            // Nový klíč – starý (třeba z přeinstalovaného systému) tím přestane platit.
            apiKey = await _devices.GenerateAgentKeyAsync(existingId, ct);
            if (!existing.IsEnabled) await _devices.SetEnabledAsync(existingId, true, ct);
            device = existing;
        }
        else
        {
            var name = pending.Hostname.Length <= 100 ? pending.Hostname : pending.Hostname[..100];
            (device, apiKey) = await _devices.CreateAsync(new DeviceFormViewModel
            {
                Name = name,
                DeviceType = DeviceType.Computer,
                Hostname = pending.Hostname,
                IpAddress = pending.IpAddress
            }, ct);
        }

        if (apiKey is null || !_enrollments.Approve(id, device.Id, device.Name, apiKey))
        {
            TempData["Error"] = "Zařízení je připravené, ale agentovi se nepodařilo předat klíč (registrace mezitím zmizela). " +
                                "Agent se ohlásí znovu – pak ho připoj k tomuto zařízení.";
            return RedirectToAction(nameof(Details), new { id = device.Id });
        }

        TempData["Success"] = deviceId is null
            ? $"Zařízení „{device.Name}“ bylo schváleno. Agent si za pár sekund vyzvedne klíč a začne posílat data."
            : $"Agent byl připojen k zařízení „{device.Name}“, historie zůstala zachovaná.";
        return RedirectToAction(nameof(Details), new { id = device.Id });
    }

    // POST /Devices/RejectEnrollment/{guid}
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RejectEnrollment(Guid id)
    {
        if (_enrollments.Reject(id))
        {
            TempData["Success"] = "Registrace byla odmítnuta. Agent se ukončí.";
        }
        else
        {
            TempData["Error"] = "Registrace už neexistuje.";
        }
        return RedirectToAction(nameof(Index));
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
