using Microsoft.AspNetCore.Mvc;

namespace HomeHub.Controllers;

/// <summary>3D tiskárna – stav, průběh tisku, teploty, historie tisků.</summary>
public class PrinterController : Controller
{
    public IActionResult Index() => View();
    public IActionResult History() => View();
}

/// <summary>Knihovna 3D modelů.</summary>
public class Models3DController : Controller
{
    public IActionResult Index() => View();
}

/// <summary>Evidence filamentů.</summary>
public class FilamentsController : Controller
{
    public IActionResult Index() => View();
}

/// <summary>Soubory na serveru.</summary>
public class FilesController : Controller
{
    public IActionResult Index() => View();
}
