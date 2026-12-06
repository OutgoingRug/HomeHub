using HomeHub.Models.Devices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HomeHub.Data.Configurations;

public class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> b)
    {
        b.ToTable("Devices");
        b.HasKey(d => d.Id);

        b.Property(d => d.Name).HasMaxLength(100).IsRequired();
        b.Property(d => d.Description).HasMaxLength(500);
        b.Property(d => d.DeviceType).IsRequired();
        b.Property(d => d.Hostname).HasMaxLength(255);
        b.Property(d => d.IpAddress).HasMaxLength(45).IsUnicode(false);
        b.Property(d => d.MacAddress).HasMaxLength(17).IsUnicode(false);
        b.Property(d => d.Location).HasMaxLength(100);

        b.HasIndex(d => d.MacAddress)
            .IsUnique()
            .HasFilter("[MacAddress] IS NOT NULL");

        // 1 : 0..1 – zařízení má nejvýš jednoho agenta
        b.HasOne(d => d.Agent)
            .WithOne(a => a.Device)
            .HasForeignKey<Agent>(a => a.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);

        // 1 : 0..1 – tiskárna rozšiřuje zařízení
        b.HasOne(d => d.Printer)
            .WithOne(p => p.Device)
            .HasForeignKey<Models.Printing.Printer>(p => p.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasMany(d => d.Checks)
            .WithOne(c => c.Device)
            .HasForeignKey(c => c.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasMany(d => d.Components)
            .WithOne(c => c.Device)
            .HasForeignKey(c => c.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasMany(d => d.Services)
            .WithOne(s => s.Device)
            .HasForeignKey(s => s.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class AgentConfiguration : IEntityTypeConfiguration<Agent>
{
    public void Configure(EntityTypeBuilder<Agent> b)
    {
        b.ToTable("Agents");
        b.HasKey(a => a.Id);

        b.Property(a => a.ApiKeyHash).HasMaxLength(64).IsUnicode(false).IsFixedLength().IsRequired();
        b.Property(a => a.Version).HasMaxLength(50);
        b.Property(a => a.OperatingSystem).HasMaxLength(100);
        b.Property(a => a.Architecture).HasMaxLength(50);

        b.HasIndex(a => a.DeviceId).IsUnique();
        b.HasIndex(a => a.AgentIdentifier).IsUnique();
        b.HasIndex(a => a.ApiKeyHash).IsUnique();
    }
}

public class DeviceCheckConfiguration : IEntityTypeConfiguration<DeviceCheck>
{
    public void Configure(EntityTypeBuilder<DeviceCheck> b)
    {
        b.ToTable("DeviceChecks");
        b.HasKey(c => c.Id);

        b.Property(c => c.ErrorMessage).HasMaxLength(500);

        b.HasIndex(c => new { c.DeviceId, c.CheckedAtUtc });
    }
}

public class DeviceComponentConfiguration : IEntityTypeConfiguration<DeviceComponent>
{
    public void Configure(EntityTypeBuilder<DeviceComponent> b)
    {
        b.ToTable("DeviceComponents");
        b.HasKey(c => c.Id);

        b.Property(c => c.ComponentType).IsRequired();
        b.Property(c => c.Name).HasMaxLength(100).IsRequired();
        b.Property(c => c.Identifier).HasMaxLength(255);
        b.Property(c => c.Manufacturer).HasMaxLength(100);
        b.Property(c => c.Model).HasMaxLength(100);

        // Strom komponent. SQL Server nedovolí kaskádu na sebe sama → NO ACTION.
        b.HasOne(c => c.ParentComponent)
            .WithMany(c => c.Children)
            .HasForeignKey(c => c.ParentComponentId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(c => new { c.DeviceId, c.ParentComponentId });

        // Agent posílá komponenty podle Identifier → v rámci zařízení musí být unikátní.
        b.HasIndex(c => new { c.DeviceId, c.Identifier })
            .IsUnique()
            .HasFilter("[Identifier] IS NOT NULL");
    }
}
