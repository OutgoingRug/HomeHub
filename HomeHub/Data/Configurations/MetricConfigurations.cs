using HomeHub.Models.Metrics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeHub.Data.Configurations;

public class MetricDefinitionConfiguration : IEntityTypeConfiguration<MetricDefinition>
{
    public void Configure(EntityTypeBuilder<MetricDefinition> b)
    {
        b.ToTable("MetricDefinitions");
        b.HasKey(m => m.Id);

        b.Property(m => m.Key).HasMaxLength(100).IsRequired();
        b.Property(m => m.DisplayName).HasMaxLength(100).IsRequired();
        b.Property(m => m.Category).IsRequired();
        b.Property(m => m.Unit).HasMaxLength(20);
        b.Property(m => m.ValueType).IsRequired();
        b.Property(m => m.Description).HasMaxLength(500);

        b.HasIndex(m => m.Key).IsUnique();

        // Seed přes anonymní objekty – EF nechce u HasData entity s navigacemi.
        b.HasData(MetricKeys.Seed.Select(d => new
        {
            d.Id, d.Key, d.DisplayName, d.Category, d.Unit, d.ValueType, d.Description
        }));
    }
}

public class DeviceMetricSampleConfiguration : IEntityTypeConfiguration<DeviceMetricSample>
{
    public void Configure(EntityTypeBuilder<DeviceMetricSample> b)
    {
        b.ToTable("DeviceMetricSamples", t => t.HasCheckConstraint(
            "CK_DeviceMetricSamples_SingleValue",
            "(CASE WHEN [NumericValue] IS NULL THEN 0 ELSE 1 END" +
            " + CASE WHEN [BooleanValue] IS NULL THEN 0 ELSE 1 END" +
            " + CASE WHEN [TextValue] IS NULL THEN 0 ELSE 1 END) = 1"));

        b.HasKey(s => s.Id);

        b.Property(s => s.NumericValue).HasPrecision(20, 4);
        b.Property(s => s.TextValue).HasMaxLength(200);

        // Jediná kaskádová cesta: Devices → DeviceComponents → DeviceMetricSamples.
        // Ostatní vazby musí být NO ACTION, jinak SQL Server hlásí „multiple cascade paths“.
        b.HasOne(s => s.Component)
            .WithMany(c => c.MetricSamples)
            .HasForeignKey(s => s.ComponentId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(s => s.MetricDefinition)
            .WithMany(m => m.Samples)
            .HasForeignKey(s => s.MetricDefinitionId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasOne(s => s.Agent)
            .WithMany(a => a.MetricSamples)
            .HasForeignKey(s => s.AgentId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasOne(s => s.PrintJob)
            .WithMany(p => p.MetricSamples)
            .HasForeignKey(s => s.PrintJobId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(s => new { s.ComponentId, s.MetricDefinitionId, s.RecordedAtUtc });
        b.HasIndex(s => new { s.AgentId, s.RecordedAtUtc });
    }
}
