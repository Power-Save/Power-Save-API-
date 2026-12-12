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

public class DashboardCalculationService : IDashboardCalculationService
{
    private const string HighConsumptionWarningType = "HIGH_CONSUMPTION_TIER_WARNING";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IPowerSaveDbContext _dbContext;
    private readonly ITierCalculationService _tierService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ICalculationJobQueue? _jobQueue;

    public DashboardCalculationService(
        IPowerSaveDbContext dbContext,
        ITierCalculationService tierService,
        IDateTimeProvider dateTimeProvider,
        ICalculationJobQueue? jobQueue = null)
    {
        _dbContext = dbContext;
        _tierService = tierService;
        _dateTimeProvider = dateTimeProvider;
        _jobQueue = jobQueue;
    }

    public async Task<Guid> TriggerBackgroundCalculationAsync(Guid homeOwnerId, CancellationToken cancellationToken = default)
    {
        var now = _dateTimeProvider.UtcNow;

        var job = new DashboardCalculationJob
        {
            Id = Guid.NewGuid(),
            UserId = homeOwnerId,
            Status = CalculationJobStatus.Queued,
            CurrentStep = nameof(CalculationJobStatus.Queued),
            ProgressPercentage = 0,
            ErrorMessage = null,
            AttemptCount = 1,
            CreatedAtUtc = now,
            LastUpdatedAtUtc = now
        };

        _dbContext.DashboardCalculationJobs.Add(job);
        await _dbContext.SaveChangesAsync(cancellationToken);

        if (_jobQueue is not null)
        {
            await _jobQueue.EnqueueAsync(job.Id, cancellationToken);
        }

        return job.Id;
    }

    public async Task<Result<CalculationStatusResponseDto>> GetCalculationStatusAsync(Guid homeOwnerId, CancellationToken cancellationToken = default)
    {
        var job = await _dbContext.DashboardCalculationJobs
            .AsNoTracking()
            .Where(j => j.UserId == homeOwnerId)
            .OrderByDescending(j => j.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (job is null)
        {
            var hasSnapshot = await _dbContext.DashboardSnapshots
                .AsNoTracking()
                .AnyAsync(s => s.UserId == homeOwnerId, cancellationToken);

            var status = hasSnapshot ? CalculationJobStatus.Completed : CalculationJobStatus.Queued;
            return Result<CalculationStatusResponseDto>.Success(BuildStatusDto(new DashboardCalculationJob
            {
                Id = Guid.Empty,
                UserId = homeOwnerId,
                Status = status,
                CurrentStep = status.ToString(),
                ProgressPercentage = hasSnapshot ? 100 : 0,
                AttemptCount = hasSnapshot ? 1 : 0,
                CreatedAtUtc = _dateTimeProvider.UtcNow
            }));
        }

        return Result<CalculationStatusResponseDto>.Success(BuildStatusDto(job));
    }

    public async Task<Result<CalculationStatusResponseDto>> RetryCalculationAsync(Guid homeOwnerId, CancellationToken cancellationToken = default)
    {
        var now = _dateTimeProvider.UtcNow;
        var latestJob = await _dbContext.DashboardCalculationJobs
            .Where(j => j.UserId == homeOwnerId)
            .OrderByDescending(j => j.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestJob is not null && latestJob.Status is CalculationJobStatus.Queued
            or CalculationJobStatus.ReviewingHomeData
            or CalculationJobStatus.CalculatingApplianceConsumption
            or CalculationJobStatus.EstimatingBillAndTier)
        {
            return Result<CalculationStatusResponseDto>.Success(BuildStatusDto(latestJob), 200, "عملية الحساب قيد التنفيذ بالفعل.");
        }

        var nextAttempt = (latestJob?.AttemptCount ?? 0) + 1;
        var job = new DashboardCalculationJob
        {
            Id = Guid.NewGuid(),
            UserId = homeOwnerId,
            Status = CalculationJobStatus.Queued,
            CurrentStep = nameof(CalculationJobStatus.Queued),
            ProgressPercentage = 0,
            ErrorMessage = null,
            AttemptCount = nextAttempt,
            CreatedAtUtc = now,
            LastUpdatedAtUtc = now
        };

        _dbContext.DashboardCalculationJobs.Add(job);
        await _dbContext.SaveChangesAsync(cancellationToken);

        if (_jobQueue is not null)
        {
            await _jobQueue.EnqueueAsync(job.Id, cancellationToken);
        }

        return Result<CalculationStatusResponseDto>.Success(BuildStatusDto(job), 200, "تمت إعادة بدء تجهيز لوحتك.");
    }

    public async Task ProcessJobAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await _dbContext.DashboardCalculationJobs
            .FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);
        if (job is null)
        {
            return;
        }

        try
        {
            var now = _dateTimeProvider.UtcNow;
            job.Status = CalculationJobStatus.ReviewingHomeData;
            job.CurrentStep = nameof(CalculationJobStatus.ReviewingHomeData);
            job.ProgressPercentage = 25;
            job.StartedAtUtc ??= now;
            job.ErrorMessage = null;
            job.LastUpdatedAtUtc = now;
            await _dbContext.SaveChangesAsync(cancellationToken);

            var homeData = await LoadHomeDataAsync(job.UserId, cancellationToken);

            now = _dateTimeProvider.UtcNow;
            job.Status = CalculationJobStatus.CalculatingApplianceConsumption;
            job.CurrentStep = nameof(CalculationJobStatus.CalculatingApplianceConsumption);
            job.ProgressPercentage = 60;
            job.LastUpdatedAtUtc = now;
            await _dbContext.SaveChangesAsync(cancellationToken);

            var applianceMetrics = await ComputeApplianceMetricsAsync(job.UserId, cancellationToken);

            now = _dateTimeProvider.UtcNow;
            job.Status = CalculationJobStatus.EstimatingBillAndTier;
            job.CurrentStep = nameof(CalculationJobStatus.EstimatingBillAndTier);
            job.ProgressPercentage = 85;
            job.LastUpdatedAtUtc = now;
            await _dbContext.SaveChangesAsync(cancellationToken);

            await SaveSnapshotCoreAsync(job.UserId, now.Year, now.Month, homeData, applianceMetrics, cancellationToken);

            now = _dateTimeProvider.UtcNow;
            job.Status = CalculationJobStatus.Completed;
            job.CurrentStep = nameof(CalculationJobStatus.Completed);
            job.ProgressPercentage = 100;
            job.CompletedAtUtc = now;
            job.LastUpdatedAtUtc = now;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            job.Status = CalculationJobStatus.Failed;
            job.CurrentStep = nameof(CalculationJobStatus.Failed);
            job.ErrorMessage = AuthMessages.GetArabicMessage(AuthErrorCode.CalculationFailed);
            job.LastUpdatedAtUtc = _dateTimeProvider.UtcNow;
            await _dbContext.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<DashboardSnapshot> RecalculateCurrentCycleAsync(Guid homeOwnerId, CancellationToken cancellationToken = default)
    {
        var now = _dateTimeProvider.UtcNow;
        var snapshot = await ComputeAndSaveSnapshotAsync(homeOwnerId, now.Year, now.Month, cancellationToken);

        var latestJob = await _dbContext.DashboardCalculationJobs
            .Where(j => j.UserId == homeOwnerId)
            .OrderByDescending(j => j.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestJob is null)
        {
            _dbContext.DashboardCalculationJobs.Add(new DashboardCalculationJob
            {
                Id = Guid.NewGuid(),
                UserId = homeOwnerId,
                Status = CalculationJobStatus.Completed,
                CurrentStep = nameof(CalculationJobStatus.Completed),
                ProgressPercentage = 100,
                AttemptCount = 1,
                CreatedAtUtc = now,
                StartedAtUtc = now,
                CompletedAtUtc = now,
                LastUpdatedAtUtc = now
            });
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        else if (latestJob.Status != CalculationJobStatus.Completed)
        {
            latestJob.Status = CalculationJobStatus.Completed;
            latestJob.CurrentStep = nameof(CalculationJobStatus.Completed);
            latestJob.ProgressPercentage = 100;
            latestJob.ErrorMessage = null;
            latestJob.CompletedAtUtc = now;
            latestJob.LastUpdatedAtUtc = now;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return snapshot;
    }

    public async Task<DashboardSnapshot> ComputeAndSaveSnapshotAsync(
        Guid homeOwnerId,
        int year,
        int month,
        CancellationToken cancellationToken = default)
    {
        var homeData = await LoadHomeDataAsync(homeOwnerId, cancellationToken);
        var applianceMetrics = await ComputeApplianceMetricsAsync(homeOwnerId, cancellationToken);
        return await SaveSnapshotCoreAsync(homeOwnerId, year, month, homeData, applianceMetrics, cancellationToken);
    }

    private async Task<HomeContextData> LoadHomeDataAsync(Guid homeOwnerId, CancellationToken cancellationToken)
    {
        var household = await _dbContext.HouseholdProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(h => h.UserId == homeOwnerId, cancellationToken);

        var lifestyle = await _dbContext.LifestyleProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.UserId == homeOwnerId, cancellationToken);

        var meter = await _dbContext.MeterSetups
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.UserId == homeOwnerId, cancellationToken);

        var savingTarget = await _dbContext.SavingTargets
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == homeOwnerId, cancellationToken);

        return new HomeContextData(household, lifestyle, meter, savingTarget);
    }

    private async Task<List<ApplianceConsumptionMetric>> ComputeApplianceMetricsAsync(Guid homeOwnerId, CancellationToken cancellationToken)
    {
        var appliances = await _dbContext.UserAppliances
            .AsNoTracking()
            .Where(u => u.UserId == homeOwnerId)
            .OrderBy(u => u.SequenceNumber)
            .ToListAsync(cancellationToken);

        if (appliances.Count == 0)
        {
            return new List<ApplianceConsumptionMetric>();
        }

        var catalogIds = appliances
            .Where(a => a.ApplianceCatalogId.HasValue)
            .Select(a => a.ApplianceCatalogId!.Value)
            .Distinct()
            .ToList();

        var catalogs = catalogIds.Count > 0
            ? await _dbContext.ApplianceCatalogs
                .AsNoTracking()
                .Where(c => catalogIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, cancellationToken)
            : new Dictionary<Guid, ApplianceCatalog>();

        var typeCounters = new Dictionary<string, int>(StringComparer.Ordinal);
        var metrics = new List<ApplianceConsumptionMetric>(appliances.Count);

        foreach (var ua in appliances)
        {
            var typeKey = ua.ApplianceCatalogId.HasValue
                ? ua.ApplianceCatalogId.Value.ToString()
                : $"custom:{(ua.CustomName ?? "جهاز").Trim()}";

            typeCounters.TryGetValue(typeKey, out var countInType);
            countInType++;
            typeCounters[typeKey] = countInType;

            var nameAr = ua.ApplianceCatalogId.HasValue && catalogs.TryGetValue(ua.ApplianceCatalogId.Value, out var cat)
                ? cat.NameAr
                : (ua.CustomName ?? "جهاز");

            var effectiveHours = Math.Clamp((decimal)(ua.RecordedOperatingHours ?? ua.DailyOperatingHours), 0m, 24m);
            var dutyCycle = ua.DutyCycle > 0 ? (decimal)ua.DutyCycle : 1.0m;

            decimal dailyKwh;
            if (!ua.IsOn)
            {
                dailyKwh = 0m;
            }
            else if (ua.QuestionAdjustedDailyKwh.HasValue)
            {
                dailyKwh = Math.Max(0m, (decimal)ua.QuestionAdjustedDailyKwh.Value);
            }
            else if (ua.ParetoTier > 1 && !ua.RecordedOperatingHours.HasValue && ua.MonthlyKwhAllowance is > 0)
            {
                dailyKwh = (decimal)ua.MonthlyKwhAllowance.Value / 30.4167m;
            }
            else if (ua.Wattage > 0 && effectiveHours > 0m)
            {
                dailyKwh = ((decimal)ua.Wattage * dutyCycle * effectiveHours) / 1000m;
            }
            else
            {
                dailyKwh = 0m;
            }

            metrics.Add(new ApplianceConsumptionMetric(
                ua.Id,
                nameAr,
                $"{nameAr} {countInType}",
                dailyKwh));
        }

        return metrics;
    }

    private async Task<DashboardSnapshot> SaveSnapshotCoreAsync(
        Guid homeOwnerId,
        int year,
        int month,
        HomeContextData homeData,
        List<ApplianceConsumptionMetric> applianceMetrics,
        CancellationToken cancellationToken)
    {
        var now = _dateTimeProvider.UtcNow;
        var meter = homeData.Meter;
        var meterType = meter?.MeterType ?? MeterType.Regular;
        var billPaymentDay = meter?.BillPaymentDay ?? 1;

        var (cycleStart, cycleEnd, nextResetDate) = _tierService.ResolveBillingCycle(meterType, billPaymentDay, year, month);
        var totalCycleDays = Math.Max(1, (int)(cycleEnd.Date - cycleStart.Date).TotalDays + 1);

        int daysElapsed;
        if (year < now.Year || (year == now.Year && month < now.Month))
        {
            daysElapsed = totalCycleDays;
        }
        else if (year > now.Year || (year == now.Year && month > now.Month))
        {
            daysElapsed = 0;
        }
        else
        {
            var effectiveStart = meter is not null && meter.ConsumptionStartDate.Date > cycleStart.Date && meter.ConsumptionStartDate.Date <= now.Date
                ? meter.ConsumptionStartDate.Date
                : cycleStart.Date;
            daysElapsed = Math.Clamp((int)(now.Date - effectiveStart).TotalDays + 1, 1, totalCycleDays);
        }

        int daysRemaining = Math.Max(0, totalCycleDays - daysElapsed);

        var totalDailyKwh = applianceMetrics.Sum(a => a.DailyKwh);
        var currentConsumedKwh = decimal.Round(totalDailyKwh * daysElapsed, 2, MidpointRounding.AwayFromZero);
        var expectedConsumptionKwh = decimal.Round(totalDailyKwh * totalCycleDays, 2, MidpointRounding.AwayFromZero);

        var currentTierResult = _tierService.Calculate(currentConsumedKwh);
        var expectedTierResult = _tierService.Calculate(expectedConsumptionKwh);

        var warning = _tierService.EvaluateTierCrossWarning(
            currentConsumedKwh,
            expectedConsumptionKwh,
            totalDailyKwh,
            daysRemaining);

        PrepaidJumpSummaryDto? prepaidSummary = null;
        if (meterType == MeterType.Card)
        {
            prepaidSummary = _tierService.CalculatePrepaidJumpSummary(
                MeterType.Card,
                currentConsumedKwh,
                expectedConsumptionKwh);

            if (!prepaidSummary.CrossedJumpThreshold.HasValue && expectedConsumptionKwh > 100m)
            {
                prepaidSummary = _tierService.CalculatePrepaidJumpSummary(MeterType.Card, 0m, expectedConsumptionKwh);
            }
        }

        var topAppliances = applianceMetrics
            .Select(a =>
            {
                var monthlyKwh = decimal.Round(a.DailyKwh * totalCycleDays, 2, MidpointRounding.AwayFromZero);
                var share = expectedConsumptionKwh > 0m
                    ? decimal.Round((monthlyKwh / expectedConsumptionKwh) * 100m, 2, MidpointRounding.AwayFromZero)
                    : 0m;
                return new TopApplianceDto
                {
                    UserApplianceId = a.UserApplianceId,
                    ApplianceName = a.NameAr,
                    UnitLabel = a.UnitLabel,
                    MonthlyKwh = monthlyKwh,
                    SharePercentage = share
                };
            })
            .OrderByDescending(a => a.MonthlyKwh)
            .ThenBy(a => a.UnitLabel, StringComparer.Ordinal)
            .Take(5)
            .ToList();

        var prevMonthDate = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-1);
        var previousSnapshot = await _dbContext.DashboardSnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == homeOwnerId && s.Year == prevMonthDate.Year && s.Month == prevMonthDate.Month, cancellationToken);

        decimal? previousMonthKwh = previousSnapshot?.ExpectedConsumptionKwh;
        if (!previousMonthKwh.HasValue && meter is not null)
        {
            if (meter.MonthlyBillAmount.HasValue && meter.MonthlyBillAmount.Value > 0m)
            {
                previousMonthKwh = _tierService.EstimateKwhFromBill(meter.MonthlyBillAmount.Value);
            }
            else if (meter.MeterType == MeterType.Card && meter.MonthlyCardBudget.HasValue && meter.MonthlyCardBudget.Value > 0m)
            {
                previousMonthKwh = _tierService.EstimateKwhFromBill(meter.MonthlyCardBudget.Value);
            }
        }

        decimal? comparisonPct = null;
        bool isBetterPerformance = false;
        if (previousMonthKwh.HasValue && previousMonthKwh.Value > 0m)
        {
            comparisonPct = decimal.Round(
                ((expectedConsumptionKwh - previousMonthKwh.Value) / previousMonthKwh.Value) * 100m,
                2,
                MidpointRounding.AwayFromZero);
            isBetterPerformance = expectedConsumptionKwh < previousMonthKwh.Value;
        }

        var topAppliance = topAppliances.FirstOrDefault();
        var savingTip = topAppliance is not null && topAppliance.MonthlyKwh > 0m
            ? homeData.SavingTarget?.SavingPercentage is int targetPct
                ? $"أعلى جهاز استهلاكاً هو {topAppliance.ApplianceName} ({topAppliance.SharePercentage:0.#}% من المتوقع). تقليل تشغيله يساعدك توصل لهدف توفير {targetPct}%."
                : $"أعلى جهاز استهلاكاً هو {topAppliance.ApplianceName} بنسبة {topAppliance.SharePercentage:0.#}% من استهلاكك المتوقع."
            : "سجّل ساعات التشغيل الفعلية للأجهزة لتحصل على نصائح توفير أدق.";

        var topJson = JsonSerializer.Serialize(topAppliances, JsonOptions);

        var snapshot = await _dbContext.DashboardSnapshots
            .FirstOrDefaultAsync(s => s.UserId == homeOwnerId && s.Year == year && s.Month == month, cancellationToken);

        if (snapshot is null)
        {
            snapshot = new DashboardSnapshot
            {
                Id = Guid.NewGuid(),
                UserId = homeOwnerId,
                Year = year,
                Month = month,
                CalculatedAtUtc = now
            };
            _dbContext.DashboardSnapshots.Add(snapshot);
        }

        snapshot.CycleStartDate = cycleStart;
        snapshot.CycleEndDate = cycleEnd;
        snapshot.MeterType = meterType;
        snapshot.BillPaymentDay = billPaymentDay;
        snapshot.DailyAverageKwh = decimal.Round(totalDailyKwh, 4, MidpointRounding.AwayFromZero);
        snapshot.CurrentConsumedKwh = currentConsumedKwh;
        snapshot.ExpectedConsumptionKwh = expectedConsumptionKwh;
        snapshot.CurrentBillEgp = currentTierResult.BillAmountEgp;
        snapshot.ExpectedBillEgp = expectedTierResult.BillAmountEgp;
        snapshot.CurrentTierNumber = currentTierResult.TierNumber;
        snapshot.CurrentTierPricePerKwh = currentTierResult.PricePerKwh;
        snapshot.CurrentTierMinKwh = currentTierResult.TierMinKwh;
        snapshot.CurrentTierMaxKwh = currentTierResult.TierMaxKwh;
        snapshot.CurrentTierUsedPercentage = currentTierResult.UsedPercentageInTier;
        snapshot.RemainingPercentageInTier = currentTierResult.RemainingPercentageInTier;
        snapshot.KwhLeftBeforeNextTier = currentTierResult.KwhLeftBeforeNextTier;
        snapshot.ExpectedTierNumber = expectedTierResult.TierNumber;
        snapshot.HasHighConsumptionWarning = warning.HasWarning;
        snapshot.WarningCurrentTier = warning.CurrentTier;
        snapshot.WarningNextTier = warning.NextTier;
        snapshot.WarningKwhLeft = warning.KwhLeft;
        snapshot.WarningDaysUntilCross = warning.EstimatedDaysToCross;
        snapshot.WarningMessage = warning.WarningMessage;
        snapshot.PrepaidNextResetDate = nextResetDate;
        snapshot.PrepaidLumpSumDifferenceEgp = prepaidSummary?.LumpSumTierDifferenceEgp;
        snapshot.PrepaidServiceFeeEgp = prepaidSummary?.ServiceFeeEgp;
        snapshot.PreviousMonthConsumptionKwh = previousMonthKwh;
        snapshot.ComparisonPercentage = comparisonPct;
        snapshot.IsBetterPerformance = isBetterPerformance;
        snapshot.SavingTipText = savingTip;
        snapshot.TopAppliancesJson = topJson;
        snapshot.CalculatedAtUtc = now;
        snapshot.LastUpdatedAtUtc = now;

        await UpsertWarningNotificationAsync(homeOwnerId, year, month, warning, now, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return snapshot;
    }

    private async Task UpsertWarningNotificationAsync(
        Guid homeOwnerId,
        int year,
        int month,
        TierCrossWarningDto warning,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var existingWarning = await _dbContext.UserNotifications
            .FirstOrDefaultAsync(
                n => n.UserId == homeOwnerId
                     && n.BillingYear == year
                     && n.BillingMonth == month
                     && n.NotificationType == HighConsumptionWarningType,
                cancellationToken);

        if (!warning.HasWarning)
        {
            if (existingWarning is not null)
            {
                _dbContext.UserNotifications.Remove(existingWarning);
            }
            return;
        }

        if (existingWarning is null)
        {
            _dbContext.UserNotifications.Add(new UserNotification
            {
                Id = Guid.NewGuid(),
                UserId = homeOwnerId,
                NotificationType = HighConsumptionWarningType,
                Title = $"تنبيه اقتراب انتقال إلى الشريحة {warning.NextTier}",
                Message = warning.WarningMessage ?? string.Empty,
                CurrentTier = warning.CurrentTier,
                NextTier = warning.NextTier,
                KwhLeft = warning.KwhLeft,
                BillingYear = year,
                BillingMonth = month,
                IsRead = false,
                CreatedAtUtc = now
            });
        }
        else
        {
            existingWarning.Title = $"تنبيه اقتراب انتقال إلى الشريحة {warning.NextTier}";
            existingWarning.Message = warning.WarningMessage ?? string.Empty;
            existingWarning.CurrentTier = warning.CurrentTier;
            existingWarning.NextTier = warning.NextTier;
            existingWarning.KwhLeft = warning.KwhLeft;
        }
    }

    private static CalculationStatusResponseDto BuildStatusDto(DashboardCalculationJob job)
    {
        var steps = new List<CalculationStepProgressDto>
        {
            BuildStep(nameof(CalculationJobStatus.ReviewingHomeData), "مراجعة بيانات المنزل والروتين", "Reviewing home data", 1, job.Status),
            BuildStep(nameof(CalculationJobStatus.CalculatingApplianceConsumption), "حساب استهلاك الأجهزة", "Calculating appliance consumption", 2, job.Status),
            BuildStep(nameof(CalculationJobStatus.EstimatingBillAndTier), "تقدير الفاتورة والشريحة", "Estimating bill and tier", 3, job.Status)
        };

        return new CalculationStatusResponseDto
        {
            JobId = job.Id,
            Status = job.Status,
            StatusName = job.Status.ToString(),
            CurrentStep = job.CurrentStep,
            ProgressPercentage = job.ProgressPercentage,
            ErrorMessage = job.ErrorMessage,
            IsReady = job.Status == CalculationJobStatus.Completed,
            IsFailed = job.Status == CalculationJobStatus.Failed,
            AttemptCount = job.AttemptCount,
            CreatedAtUtc = job.CreatedAtUtc,
            CompletedAtUtc = job.CompletedAtUtc,
            Steps = steps
        };
    }

    private static CalculationStepProgressDto BuildStep(
        string stepKey,
        string titleAr,
        string titleEn,
        int stepOrder,
        CalculationJobStatus currentStatus)
    {
        var currentOrder = currentStatus switch
        {
            CalculationJobStatus.ReviewingHomeData => 1,
            CalculationJobStatus.CalculatingApplianceConsumption => 2,
            CalculationJobStatus.EstimatingBillAndTier => 3,
            CalculationJobStatus.Completed => 4,
            _ => 0
        };

        string status;
        bool isCompleted = false;
        if (currentStatus == CalculationJobStatus.Failed)
        {
            status = "Failed";
        }
        else if (currentOrder > stepOrder)
        {
            status = "Completed";
            isCompleted = true;
        }
        else if (currentOrder == stepOrder)
        {
            status = "InProgress";
        }
        else
        {
            status = "Pending";
        }

        return new CalculationStepProgressDto
        {
            StepKey = stepKey,
            TitleAr = titleAr,
            TitleEn = titleEn,
            Status = status,
            IsCompleted = isCompleted
        };
    }

    private sealed record HomeContextData(
        HouseholdProfile? Household,
        LifestyleProfile? Lifestyle,
        MeterSetup? Meter,
        SavingTarget? SavingTarget);

    private sealed record ApplianceConsumptionMetric(
        Guid UserApplianceId,
        string NameAr,
        string UnitLabel,
        decimal DailyKwh);
}
