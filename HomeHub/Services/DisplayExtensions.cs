using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using HomeHub.Models.Devices;

namespace HomeHub.Services;

/// <summary>Pomocné formátovací metody pro views.</summary>
public static class DisplayExtensions
{
    public static string GetDisplayName(this Enum value)
    {
        var member = value.GetType().GetMember(value.ToString()).FirstOrDefault();
        return member?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString();
    }

    public static string CssClass(this DeviceStatus status) => status switch
    {
        DeviceStatus.Online => "online",
        DeviceStatus.Stale => "stale",
        DeviceStatus.Offline => "offline",
        DeviceStatus.Disabled => "disabled",
        _ => "never"
    };

    /// <summary>Ikona zařízení: u počítačů podle OS agenta, jinak podle typu.</summary>
    public static string IconName(this Device device, Agent? agent)
    {
        if (device.DeviceType is DeviceType.Computer or DeviceType.Server && agent?.OperatingSystem is { } os)
        {
            var o = os.ToLowerInvariant();
            if (o.Contains("windows")) return "windows";
            if (o.Contains("mac") || o.Contains("darwin")) return "apple";
            if (o.Contains("linux") || o.Contains("ubuntu") || o.Contains("debian") || o.Contains("fedora")
                || o.Contains("arch") || o.Contains("raspbian") || o.Contains("mint")) return "linux";
        }
        return device.DeviceType switch
        {
            DeviceType.Server => "server",
            DeviceType.Router => "router",
            DeviceType.Nas => "disk",
            DeviceType.Printer => "printer",
            DeviceType.Other => "cube",
            _ => "computer"
        };
    }

    /// <summary>„před 5 s“, „před 3 min“… Čas je v UTC.</summary>
    public static string ToRelativeTime(this DateTime? utc)
    {
        if (utc is null) return "nikdy";
        var diff = DateTime.UtcNow - utc.Value;
        if (diff.TotalSeconds < 0) diff = TimeSpan.Zero;
        if (diff.TotalSeconds < 60) return $"před {(int)diff.TotalSeconds} s";
        if (diff.TotalMinutes < 60) return $"před {(int)diff.TotalMinutes} min";
        if (diff.TotalHours < 24) return $"před {(int)diff.TotalHours} h";
        return $"před {(int)diff.TotalDays} d";
    }

    private static readonly CultureInfo Cs = CultureInfo.GetCultureInfo("cs-CZ");

    public static string ToLocalString(this DateTime? utc) =>
        utc is null ? "—" : utc.Value.ToLocalTime().ToString("d. M. yyyy H:mm:ss", Cs);

    public static string ToLocalString(this DateTime utc) => ((DateTime?)utc).ToLocalString();

    public static string FormatUptime(long seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        if (t.TotalDays >= 1) return $"{(int)t.TotalDays} d {t.Hours} h";
        if (t.TotalHours >= 1) return $"{t.Hours} h {t.Minutes} min";
        return $"{t.Minutes} min";
    }

    /// <summary>Bajty → „7,9 GB“, „1,8 TB“ (binární jednotky, 1 GB = 1024³ B).</summary>
    public static string FormatBytes(long? bytes)
    {
        if (bytes is null) return "—";
        string[] units = { "B", "KB", "MB", "GB", "TB", "PB" };
        double value = bytes.Value;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return $"{value.ToString(unit >= 3 ? "0.#" : "0", Cs)} {units[unit]}";
    }

    /// <summary>Barva progress baru podle zatížení.</summary>
    public static string LoadLevel(double percent) => percent switch
    {
        >= 90 => "danger",
        >= 75 => "warning",
        _ => "ok"
    };

}
