using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PowerSave.Domain.Entities;

namespace PowerSave.Infrastructure.Persistence.Configurations;

public class DashboardCalculationJobConfiguration : IEntityTypeConfiguration<DashboardCalculationJob>
{
    public void Configure(EntityTypeBuilder<DashboardCalculationJob> builder)
    {
        builder.ToTable("DashboardCalculationJobs");

        builder.HasKey(j => j.Id);

        builder.Property(j => j.CurrentStep)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(j => j.ErrorMessage)
            .HasMaxLength(500);

        builder.HasIndex(j => new { j.UserId, j.CreatedAtUtc });

        builder.HasOne(j => j.User)
            .WithMany()
            .HasForeignKey(j => j.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
