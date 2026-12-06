using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Common.Interfaces;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.Common.Models;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;
using PowerSave.Domain.Entities;
using PowerSave.Domain.Enums;

namespace PowerSave.Application.Services;

public class DashboardQueryService : IDashboardQueryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IPowerSaveDbContext _dbContext;
    private readonly ITierCalculationService _tierService;
    private readonly IDashboardCalculationService _calculationService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public DashboardQueryService(
        IPowerSaveDbContext dbContext,
        ITierCalculationService tierService,
        IDashboardCalculationService calculationService,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _tierService = tierService;
        _calculationService = calculationService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<Result<DashboardResponseDto>> GetDashboardAsync(
        Guid currentUserId,
        Guid homeOwnerId,
        int? month,
        int? year,
        CancellationToken cancellationToken = default)
    {
        var now = _dateTimeProvider.UtcNow;
        var targetMonth = month ?? now.Month;
        var targetYear = year ?? now.Year;

        if (targetMonth < 1 || targetMonth > 12 || targetYear < 2000 || targetYear > 2100)
        {
            return Result<DashboardResponseDto>.Failure(AuthErrorCode.GeneralError, 400, "الشهر أو السنة المحددة غير صالحة.");
        }

        var currentUser = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);

        if (currentUser is null)
        {
            return Result<DashboardResponseDto>.Failure(AuthErrorCode.UserNotFound, 404);
        }

        // AC-1.2: Load pre-computed snapshot directly from database without recalculating on GET.
        var snapshot = await _dbContext.DashboardSnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == homeOwnerId && s.Year == targetYear && s.Month == targetMonth, cancellationToken);

        bool isFromPrecomputed = true;
        if (snapshot is null)
        {
            snapshot = await _calculationService.ComputeAndSaveSnapshotAsync(homeOwnerId, targetYear, targetMonth, cancellationToken);
            isFromPrecomputed = false;
        }

        var topAppliances = string.IsNullOrWhiteSpace(snapshot.TopAppliancesJson)
            ? new List<TopApplianceDto>()
            : JsonSerializer.Deserialize<List<TopApplianceDto>>(snapshot.TopAppliancesJson, JsonOptions) ?? new List<TopApplianceDto>();

        var allTiers = _tierService.GetAllTiers();
        var tierRef = allTiers.FirstOrDefault(t => t.TierNumber == snapshot.CurrentTierNumber) ?? allTiers[0];

        var notifications = currentUser.NotificationsEnabled
            ? await _dbContext.UserNotifications
                .AsNoTracking()
                .Where(n => n.UserId == homeOwnerId && n.BillingYear == targetYear && n.BillingMonth == targetMonth)
                .OrderByDescending(n => n.CreatedAtUtc)
                .Select(n => new UserNotificationDto
                {
                    Id = n.Id,
                    NotificationType = n.NotificationType,
                    Title = n.Title,
                    Message = n.Message,
                    CurrentTier = n.CurrentTier,
                    NextTier = n.NextTier,
                    KwhLeft = n.KwhLeft,
                    IsRead = n.IsRead,
                    CreatedAtUtc = n.CreatedAtUtc
                })
                .ToListAsync(cancellationToken)
            : new List<UserNotificationDto>();

        string? directionLabel = null;
        if (snapshot.ComparisonPercentage.HasValue)
        {
            var pct = snapshot.ComparisonPercentage.Value;
            directionLabel = pct < 0m
                ? $"{Math.Abs(pct):0.#}% lower"
                : pct > 0m
                    ? $"{pct:0.#}% higher"
                    : "0% change";
        }

        var response = new DashboardResponseDto
        {
            Header = new DashboardHeaderDto
            {
                UserId = currentUser.Id,
                HomeOwnerId = homeOwnerId,
                Username = currentUser.UserName ?? string.Empty,
                DisplayName = !string.IsNullOrWhiteSpace(currentUser.FullName)
                    ? currentUser.FullName!
                    : (currentUser.UserName ?? string.Empty),
                AvatarUrl = currentUser.AvatarUrl,
                Role = currentUser.Role.ToString(),
                Theme = currentUser.Theme.ToString(),
                NotificationsEnabled = currentUser.NotificationsEnabled,
                UnreadNotificationsCount = notifications.Count(n => !n.IsRead)
            },
            Summary = new DashboardSummaryDto
            {
                Year = snapshot.Year,
                Month = snapshot.Month,
                CycleStartDate = snapshot.CycleStartDate,
                CycleEndDate = snapshot.CycleEndDate,
                MeterType = snapshot.MeterType,
                BillPaymentDay = snapshot.BillPaymentDay,
                DailyAverageKwh = snapshot.DailyAverageKwh,
                CurrentConsumedKwh = snapshot.CurrentConsumedKwh,
                ExpectedConsumptionKwh = snapshot.ExpectedConsumptionKwh,
                CurrentBillEgp = snapshot.CurrentBillEgp,
                ExpectedBillEgp = snapshot.ExpectedBillEgp
            },
            TierInfo = new DashboardTierProgressDto
            {
                CurrentTierNumber = snapshot.CurrentTierNumber,
                CurrentTierNameAr = tierRef.NameAr,
                CurrentTierNameEn = tierRef.NameEn,
                CurrentTierPricePerKwh = snapshot.CurrentTierPricePerKwh,
                TierMinKwh = snapshot.CurrentTierMinKwh,
                TierMaxKwh = snapshot.CurrentTierMaxKwh,
                UsedPercentageInTier = snapshot.CurrentTierUsedPercentage,
                RemainingPercentageInTier = snapshot.RemainingPercentageInTier,
                KwhLeftBeforeNextTier = snapshot.KwhLeftBeforeNextTier,
                ExpectedTierNumber = snapshot.ExpectedTierNumber,
                Tiers = allTiers
            },
            TopAppliances = topAppliances,
            Comparison = new DashboardComparisonDto
            {
                PreviousMonthConsumptionKwh = snapshot.PreviousMonthConsumptionKwh,
                CurrentExpectedConsumptionKwh = snapshot.ExpectedConsumptionKwh,
                PercentageChange = snapshot.ComparisonPercentage,
                DirectionLabel = directionLabel,
                IsBetterPerformance = snapshot.IsBetterPerformance,
                BadgeText = snapshot.IsBetterPerformance ? "Better performance this month" : null,
                SavingTip = snapshot.SavingTipText
            },
            HighConsumptionWarning = new TierCrossWarningDto
            {
                HasWarning = snapshot.HasHighConsumptionWarning,
                CurrentTier = snapshot.WarningCurrentTier,
                NextTier = snapshot.WarningNextTier,
                KwhLeft = snapshot.WarningKwhLeft,
                EstimatedDaysToCross = snapshot.WarningDaysUntilCross,
                WarningMessage = snapshot.WarningMessage
            },
            PrepaidMeterDetails = snapshot.MeterType == MeterType.Card && snapshot.PrepaidNextResetDate.HasValue
                ? new PrepaidMeterCycleDto
                {
                    NextResetDate = snapshot.PrepaidNextResetDate.Value,
                    DaysUntilReset = Math.Max(0, (int)(snapshot.PrepaidNextResetDate.Value.Date - now.Date).TotalDays),
                    LumpSumTierDifferenceEgp = snapshot.PrepaidLumpSumDifferenceEgp ?? 0m,
                    ServiceFeeEgp = snapshot.PrepaidServiceFeeEgp ?? 0m,
                    TotalJumpDeductionEgp = (snapshot.PrepaidLumpSumDifferenceEgp ?? 0m) + (snapshot.PrepaidServiceFeeEgp ?? 0m)
                }
                : null,
            Notifications = notifications,
            EstimateNote = AuthMessages.DashboardEstimateDisclaimer,
            CalculatedAtUtc = snapshot.CalculatedAtUtc,
            IsFromPrecomputedSnapshot = isFromPrecomputed
        };

        return Result<DashboardResponseDto>.Success(response);
    }
}
