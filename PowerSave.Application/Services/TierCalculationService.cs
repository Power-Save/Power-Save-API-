using System;
using System.Collections.Generic;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;
using PowerSave.Domain.Enums;

namespace PowerSave.Application.Services;

public sealed class TierCalculationService : ITierCalculationService
{
    private static readonly IReadOnlyList<TierReferenceDto> Tiers =
    [
        new TierReferenceDto
        {
            TierNumber = 1,
            NameAr = "الشريحة الأولى",
            NameEn = "Tier 1",
            RangeDescription = "0 to 50 kWh",
            MinKwh = 0m,
            MaxKwh = 50m,
            PricePerKwh = 0.68m,
            IsJumpTier = false,
            CustomerServiceFeeEgp = 1.00m
        },
        new TierReferenceDto
        {
            TierNumber = 2,
            NameAr = "الشريحة الثانية",
            NameEn = "Tier 2",
            RangeDescription = "51 to 100 kWh",
            MinKwh = 51m,
            MaxKwh = 100m,
            PricePerKwh = 0.87m,
            IsJumpTier = false,
            CustomerServiceFeeEgp = 2.00m
        },
        new TierReferenceDto
        {
            TierNumber = 3,
            NameAr = "الشريحة الثالثة",
            NameEn = "Tier 3",
            RangeDescription = "0 to 200 kWh (when above 100)",
            MinKwh = 0m,
            MaxKwh = 200m,
            PricePerKwh = 1.06m,
            IsJumpTier = true,
            CustomerServiceFeeEgp = 6.00m
        },
        new TierReferenceDto
        {
            TierNumber = 4,
            NameAr = "الشريحة الرابعة",
            NameEn = "Tier 4",
            RangeDescription = "201 to 350 kWh",
            MinKwh = 201m,
            MaxKwh = 350m,
            PricePerKwh = 1.74m,
            IsJumpTier = false,
            CustomerServiceFeeEgp = 11.00m
        },
        new TierReferenceDto
        {
            TierNumber = 5,
            NameAr = "الشريحة الخامسة",
            NameEn = "Tier 5",
            RangeDescription = "351 to 650 kWh",
            MinKwh = 351m,
            MaxKwh = 650m,
            PricePerKwh = 2.18m,
            IsJumpTier = false,
            CustomerServiceFeeEgp = 15.00m
        },
        new TierReferenceDto
        {
            TierNumber = 6,
            NameAr = "الشريحة السادسة",
            NameEn = "Tier 6",
            RangeDescription = "0 to 1,000 kWh (when above 650)",
            MinKwh = 0m,
            MaxKwh = 1000m,
            PricePerKwh = 2.35m,
            IsJumpTier = true,
            CustomerServiceFeeEgp = 25.00m
        },
        new TierReferenceDto
        {
            TierNumber = 7,
            NameAr = "الشريحة السابعة",
            NameEn = "Tier 7",
            RangeDescription = "Over 1,000 kWh (from zero)",
            MinKwh = 0m,
            MaxKwh = null,
            PricePerKwh = 2.89m,
            IsJumpTier = true,
            CustomerServiceFeeEgp = 40.00m
        }
    ];

    public IReadOnlyList<TierReferenceDto> GetAllTiers() => Tiers;

    public TierCalculationResultDto Calculate(decimal kwh)
    {
        var normalizedKwh = kwh < 0m ? 0m : decimal.Round(kwh, 4, MidpointRounding.AwayFromZero);

        int tierNumber;
        decimal bill;
        decimal progressBaseMin;

        if (normalizedKwh <= 50m)
        {
            tierNumber = 1;
            bill = 0.68m * normalizedKwh;
            progressBaseMin = 0m;
        }
        else if (normalizedKwh <= 100m)
        {
            tierNumber = 2;
            bill = 34.00m + 0.87m * (normalizedKwh - 50m);
            progressBaseMin = 50m;
        }
        else if (normalizedKwh <= 200m)
        {
            tierNumber = 3;
            bill = 1.06m * normalizedKwh;
            progressBaseMin = 0m;
        }
        else if (normalizedKwh <= 350m)
        {
            tierNumber = 4;
            bill = 212.00m + 1.74m * (normalizedKwh - 200m);
            progressBaseMin = 200m;
        }
        else if (normalizedKwh <= 650m)
        {
            tierNumber = 5;
            bill = 473.00m + 2.18m * (normalizedKwh - 350m);
            progressBaseMin = 350m;
        }
        else if (normalizedKwh <= 1000m)
        {
            tierNumber = 6;
            bill = 2.35m * normalizedKwh;
            progressBaseMin = 0m;
        }
        else
        {
            tierNumber = 7;
            bill = 2.89m * normalizedKwh;
            progressBaseMin = 0m;
        }

        var tier = Tiers[tierNumber - 1];
        var roundedBill = decimal.Round(bill, 2, MidpointRounding.AwayFromZero);

        decimal usedPct;
        decimal remainingPct;
        decimal kwhLeft;

        if (tier.MaxKwh.HasValue)
        {
            var span = tier.MaxKwh.Value - progressBaseMin;
            var usedInSpan = Math.Clamp(normalizedKwh - progressBaseMin, 0m, span);
            usedPct = span > 0m ? decimal.Round((usedInSpan / span) * 100m, 2, MidpointRounding.AwayFromZero) : 0m;
            remainingPct = decimal.Round(100m - usedPct, 2, MidpointRounding.AwayFromZero);
            kwhLeft = decimal.Round(Math.Max(0m, tier.MaxKwh.Value - normalizedKwh), 2, MidpointRounding.AwayFromZero);
        }
        else
        {
            usedPct = 100m;
            remainingPct = 0m;
            kwhLeft = 0m;
        }

        return new TierCalculationResultDto
        {
            Kwh = decimal.Round(normalizedKwh, 2, MidpointRounding.AwayFromZero),
            BillAmountEgp = roundedBill,
            TierNumber = tier.TierNumber,
            TierNameAr = tier.NameAr,
            TierNameEn = tier.NameEn,
            PricePerKwh = tier.PricePerKwh,
            TierMinKwh = tier.MinKwh,
            TierMaxKwh = tier.MaxKwh,
            UsedPercentageInTier = usedPct,
            RemainingPercentageInTier = remainingPct,
            KwhLeftBeforeNextTier = kwhLeft,
            IsJumpTier = tier.IsJumpTier,
            AllTiers = Tiers
        };
    }

    public decimal EstimateKwhFromBill(decimal billAmountEgp)
    {
        if (billAmountEgp <= 0m)
        {
            return 0m;
        }

        decimal kwh;
        if (billAmountEgp <= 34.00m)
        {
            kwh = billAmountEgp / 0.68m;
        }
        else if (billAmountEgp <= 77.50m)
        {
            kwh = 50m + (billAmountEgp - 34.00m) / 0.87m;
        }
        else if (billAmountEgp <= 212.00m)
        {
            kwh = billAmountEgp / 1.06m;
        }
        else if (billAmountEgp <= 473.00m)
        {
            kwh = 200m + (billAmountEgp - 212.00m) / 1.74m;
        }
        else if (billAmountEgp <= 1127.00m)
        {
            kwh = 350m + (billAmountEgp - 473.00m) / 2.18m;
        }
        else if (billAmountEgp <= 2350.00m)
        {
            kwh = billAmountEgp / 2.35m;
        }
        else
        {
            kwh = billAmountEgp / 2.89m;
        }

        return decimal.Round(kwh, 2, MidpointRounding.AwayFromZero);
    }

    public PrepaidJumpSummaryDto CalculatePrepaidJumpSummary(
        MeterType meterType,
        decimal previousCycleKwh,
        decimal newCycleKwh)
    {
        var prev = Math.Max(0m, previousCycleKwh);
        var next = Math.Max(0m, newCycleKwh);
        var newResult = Calculate(next);
        var tierServiceFee = Tiers[newResult.TierNumber - 1].CustomerServiceFeeEgp;

        if (meterType != MeterType.Card)
        {
            return new PrepaidJumpSummaryDto
            {
                IsCardMeter = false,
                CycleResetDay = 1,
                PreviousKwh = decimal.Round(prev, 2, MidpointRounding.AwayFromZero),
                NewKwh = decimal.Round(next, 2, MidpointRounding.AwayFromZero),
                CrossedJumpThreshold = null,
                LumpSumTierDifferenceEgp = 0m,
                ServiceFeeEgp = 0m,
                TotalJumpDeductionEgp = 0m
            };
        }

        int? crossedThreshold = null;
        decimal lumpSumDiff = 0m;

        // When crossing 1,000 kWh (Tier 7 jump from zero @ 2.89 vs Tier 6 @ 2.35 at 1,000 kWh = 540.00 EGP)
        if (prev <= 1000m && next > 1000m)
        {
            crossedThreshold = 1001;
            var baselineAtThreshold = prev <= 650m
                ? Calculate(prev <= 100m ? 100m : 650m).BillAmountEgp
                : 2350.00m;
            lumpSumDiff = (2.89m * 1000m) - baselineAtThreshold;
        }
        // When crossing 650 kWh (Tier 6 jump from zero @ 2.35 at 650 = 1,527.50 vs Tier 5 @ 650 = 1,127.00 => 400.50 EGP)
        else if (prev <= 650m && next > 650m)
        {
            crossedThreshold = 651;
            var tier5At650 = 1127.00m;
            lumpSumDiff = (2.35m * 650m) - tier5At650;
        }
        // When crossing 100 kWh (Tier 3 jump from zero @ 1.06 at 100 = 106.00 vs Tier 2 @ 100 = 77.50 => 28.50 EGP)
        else if (prev <= 100m && next > 100m)
        {
            crossedThreshold = 101;
            var tier2At100 = 77.50m;
            lumpSumDiff = (1.06m * 100m) - tier2At100;
        }

        var roundedDiff = decimal.Round(Math.Max(0m, lumpSumDiff), 2, MidpointRounding.AwayFromZero);
        var appliedServiceFee = crossedThreshold.HasValue ? tierServiceFee : 0m;

        return new PrepaidJumpSummaryDto
        {
            IsCardMeter = true,
            CycleResetDay = 1,
            PreviousKwh = decimal.Round(prev, 2, MidpointRounding.AwayFromZero),
            NewKwh = decimal.Round(next, 2, MidpointRounding.AwayFromZero),
            CrossedJumpThreshold = crossedThreshold,
            LumpSumTierDifferenceEgp = roundedDiff,
            ServiceFeeEgp = appliedServiceFee,
            TotalJumpDeductionEgp = decimal.Round(roundedDiff + appliedServiceFee, 2, MidpointRounding.AwayFromZero)
        };
    }

    public TierCrossWarningDto EvaluateTierCrossWarning(
        decimal currentUsageKwh,
        decimal forecastUsageKwh,
        decimal dailyBurnKwh,
        int daysRemainingInCycle)
    {
        var currentResult = Calculate(currentUsageKwh);
        var forecastResult = Calculate(forecastUsageKwh);

        if (forecastResult.TierNumber < 3 || forecastResult.TierNumber <= currentResult.TierNumber || !currentResult.TierMaxKwh.HasValue)
        {
            return new TierCrossWarningDto { HasWarning = false };
        }

        var kwhLeftInCurrentTier = decimal.Round(Math.Max(0m, currentResult.TierMaxKwh.Value - currentUsageKwh), 2, MidpointRounding.AwayFromZero);
        var nextTierNumber = currentResult.TierNumber + 1;

        int? estimatedDaysToCross = null;
        if (dailyBurnKwh > 0m)
        {
            estimatedDaysToCross = (int)Math.Ceiling(kwhLeftInCurrentTier / dailyBurnKwh);
        }
        else if (daysRemainingInCycle > 0)
        {
            estimatedDaysToCross = daysRemainingInCycle;
        }

        // AC-3.2: Trigger 2-3 days before forecast crosses into a higher tier (starting from Tier 3).
        bool withinWarningWindow = estimatedDaysToCross.HasValue &&
                                   estimatedDaysToCross.Value >= 0 &&
                                   estimatedDaysToCross.Value <= 3;

        if (!withinWarningWindow)
        {
            return new TierCrossWarningDto { HasWarning = false };
        }

        var currentTierNameAr = Tiers[currentResult.TierNumber - 1].NameAr;
        var nextTierNameAr = Tiers[nextTierNumber - 1].NameAr;
        var message = $"تنبيه استهلاك مرتفع: أنت حالياً في {currentTierNameAr} (الشريحة {currentResult.TierNumber})، ومتبقي {kwhLeftInCurrentTier:0.##} كيلووات ساعة قبل الانتقال إلى {nextTierNameAr} (الشريحة {nextTierNumber}) خلال {estimatedDaysToCross.Value} أيام.";

        return new TierCrossWarningDto
        {
            HasWarning = true,
            CurrentTier = currentResult.TierNumber,
            NextTier = nextTierNumber,
            KwhLeft = kwhLeftInCurrentTier,
            EstimatedDaysToCross = estimatedDaysToCross,
            WarningMessage = message
        };
    }

    public (DateTime CycleStartDate, DateTime CycleEndDate, DateTime? NextCardResetDate) ResolveBillingCycle(
        MeterType meterType,
        int billPaymentDay,
        int year,
        int month)
    {
        var daysInMonth = DateTime.DaysInMonth(year, month);

        if (meterType == MeterType.Card)
        {
            var start = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
            var end = new DateTime(year, month, daysInMonth, 23, 59, 59, DateTimeKind.Utc);
            var nextReset = start.AddMonths(1);
            return (start, end, nextReset);
        }

        var clampedDay = Math.Clamp(billPaymentDay, 1, 31);
        var currentCyclePaymentDay = Math.Min(clampedDay, daysInMonth);
        var cycleEnd = new DateTime(year, month, currentCyclePaymentDay, 23, 59, 59, DateTimeKind.Utc);

        var prevMonthDate = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-1);
        var prevDays = DateTime.DaysInMonth(prevMonthDate.Year, prevMonthDate.Month);
        var prevPaymentDay = Math.Min(clampedDay, prevDays);
        var cycleStart = new DateTime(prevMonthDate.Year, prevMonthDate.Month, prevPaymentDay, 0, 0, 0, DateTimeKind.Utc);

        return (cycleStart, cycleEnd, null);
    }
}
