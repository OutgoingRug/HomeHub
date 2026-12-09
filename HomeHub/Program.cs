using System.Text.Json.Serialization;
using HomeHub.Data;
using HomeHub.Models;
using HomeHub.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Nastavení upravované na stránce Nastavení (přepisuje hodnoty z appsettings.json).
builder.Configuration.AddJsonFile(SettingsStore.FileName, optional: true, reloadOnChange: true);

// --- Služby ---
builder.Services.AddControllersWithViews()
    // Enumy v JSON jako text ("Cpu", "Storage"…) i jako číslo.
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.Configure<DeviceMonitoringOptions>(
    builder.Configuration.GetSection(DeviceMonitoringOptions.SectionName));

// Databáze – connection string "HomeHub" z appsettings.json
var connectionString = builder.Configuration.GetConnectionString("HomeHub")
    ?? throw new InvalidOperationException("Chybí connection string 'HomeHub' v appsettings.json.");
builder.Services.AddDbContext<HomeHubDbContext>(options => options.UseSqlServer(connectionString));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<DeviceStatusService>();
builder.Services.AddScoped<DeviceService>();
builder.Services.AddScoped<AgentHeartbeatService>();
builder.Services.AddSingleton<EnrollmentService>();
builder.Services.AddSingleton<SettingsStore>();
builder.Services.AddHostedService<DiscoveryService>();
builder.Services.AddHostedService<MetricRetentionService>();

var app = builder.Build();

// --- Pipeline ---
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// 404 a další chyby zobrazí vlastní stránku (jen pro HTML, API vrací JSON / prázdné tělo).
app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/status/{0}"));

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

// API (attribute routing – [Route("api/...")])
app.MapControllers();

// Webové stránky
app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
