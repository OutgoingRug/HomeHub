using Microsoft.AspNetCore.Html;

namespace HomeHub.Services;

/// <summary>
/// Jednoduché inline SVG ikony (stroke = currentColor), aby aplikace nepotřebovala
/// žádné externí CDN – server poběží v lokální síti.
/// Použití ve view: @Icons.Get("dashboard")
/// </summary>
public static class Icons
{
    private static readonly Dictionary<string, string> Paths = new()
    {
        ["dashboard"] = "<rect x='3' y='3' width='7' height='9' rx='1.5'/><rect x='14' y='3' width='7' height='5' rx='1.5'/><rect x='14' y='12' width='7' height='9' rx='1.5'/><rect x='3' y='16' width='7' height='5' rx='1.5'/>",
        ["computer"] = "<rect x='2' y='4' width='20' height='13' rx='2'/><path d='M8 21h8M12 17v4'/>",
        ["printer"] = "<path d='M6 3h12v5H6z'/><path d='M4 8h16a1 1 0 0 1 1 1v8h-4v4H7v-4H3V9a1 1 0 0 1 1-1z'/><path d='M9 14h6'/>",
        ["cube"] = "<path d='M12 2 21 7v10l-9 5-9-5V7z'/><path d='M3 7l9 5 9-5M12 12v10'/>",
        ["spool"] = "<circle cx='12' cy='12' r='9'/><circle cx='12' cy='12' r='3'/><path d='M12 3v6M12 15v6'/>",
        ["folder"] = "<path d='M3 6a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z'/>",
        ["history"] = "<path d='M3 12a9 9 0 1 0 3-6.7L3 8'/><path d='M3 3v5h5M12 7v5l3 2'/>",
        ["plus"] = "<path d='M12 5v14M5 12h14'/>",
        ["edit"] = "<path d='M4 20h4L19 9l-4-4L4 16z'/><path d='M13.5 6.5l4 4'/>",
        ["trash"] = "<path d='M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3'/>",
        ["key"] = "<circle cx='8' cy='15' r='4'/><path d='M11 12l9-9M17 6l3 3M15 8l2 2'/>",
        ["copy"] = "<rect x='8' y='8' width='12' height='12' rx='2'/><path d='M16 8V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v8a2 2 0 0 0 2 2h2'/>",
        ["search"] = "<circle cx='11' cy='11' r='7'/><path d='M20 20l-4-4'/>",
        ["cpu"] = "<rect x='6' y='6' width='12' height='12' rx='1.5'/><rect x='9.5' y='9.5' width='5' height='5'/><path d='M9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4'/>",
        ["memory"] = "<rect x='2' y='7' width='20' height='10' rx='1.5'/><path d='M6 17v3M10 17v3M14 17v3M18 17v3M6 10v4M10 10v4M14 10v4M18 10v4'/>",
        ["disk"] = "<ellipse cx='12' cy='6' rx='8' ry='3'/><path d='M4 6v12c0 1.7 3.6 3 8 3s8-1.3 8-3V6'/><path d='M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3'/>",
        ["clock"] = "<circle cx='12' cy='12' r='9'/><path d='M12 7v5l3 2'/>",
        ["thermometer"] = "<path d='M10 4a2 2 0 0 1 4 0v10.5a4 4 0 1 1-4 0z'/><path d='M12 10v7'/>",
        ["upload"] = "<path d='M12 16V4M7 9l5-5 5 5'/><path d='M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3'/>",
        ["download"] = "<path d='M12 4v12M7 11l5 5 5-5'/><path d='M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3'/>",
        ["windows"] = "<path d='M3 5.5l7.5-1v7H3zM12.5 4.2 21 3v8.5h-8.5zM3 12.5h7.5v7L3 18.5zM12.5 12.5H21V21l-8.5-1.2z'/>",
        ["linux"] = "<path d='M12 3c-2.2 0-3.5 1.8-3.5 4.5 0 1.6-.6 2.7-1.6 4.1C5.7 13.3 5 15 5 16.5 5 19 7.5 21 12 21s7-2 7-4.5c0-1.5-.7-3.2-1.9-4.9-1-1.4-1.6-2.5-1.6-4.1C15.5 4.8 14.2 3 12 3z'/><circle cx='10.3' cy='8' r='.6'/><circle cx='13.7' cy='8' r='.6'/><path d='M10.8 10.2h2.4l-1.2 1.2z'/>",
        ["apple"] = "<path d='M16.5 13.2c0-2.3 1.9-3.4 2-3.5-1.1-1.6-2.8-1.8-3.4-1.8-1.4-.1-2.8.9-3.5.9s-1.9-.9-3.1-.8c-1.6 0-3 .9-3.8 2.3-1.6 2.8-.4 7 1.2 9.3.8 1.1 1.7 2.4 2.9 2.3 1.2 0 1.6-.7 3-.7s1.8.7 3 .7c1.3 0 2.1-1.1 2.8-2.3.9-1.3 1.3-2.6 1.3-2.6s-2.4-.9-2.4-3.8z'/><path d='M14.3 5.9c.6-.8 1.1-1.8 1-2.9-.9 0-2.1.6-2.7 1.4-.6.7-1.1 1.8-1 2.8 1 .1 2.1-.5 2.7-1.3z'/>",
        ["server"] = "<rect x='3' y='3' width='18' height='7' rx='1.5'/><rect x='3' y='14' width='18' height='7' rx='1.5'/><path d='M7 6.5h.01M7 17.5h.01M11 6.5h6M11 17.5h6'/>",
        ["router"] = "<rect x='2' y='13' width='20' height='7' rx='1.5'/><path d='M6 16.5h.01M10 16.5h.01M17 13V9M14 6a4.5 4.5 0 0 1 6 0M12 3.5a8 8 0 0 1 10 0'/>",
        ["power"] = "<path d='M12 3v8'/><path d='M6.3 6.3a8 8 0 1 0 11.4 0'/>",
        ["sun"] = "<circle cx='12' cy='12' r='4'/><path d='M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4'/>",
        ["moon"] = "<path d='M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z'/>",
        ["sparkles"] = "<path d='M12 3l1.8 4.7L18.5 9.5l-4.7 1.8L12 16l-1.8-4.7L5.5 9.5l4.7-1.8z'/><path d='M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z'/>",
        ["leaf"] = "<path d='M5 19c0-8 6-14 15-14 0 9-6 15-14 15'/><path d='M5 19c3-4 6-6.5 10-9'/>",
        ["menu"] = "<path d='M4 6h16M4 12h16M4 18h16'/>",
        ["arrow-left"] = "<path d='M19 12H5M11 6l-6 6 6 6'/>",
        ["info"] = "<circle cx='12' cy='12' r='9'/><path d='M12 11v5M12 8h.01'/>",
        ["check"] = "<path d='M5 12l5 5L20 7'/>",
        ["settings"] = "<circle cx='12' cy='12' r='3'/><path d='M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z'/>",
        ["home"] = "<path d='M3 11l9-7 9 7'/><path d='M5 10v10h14V10'/>",
    };

    public static IHtmlContent Get(string name, string cssClass = "icon")
    {
        var body = Paths.TryGetValue(name, out var p) ? p : Paths["info"];
        return new HtmlString(
            $"<svg class='{cssClass}' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='1.8' " +
            $"stroke-linecap='round' stroke-linejoin='round' aria-hidden='true'>{body}</svg>");
    }
}
