using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PowerSave.Domain.Entities;

namespace PowerSave.Infrastructure.Persistence.Configurations;

public class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.ToTable("Devices");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Source)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(d => d.Brand)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(d => d.Model)
            .HasMaxLength(150);

        builder.Property(d => d.ProductName)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(d => d.ProductNameOriginal)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(d => d.Resolution)
            .HasMaxLength(50);

        builder.Property(d => d.DisplayTechnology)
            .HasMaxLength(50);

        builder.Property(d => d.PowerSource)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(d => d.EnergyClass)
            .HasMaxLength(20);

        builder.Property(d => d.CapacityUnit)
            .HasMaxLength(50);

        builder.Property(d => d.WattsSource)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(d => d.ProductUrl)
            .HasMaxLength(1000)
            .IsRequired();

        builder.HasIndex(d => d.ProductUrl)
            .IsUnique();

        builder.HasIndex(d => d.CategoryId);
        builder.HasIndex(d => d.Brand);
        builder.HasIndex(d => d.Model);
        builder.HasIndex(d => new { d.Brand, d.Model });

        builder.HasOne(d => d.Category)
            .WithMany(c => c.Devices)
            .HasForeignKey(d => d.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
