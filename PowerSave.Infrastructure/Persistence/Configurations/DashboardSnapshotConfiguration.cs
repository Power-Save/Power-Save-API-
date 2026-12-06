using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PowerSave.Domain.Entities;

namespace PowerSave.Infrastructure.Persistence.Configurations;

public class DashboardSnapshotConfiguration : IEntityTypeConfiguration<DashboardSnapshot>
{
    public void Configure(EntityTypeBuilder<DashboardSnapshot> builder)
    {
        builder.ToTable("DashboardSnapshots");

        builder.HasKey(s => s.Id);

        builder.HasIndex(s => new { s.UserId, s.Year, s.Month })
            .IsUnique();

        builder.Property(s => s.DailyAverageKwh).HasPrecision(18, 4);
        builder.Property(s => s.CurrentConsumedKwh).HasPrecision(18, 2);
        builder.Property(s => s.ExpectedConsumptionKwh).HasPrecision(18, 2);
        builder.Property(s => s.CurrentBillEgp).HasPrecision(18, 2);
        builder.Property(s => s.ExpectedBillEgp).HasPrecision(18, 2);
        builder.Property(s => s.CurrentTierPricePerKwh).HasPrecision(18, 2);
        builder.Property(s => s.CurrentTierMinKwh).HasPrecision(18, 2);
        builder.Property(s => s.CurrentTierMaxKwh).HasPrecision(18, 2);
        builder.Property(s => s.CurrentTierUsedPercentage).HasPrecision(5, 2);
        builder.Property(s => s.RemainingPercentageInTier).HasPrecision(5, 2);
        builder.Property(s => s.KwhLeftBeforeNextTier).HasPrecision(18, 2);
        builder.Property(s => s.WarningKwhLeft).HasPrecision(18, 2);
        builder.Property(s => s.PrepaidLumpSumDifferenceEgp).HasPrecision(18, 2);
        builder.Property(s => s.PrepaidServiceFeeEgp).HasPrecision(18, 2);
        builder.Property(s => s.PreviousMonthConsumptionKwh).HasPrecision(18, 2);
        builder.Property(s => s.ComparisonPercentage).HasPrecision(6, 2);

        builder.Property(s => s.WarningMessage)
            .HasMaxLength(500);

        builder.Property(s => s.SavingTipText)
            .HasMaxLength(500);

        builder.Property(s => s.TopAppliancesJson)
            .IsRequired();

        builder.HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
