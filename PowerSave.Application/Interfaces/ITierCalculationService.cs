using System;
using System.Collections.Generic;
using PowerSave.Application.DTOs;
using PowerSave.Domain.Enums;

namespace PowerSave.Application.Interfaces;

/// <summary>
/// Official Egyptian residential electricity 7-tier calculation engine (decimal precision).
/// </summary>
public interface ITierCalculationService
{
    IReadOnlyList<TierReferenceDto> GetAllTiers();

    TierCalculationResultDto Calculate(decimal kwh);

    decimal EstimateKwhFromBill(decimal billAmountEgp);

    PrepaidJumpSummaryDto CalculatePrepaidJumpSummary(
        MeterType meterType,
        decimal previousCycleKwh,
        decimal newCycleKwh);

    TierCrossWarningDto EvaluateTierCrossWarning(
        decimal currentUsageKwh,
        decimal forecastUsageKwh,
        decimal dailyBurnKwh,
        int daysRemainingInCycle);

    (DateTime CycleStartDate, DateTime CycleEndDate, DateTime? NextCardResetDate) ResolveBillingCycle(
        MeterType meterType,
        int billPaymentDay,
        int year,
        int month);
}
