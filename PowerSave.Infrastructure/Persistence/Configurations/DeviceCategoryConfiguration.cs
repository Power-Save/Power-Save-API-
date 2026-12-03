using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PowerSave.Domain.Entities;

namespace PowerSave.Infrastructure.Persistence.Configurations;

public class DeviceCategoryConfiguration : IEntityTypeConfiguration<DeviceCategory>
{
    public void Configure(EntityTypeBuilder<DeviceCategory> builder)
    {
        builder.ToTable("DeviceCategories");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.NameAr)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(c => c.NameEn)
            .HasMaxLength(150)
            .IsRequired();

        builder.HasIndex(c => c.NameAr)
            .IsUnique();

        builder.HasIndex(c => c.DisplayOrder);
    }
}
