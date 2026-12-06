using HomeHub.Models.Devices;
using HomeHub.Models.Metrics;
using HomeHub.Models.Monitoring;
using HomeHub.Models.Printing;
using Microsoft.EntityFrameworkCore;

namespace HomeHub.Data;

/// <summary>
/// Databázový kontext HomeHubu (SQL Server, Code First).
/// Konfigurace jednotlivých tabulek je ve složce Data/Configurations.
/// </summary>
public class HomeHubDbContext : DbContext
{
    public HomeHubDbContext(DbContextOptions<HomeHubDbContext> options) : base(options)
    {
    }

    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Agent> Agents => Set<Agent>();
    public DbSet<DeviceCheck> DeviceChecks => Set<DeviceCheck>();
    public DbSet<DeviceComponent> DeviceComponents => Set<DeviceComponent>();
    public DbSet<MetricDefinition> MetricDefinitions => Set<MetricDefinition>();
    public DbSet<DeviceMetricSample> DeviceMetricSamples => Set<DeviceMetricSample>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServiceCheck> ServiceChecks => Set<ServiceCheck>();
    public DbSet<Printer> Printers => Set<Printer>();
    public DbSet<PrintJob> PrintJobs => Set<PrintJob>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HomeHubDbContext).Assembly);
    }
}
