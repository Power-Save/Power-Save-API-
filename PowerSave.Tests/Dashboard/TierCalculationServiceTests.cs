using System;
using PowerSave.Application.Services;
using PowerSave.Domain.Enums;
using Xunit;

namespace PowerSave.Tests.Dashboard;

public class TierCalculationServiceTests
{
    private readonly TierCalculationService _service = new();

    [Theory]
    [InlineData(0, 1, 0.68, 0.00)]
    [InlineData(50, 1, 0.68, 34.00)]
    [InlineData(80, 2, 0.87, 60.10)]
    [InlineData(100, 2, 0.87, 77.50)]
    [InlineData(101, 3, 1.06, 107.06)]
    [InlineData(130, 3, 1.06, 137.80)]
    [InlineData(200, 3, 1.06, 212.00)]
    [InlineData(300, 4, 1.74, 386.00)]
    [InlineData(350, 4, 1.74, 473.00)]
    [InlineData(650, 5, 2.18, 1127.00)]
    [InlineData(651, 6, 2.35, 1529.85)]
    [InlineData(1000, 6, 2.35, 2350.00)]
    [InlineData(1001, 7, 2.89, 2892.89)]
    public void Calculate_All7TiersAndJumpBoundaries_ReturnsExactDecimalBills(
        decimal kwh,
        int expectedTier,
        decimal expectedPricePerKwh,
        decimal expectedBillEgp)
    {
        var result = _service.Calculate(kwh);

        Assert.Equal(expectedTier, result.TierNumber);
        Assert.Equal(expectedPricePerKwh, result.PricePerKwh);
        Assert.Equal(expectedBillEgp, result.BillAmountEgp);
        Assert.Equal(7, result.AllTiers.Count);
    }

    [Fact]
    public void Calculate_TierProgressMetrics_ComputesUsedAndRemainingBeforeNextTier()
    {
        var tier2 = _service.Calculate(80m);
        Assert.Equal(51m, tier2.TierMinKwh);
        Assert.Equal(100m, tier2.TierMaxKwh);
        Assert.Equal(60.00m, tier2.UsedPercentageInTier);
        Assert.Equal(40.00m, tier2.RemainingPercentageInTier);
        Assert.Equal(20.00m, tier2.KwhLeftBeforeNextTier);

        var tier7 = _service.Calculate(1200m);
        Assert.Equal(7, tier7.TierNumber);
        Assert.Null(tier7.TierMaxKwh);
        Assert.Equal(100m, tier7.UsedPercentageInTier);
        Assert.Equal(0m, tier7.RemainingPercentageInTier);
        Assert.Equal(0m, tier7.KwhLeftBeforeNextTier);
    }

    [Fact]
    public void CalculatePrepaidJumpSummary_CrossingJumpThresholds_ComputesLumpSumAndServiceFees()
    {
        var jump100 = _service.CalculatePrepaidJumpSummary(MeterType.Card, 95m, 105m);
        Assert.True(jump100.IsCardMeter);
        Assert.Equal(1, jump100.CycleResetDay);
        Assert.Equal(101, jump100.CrossedJumpThreshold);
        Assert.Equal(28.50m, jump100.LumpSumTierDifferenceEgp);
        Assert.Equal(6.00m, jump100.ServiceFeeEgp);
        Assert.Equal(34.50m, jump100.TotalJumpDeductionEgp);

        var jump650 = _service.CalculatePrepaidJumpSummary(MeterType.Card, 640m, 655m);
        Assert.Equal(651, jump650.CrossedJumpThreshold);
        Assert.Equal(400.50m, jump650.LumpSumTierDifferenceEgp);
        Assert.Equal(25.00m, jump650.ServiceFeeEgp);
        Assert.Equal(425.50m, jump650.TotalJumpDeductionEgp);

        var jump1000 = _service.CalculatePrepaidJumpSummary(MeterType.Card, 990m, 1005m);
        Assert.Equal(1001, jump1000.CrossedJumpThreshold);
        Assert.Equal(540.00m, jump1000.LumpSumTierDifferenceEgp);
        Assert.Equal(40.00m, jump1000.ServiceFeeEgp);
        Assert.Equal(580.00m, jump1000.TotalJumpDeductionEgp);
    }

    [Fact]
    public void ResolveBillingCycle_CardMeterResetsOnFirstOfMonth()
    {
        var (start, end, nextReset) = _service.ResolveBillingCycle(MeterType.Card, 15, 2026, 12);

        Assert.Equal(new DateTime(2026, 12, 1), start.Date);
        Assert.Equal(new DateTime(2026, 12, 31), end.Date);
        Assert.Equal(new DateTime(2027, 1, 1), nextReset!.Value.Date);
    }

    [Fact]
    public void EvaluateTierCrossWarning_Within2To3DaysBeforeCrossingIntoTier3Plus_TriggersWarning()
    {
        // UC-04 scenario: current 80 kWh (Tier 2), forecast 130 kWh (Tier 3), daily burn 10 kWh => 20 kWh left => 2 days to cross.
        var warning = _service.EvaluateTierCrossWarning(
            currentUsageKwh: 80m,
            forecastUsageKwh: 130m,
            dailyBurnKwh: 10m,
            daysRemainingInCycle: 5);

        Assert.True(warning.HasWarning);
        Assert.Equal(2, warning.CurrentTier);
        Assert.Equal(3, warning.NextTier);
        Assert.Equal(20.00m, warning.KwhLeft);
        Assert.Equal(2, warning.EstimatedDaysToCross);
        Assert.Contains("2", warning.WarningMessage);
        Assert.Contains("3", warning.WarningMessage);
        Assert.Contains("20", warning.WarningMessage);

        // Farther than 3 days before crossing -> should NOT warn yet
        var farWarning = _service.EvaluateTierCrossWarning(
            currentUsageKwh: 60m,
            forecastUsageKwh: 130m,
            dailyBurnKwh: 5m,
            daysRemainingInCycle: 14);

        Assert.False(farWarning.HasWarning);
    }
}
