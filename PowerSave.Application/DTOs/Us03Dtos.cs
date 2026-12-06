using System;
using System.Collections.Generic;
using PowerSave.Domain.Enums;

namespace PowerSave.Application.DTOs;

public class TierReferenceDto
{
    public int TierNumber { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string RangeDescription { get; set; } = string.Empty;
    public decimal MinKwh { get; set; }
    public decimal? MaxKwh { get; set; }
    public decimal PricePerKwh { get; set; }
    public bool IsJumpTier { get; set; }
    public decimal CustomerServiceFeeEgp { get; set; }
}

public class TierCalculationResultDto
{
    public decimal Kwh { get; set; }
    public decimal BillAmountEgp { get; set; }
    public int TierNumber { get; set; }
    public string TierNameAr { get; set; } = string.Empty;
    public string TierNameEn { get; set; } = string.Empty;
    public decimal PricePerKwh { get; set; }
    public decimal TierMinKwh { get; set; }
    public decimal? TierMaxKwh { get; set; }
    public decimal UsedPercentageInTier { get; set; }
    public decimal RemainingPercentageInTier { get; set; }
    public decimal KwhLeftBeforeNextTier { get; set; }
    public bool IsJumpTier { get; set; }
    public IReadOnlyList<TierReferenceDto> AllTiers { get; set; } = Array.Empty<TierReferenceDto>();
}

public class PrepaidJumpSummaryDto
{
    public bool IsCardMeter { get; set; }
    public int CycleResetDay { get; set; } = 1;
    public decimal PreviousKwh { get; set; }
    public decimal NewKwh { get; set; }
    public int? CrossedJumpThreshold { get; set; }
    public decimal LumpSumTierDifferenceEgp { get; set; }
    public decimal ServiceFeeEgp { get; set; }
    public decimal TotalJumpDeductionEgp { get; set; }
}

public class TierCrossWarningDto
{
    public bool HasWarning { get; set; }
    public int? CurrentTier { get; set; }
    public int? NextTier { get; set; }
    public decimal? KwhLeft { get; set; }
    public int? EstimatedDaysToCross { get; set; }
    public string? WarningMessage { get; set; }
}

public class CalculationStepProgressDto
{
    public string StepKey { get; set; } = string.Empty;
    public string TitleAr { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
}

public class CalculationStatusResponseDto
{
    public Guid JobId { get; set; }
    public CalculationJobStatus Status { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public string CurrentStep { get; set; } = string.Empty;
    public int ProgressPercentage { get; set; }
    public string? ErrorMessage { get; set; }
    public bool IsReady { get; set; }
    public bool IsFailed { get; set; }
    public int AttemptCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public List<CalculationStepProgressDto> Steps { get; set; } = new();
}

public class DashboardHeaderDto
{
    public Guid UserId { get; set; }
    public Guid HomeOwnerId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string Role { get; set; } = nameof(AccountRole.MainUser);
    public string Theme { get; set; } = nameof(AppTheme.Light);
    public bool NotificationsEnabled { get; set; }
    public int UnreadNotificationsCount { get; set; }
}

public class DashboardSummaryDto
{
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
}

public class DashboardTierProgressDto
{
    public int CurrentTierNumber { get; set; }
    public string CurrentTierNameAr { get; set; } = string.Empty;
    public string CurrentTierNameEn { get; set; } = string.Empty;
    public decimal CurrentTierPricePerKwh { get; set; }
    public decimal TierMinKwh { get; set; }
    public decimal? TierMaxKwh { get; set; }
    public decimal UsedPercentageInTier { get; set; }
    public decimal RemainingPercentageInTier { get; set; }
    public decimal KwhLeftBeforeNextTier { get; set; }
    public int ExpectedTierNumber { get; set; }
    public IReadOnlyList<TierReferenceDto> Tiers { get; set; } = Array.Empty<TierReferenceDto>();
}

public class TopApplianceDto
{
    public Guid UserApplianceId { get; set; }
    public string ApplianceName { get; set; } = string.Empty;
    public string UnitLabel { get; set; } = string.Empty;
    public decimal MonthlyKwh { get; set; }
    public decimal SharePercentage { get; set; }
}

public class DashboardComparisonDto
{
    public decimal? PreviousMonthConsumptionKwh { get; set; }
    public decimal CurrentExpectedConsumptionKwh { get; set; }
    public decimal? PercentageChange { get; set; }
    public string? DirectionLabel { get; set; }
    public bool IsBetterPerformance { get; set; }
    public string? BadgeText { get; set; }
    public string? SavingTip { get; set; }
}

public class PrepaidMeterCycleDto
{
    public DateTime NextResetDate { get; set; }
    public int DaysUntilReset { get; set; }
    public decimal LumpSumTierDifferenceEgp { get; set; }
    public decimal ServiceFeeEgp { get; set; }
    public decimal TotalJumpDeductionEgp { get; set; }
}

public class UserNotificationDto
{
    public Guid Id { get; set; }
    public string NotificationType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public int? CurrentTier { get; set; }
    public int? NextTier { get; set; }
    public decimal? KwhLeft { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class DashboardResponseDto
{
    public DashboardHeaderDto Header { get; set; } = new();
    public DashboardSummaryDto Summary { get; set; } = new();
    public DashboardTierProgressDto TierInfo { get; set; } = new();
    public List<TopApplianceDto> TopAppliances { get; set; } = new();
    public DashboardComparisonDto Comparison { get; set; } = new();
    public TierCrossWarningDto HighConsumptionWarning { get; set; } = new();
    public PrepaidMeterCycleDto? PrepaidMeterDetails { get; set; }
    public List<UserNotificationDto> Notifications { get; set; } = new();
    public string EstimateNote { get; set; } = string.Empty;
    public DateTime CalculatedAtUtc { get; set; }
    public bool IsFromPrecomputedSnapshot { get; set; }
}

public class CreateFamilyMemberRequestDto
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? FullName { get; set; }
}

public class ResetFamilyMemberPasswordRequestDto
{
    public string NewPassword { get; set; } = string.Empty;
}

public class FamilyMemberResponseDto
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string Role { get; set; } = nameof(AccountRole.FamilyMember);
    public Guid MainUserId { get; set; }
    public bool IsActive { get; set; }
    public string Theme { get; set; } = nameof(AppTheme.Light);
    public bool NotificationsEnabled { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
}

public class AppliancesSummaryResponseDto
{
    public int TotalRegisteredAppliancesCount { get; set; }
    public bool CanAddAppliance { get; set; }
    public List<ApplianceTypeSummaryDto> ApplianceTypes { get; set; } = new();
}

public class ApplianceTypeSummaryDto
{
    public string TypeKey { get; set; } = string.Empty;
    public Guid? ApplianceCatalogId { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int UnitCount { get; set; }
    public decimal? ConsumptionSharePercentage { get; set; }
    public bool HasIncompleteUsageData { get; set; }
}

public class ApplianceTypeUnitsResponseDto
{
    public string TypeKey { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public List<ApplianceUnitDetailDto> Units { get; set; } = new();
}

public class ApplianceUnitDetailDto
{
    public Guid UnitId { get; set; }
    public Guid? ApplianceCatalogId { get; set; }
    public string TypeKey { get; set; } = string.Empty;
    public string UnitLabel { get; set; } = string.Empty;
    public int SequenceNumber { get; set; }
    public Guid? ModelId { get; set; }
    public string ModelName { get; set; } = "Not registered";
    public string? ModelBrand { get; set; }
    public string? ModelNameOrNumber { get; set; }
    public bool IsModelRegistered { get; set; }
    public double AverageDailyHours { get; set; }
    public double? RecordedOperatingHours { get; set; }
    public bool IsOn { get; set; }
    public double Wattage { get; set; }
    public bool IsWattageEstimated { get; set; }
    public decimal? ConsumptionSharePercentage { get; set; }
    public bool IsUsageDataIncomplete { get; set; }
    public bool CanEditModel { get; set; }
    public bool CanDeleteUnit { get; set; }
}

public class UpdateApplianceUnitRequestDto
{
    public Guid? ModelId { get; set; }
    public bool? IsOn { get; set; }
    public double? RecordedOperatingHours { get; set; }
}

public class DeleteApplianceUnitResponseDto
{
    public Guid DeletedUnitId { get; set; }
    public Guid? NextUnitId { get; set; }
    public bool TypeRemoved { get; set; }
    public int RemainingUnitsInTypeCount { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class UserSettingsResponseDto
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = nameof(AccountRole.MainUser);
    public AppTheme Theme { get; set; }
    public string ThemeName { get; set; } = nameof(AppTheme.Light);
    public bool NotificationsEnabled { get; set; }
}

public class UpdateThemeRequestDto
{
    public AppTheme Theme { get; set; }
}

public class UpdateNotificationsRequestDto
{
    public bool NotificationsEnabled { get; set; }
}
