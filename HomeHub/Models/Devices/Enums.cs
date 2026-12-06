using System.ComponentModel.DataAnnotations;

namespace HomeHub.Models.Devices;

/// <summary>Typ zařízení. V databázi tinyint.</summary>
public enum DeviceType : byte
{
    [Display(Name = "Počítač")] Computer = 1,
    [Display(Name = "Server")] Server = 2,
    [Display(Name = "Router")] Router = 3,
    [Display(Name = "NAS")] Nas = 4,
    [Display(Name = "Tiskárna")] Printer = 5,
    [Display(Name = "Jiné")] Other = 6
}

/// <summary>Typ hardwarové komponenty. V databázi tinyint.</summary>
public enum ComponentType : byte
{
    [Display(Name = "Systém")] System = 1,
    [Display(Name = "Procesor")] Cpu = 2,
    [Display(Name = "Grafická karta")] Gpu = 3,
    [Display(Name = "Paměť")] Memory = 4,
    [Display(Name = "Úložiště")] Storage = 5,
    [Display(Name = "Síťový adaptér")] NetworkAdapter = 6,
    [Display(Name = "Základní deska")] Motherboard = 7,
    [Display(Name = "Senzor")] Sensor = 8,
    [Display(Name = "Ventilátor")] Fan = 9,
    [Display(Name = "Jiné")] Other = 10
}

/// <summary>
/// Stav zařízení zobrazovaný v UI. Neukládá se – počítá se z Devices.IsEnabled,
/// existence agenta a Agents.LastHeartbeatAtUtc. Pořadí určuje řazení v seznamech.
/// </summary>
public enum DeviceStatus
{
    [Display(Name = "Online")] Online,
    [Display(Name = "Nereaguje")] Stale,
    [Display(Name = "Offline")] Offline,
    [Display(Name = "Čeká na agenta")] Pending,
    [Display(Name = "Bez agenta")] NoAgent,
    [Display(Name = "Deaktivováno")] Disabled
}
