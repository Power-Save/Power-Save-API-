using System;
using PowerSave.Domain.Enums;

namespace PowerSave.Domain.Entities;

public class DashboardSnapshot
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public int Year { get; set; }
    public int Month { get; set; }
    public DateTime CycleStartDate { get; set; }
    public DateTime CycleEndDate { get; set; }

    public MeterType MeterType { get; set; }
    public int BillPaymentDay { get; set; }

    public decimal DailyAverageKwh { get; set; }
    public decimal CurrentConsumedKwh { get; set; }
    public decimal ExpectedConsumptionKwh { get; set; }

    public decimal CurrentBillEgp { get; set; }
    public decimal ExpectedBillEgp { get; set; }

    public int CurrentTierNumber { get; set; }
    public decimal CurrentTierPricePerKwh { get; set; }
    public decimal CurrentTierMinKwh { get; set; }
    public decimal? CurrentTierMaxKwh { get; set; }
    public decimal CurrentTierUsedPercentage { get; set; }
    public decimal RemainingPercentageInTier { get; set; }
    public decimal KwhLeftBeforeNextTier { get; set; }

    public int ExpectedTierNumber { get; set; }

    public bool HasHighConsumptionWarning { get; set; }
    public int? WarningCurrentTier { get; set; }
    public int? WarningNextTier { get; set; }
    public decimal? WarningKwhLeft { get; set; }
    public int? WarningDaysUntilCross { get; set; }
    public string? WarningMessage { get; set; }

    public DateTime? PrepaidNextResetDate { get; set; }
    public decimal? PrepaidLumpSumDifferenceEgp { get; set; }
    public decimal? PrepaidServiceFeeEgp { get; set; }

    public decimal? PreviousMonthConsumptionKwh { get; set; }
    public decimal? ComparisonPercentage { get; set; }
    public bool IsBetterPerformance { get; set; }

    public string? SavingTipText { get; set; }
    public string TopAppliancesJson { get; set; } = "[]";

    public DateTime CalculatedAtUtc { get; set; }
    public DateTime LastUpdatedAtUtc { get; set; }

    public ApplicationUser User { get; set; } = null!;
}
