using HomeHub.Models.Monitoring;
using HomeHub.Models.Printing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeHub.Data.Configurations;

public class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> b)
    {
        b.ToTable("Services", t => t.HasCheckConstraint(
            "CK_Services_CheckIntervalSeconds", "[CheckIntervalSeconds] > 0"));
        b.HasKey(s => s.Id);

        b.Property(s => s.Name).HasMaxLength(100).IsRequired();
        b.Property(s => s.CheckType).IsRequired();
        b.Property(s => s.Target).HasMaxLength(500).IsRequired();

        b.HasMany(s => s.Checks)
            .WithOne(c => c.Service)
            .HasForeignKey(c => c.ServiceId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(s => s.DeviceId);
    }
}

public class ServiceCheckConfiguration : IEntityTypeConfiguration<ServiceCheck>
{
    public void Configure(EntityTypeBuilder<ServiceCheck> b)
    {
        b.ToTable("ServiceChecks");
        b.HasKey(c => c.Id);

        b.Property(c => c.ErrorMessage).HasMaxLength(500);

        b.HasIndex(c => new { c.ServiceId, c.CheckedAtUtc });
    }
}

public class PrinterConfiguration : IEntityTypeConfiguration<Printer>
{
    public void Configure(EntityTypeBuilder<Printer> b)
    {
        b.ToTable("Printers");
        b.HasKey(p => p.Id);

        b.Property(p => p.Model).HasMaxLength(100).IsRequired();
        b.Property(p => p.Protocol).HasMaxLength(50).IsRequired();
        b.Property(p => p.FirmwareVersion).HasMaxLength(50);

        b.HasIndex(p => p.DeviceId).IsUnique();

        b.HasMany(p => p.PrintJobs)
            .WithOne(j => j.Printer)
            .HasForeignKey(j => j.PrinterId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class PrintJobConfiguration : IEntityTypeConfiguration<PrintJob>
{
    public void Configure(EntityTypeBuilder<PrintJob> b)
    {
        b.ToTable("PrintJobs");
        b.HasKey(j => j.Id);

        b.Property(j => j.ExternalJobId).HasMaxLength(100);
        b.Property(j => j.FileName).HasMaxLength(255);
        b.Property(j => j.Status).IsRequired();
        b.Property(j => j.ErrorMessage).HasMaxLength(500);

        b.HasIndex(j => new { j.PrinterId, j.CreatedAtUtc });
    }
}
