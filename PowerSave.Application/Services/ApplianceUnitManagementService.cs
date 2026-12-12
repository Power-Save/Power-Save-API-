using System;
using System.Collections.Generic;
using System.Linq;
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

public class ApplianceUnitManagementService : IApplianceUnitManagementService
{
    private readonly IPowerSaveDbContext _dbContext;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IDashboardCalculationService _calculationService;

    public ApplianceUnitManagementService(
        IPowerSaveDbContext dbContext,
        IDateTimeProvider dateTimeProvider,
        IDashboardCalculationService calculationService)
    {
        _dbContext = dbContext;
        _dateTimeProvider = dateTimeProvider;
        _calculationService = calculationService;
    }

    public async Task<Result<AppliancesSummaryResponseDto>> GetAppliancesSummaryAsync(
        Guid homeOwnerId,
        AccountRole callerRole,
        CancellationToken cancellationToken = default)
    {
        var units = await _dbContext.UserAppliances
            .AsNoTracking()
            .Where(u => u.UserId == homeOwnerId)
            .OrderBy(u => u.SequenceNumber)
            .ToListAsync(cancellationToken);

        var catalogs = await LoadCatalogMapAsync(units, cancellationToken);
        var totalRecordedDailyKwh = ComputeTotalRecordedDailyKwh(units);

        var groups = units
            .GroupBy(u => BuildTypeKey(u))
            .Select(g =>
            {
                var first = g.First();
                var (nameAr, nameEn) = ResolveTypeNames(first, catalogs);
                var list = g.ToList();
                bool anyRecorded = list.Any(u => u.RecordedOperatingHours.HasValue);
                bool anyIncomplete = list.Any(u => !u.RecordedOperatingHours.HasValue);

                decimal? share = null;
                if (anyRecorded)
                {
                    var groupRecordedDaily = list
                        .Where(u => u.IsOn && u.RecordedOperatingHours.HasValue && u.Wattage > 0)
                        .Sum(ComputeUnitRecordedDailyKwh);

                    share = totalRecordedDailyKwh > 0m
                        ? decimal.Round((groupRecordedDaily / totalRecordedDailyKwh) * 100m, 2, MidpointRounding.AwayFromZero)
                        : 0m;
                }

                return new ApplianceTypeSummaryDto
                {
                    TypeKey = g.Key,
                    ApplianceCatalogId = first.ApplianceCatalogId,
                    NameAr = nameAr,
                    NameEn = nameEn,
                    UnitCount = list.Count,
                    ConsumptionSharePercentage = share,
                    HasIncompleteUsageData = anyIncomplete
                };
            })
            .ToList();

        return Result<AppliancesSummaryResponseDto>.Success(new AppliancesSummaryResponseDto
        {
            TotalRegisteredAppliancesCount = units.Count,
            CanAddAppliance = callerRole == AccountRole.MainUser,
            ApplianceTypes = groups
        });
    }

    public async Task<Result<ApplianceTypeUnitsResponseDto>> GetUnitsByTypeAsync(
        Guid homeOwnerId,
        AccountRole callerRole,
        string typeKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(typeKey))
        {
            return Result<ApplianceTypeUnitsResponseDto>.Failure(AuthErrorCode.ApplianceNotFound, 404, "نوع الجهاز مطلوب.");
        }

        var decodedKey = Uri.UnescapeDataString(typeKey.Trim());
        var allUnits = await _dbContext.UserAppliances
            .AsNoTracking()
            .Where(u => u.UserId == homeOwnerId)
            .OrderBy(u => u.SequenceNumber)
            .ToListAsync(cancellationToken);

        var matchingUnits = FilterByTypeKey(allUnits, decodedKey);
        if (matchingUnits.Count == 0)
        {
            return Result<ApplianceTypeUnitsResponseDto>.Failure(AuthErrorCode.ApplianceNotFound, 404, "لا توجد وحدات مسجلة لهذا النوع.");
        }

        var catalogs = await LoadCatalogMapAsync(matchingUnits, cancellationToken);
        var models = await LoadModelMapAsync(matchingUnits, cancellationToken);
        var totalRecordedDailyKwh = ComputeTotalRecordedDailyKwh(allUnits);

        var (nameAr, nameEn) = ResolveTypeNames(matchingUnits[0], catalogs);
        var unitDtos = new List<ApplianceUnitDetailDto>(matchingUnits.Count);

        for (int i = 0; i < matchingUnits.Count; i++)
        {
            var ua = matchingUnits[i];
            unitDtos.Add(MapToUnitDetailDto(
                ua,
                decodedKey,
                $"{nameAr} {i + 1}",
                models,
                totalRecordedDailyKwh,
                callerRole));
        }

        return Result<ApplianceTypeUnitsResponseDto>.Success(new ApplianceTypeUnitsResponseDto
        {
            TypeKey = decodedKey,
            NameAr = nameAr,
            NameEn = nameEn,
            Units = unitDtos
        });
    }

    public async Task<Result<ApplianceUnitDetailDto>> UpdateUnitAsync(
        Guid homeOwnerId,
        AccountRole callerRole,
        Guid unitId,
        UpdateApplianceUnitRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (callerRole != AccountRole.MainUser && request.ModelId.HasValue)
        {
            return Result<ApplianceUnitDetailDto>.Failure(AuthErrorCode.ForbiddenMainUserAction, 403);
        }

        if (request.RecordedOperatingHours.HasValue &&
            (request.RecordedOperatingHours.Value < 0 || request.RecordedOperatingHours.Value > 24))
        {
            return Result<ApplianceUnitDetailDto>.Failure(AuthErrorCode.InvalidOperatingHours, 400);
        }

        var unit = await _dbContext.UserAppliances
            .FirstOrDefaultAsync(u => u.Id == unitId && u.UserId == homeOwnerId, cancellationToken);

        if (unit is null)
        {
            return Result<ApplianceUnitDetailDto>.Failure(AuthErrorCode.ApplianceNotFound, 404, "الوحدة المطلوبة غير موجودة.");
        }

        if (request.ModelId.HasValue)
        {
            var model = await _dbContext.ApplianceModels
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == request.ModelId.Value, cancellationToken);

            if (model is null)
            {
                return Result<ApplianceUnitDetailDto>.Failure(AuthErrorCode.ApplianceModelNotFound, 404);
            }

            if (unit.ApplianceCatalogId.HasValue && model.ApplianceCatalogId != unit.ApplianceCatalogId.Value)
            {
                return Result<ApplianceUnitDetailDto>.Failure(
                    AuthErrorCode.ApplianceModelNotFound,
                    400,
                    "الموديل المحدد لا يتوافق مع نوع هذه الوحدة.");
            }

            unit.ApplianceModelId = model.Id;
            unit.Wattage = model.Wattage;
            unit.IsWattageEstimated = false;
            unit.IsModelUnknown = false;
            unit.IsModelSkipped = false;
            unit.QuestionAdjustedDailyKwh = null;
        }

        if (request.IsOn.HasValue)
        {
            unit.IsOn = request.IsOn.Value;
        }

        if (request.RecordedOperatingHours.HasValue)
        {
            unit.RecordedOperatingHours = Math.Round(request.RecordedOperatingHours.Value, 2);
            unit.QuestionAdjustedDailyKwh = null;
        }

        unit.LastUpdatedAtUtc = _dateTimeProvider.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        // AC-2.6: Synchronously recalculate and store updated dashboard metrics immediately.
        await _calculationService.RecalculateCurrentCycleAsync(homeOwnerId, cancellationToken);

        var allUnits = await _dbContext.UserAppliances
            .AsNoTracking()
            .Where(u => u.UserId == homeOwnerId)
            .OrderBy(u => u.SequenceNumber)
            .ToListAsync(cancellationToken);

        var typeKey = BuildTypeKey(unit);
        var siblingUnits = FilterByTypeKey(allUnits, typeKey);
        var indexInType = siblingUnits.FindIndex(u => u.Id == unit.Id);
        var catalogs = await LoadCatalogMapAsync(siblingUnits, cancellationToken);
        var models = await LoadModelMapAsync(siblingUnits, cancellationToken);
        var (nameAr, _) = ResolveTypeNames(unit, catalogs);
        var totalRecordedDailyKwh = ComputeTotalRecordedDailyKwh(allUnits);

        var detail = MapToUnitDetailDto(
            unit,
            typeKey,
            $"{nameAr} {(indexInType >= 0 ? indexInType + 1 : 1)}",
            models,
            totalRecordedDailyKwh,
            callerRole);

        return Result<ApplianceUnitDetailDto>.Success(detail, 200, "تم تحديث بيانات الوحدة وإعادة الحساب بنجاح.");
    }

    public async Task<Result<DeleteApplianceUnitResponseDto>> DeleteUnitAsync(
        Guid homeOwnerId,
        AccountRole callerRole,
        Guid unitId,
        CancellationToken cancellationToken = default)
    {
        if (callerRole != AccountRole.MainUser)
        {
            return Result<DeleteApplianceUnitResponseDto>.Failure(AuthErrorCode.ForbiddenMainUserAction, 403);
        }

        var unit = await _dbContext.UserAppliances
            .FirstOrDefaultAsync(u => u.Id == unitId && u.UserId == homeOwnerId, cancellationToken);

        if (unit is null)
        {
            return Result<DeleteApplianceUnitResponseDto>.Failure(AuthErrorCode.ApplianceNotFound, 404, "الوحدة المطلوبة غير موجودة.");
        }

        var typeKey = BuildTypeKey(unit);
        var allUnits = await _dbContext.UserAppliances
            .Where(u => u.UserId == homeOwnerId)
            .OrderBy(u => u.SequenceNumber)
            .ToListAsync(cancellationToken);

        var siblingsBefore = FilterByTypeKey(allUnits, typeKey);
        var deletedIndex = siblingsBefore.FindIndex(u => u.Id == unitId);

        _dbContext.UserAppliances.Remove(unit);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _calculationService.RecalculateCurrentCycleAsync(homeOwnerId, cancellationToken);

        var remainingSiblings = siblingsBefore.Where(u => u.Id != unitId).ToList();
        Guid? nextUnitId = null;
        if (remainingSiblings.Count > 0)
        {
            nextUnitId = deletedIndex >= 0 && deletedIndex < remainingSiblings.Count
                ? remainingSiblings[deletedIndex].Id
                : remainingSiblings[^1].Id;
        }

        return Result<DeleteApplianceUnitResponseDto>.Success(new DeleteApplianceUnitResponseDto
        {
            DeletedUnitId = unitId,
            NextUnitId = nextUnitId,
            TypeRemoved = remainingSiblings.Count == 0,
            RemainingUnitsInTypeCount = remainingSiblings.Count,
            Message = "تم حذف الوحدة بنجاح."
        }, 200, "تم حذف الوحدة بنجاح.");
    }

    private static string BuildTypeKey(UserAppliance unit)
    {
        return unit.ApplianceCatalogId.HasValue
            ? unit.ApplianceCatalogId.Value.ToString()
            : $"custom:{(unit.CustomName ?? "جهاز").Trim()}";
    }

    private static List<UserAppliance> FilterByTypeKey(List<UserAppliance> units, string typeKey)
    {
        if (Guid.TryParse(typeKey, out var catalogId))
        {
            return units.Where(u => u.ApplianceCatalogId == catalogId).ToList();
        }

        var normalizedName = typeKey.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
            ? typeKey["custom:".Length..].Trim()
            : typeKey.Trim();

        return units
            .Where(u => !u.ApplianceCatalogId.HasValue &&
                        string.Equals((u.CustomName ?? "جهاز").Trim(), normalizedName, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static decimal ComputeTotalRecordedDailyKwh(IEnumerable<UserAppliance> units)
    {
        return units
            .Where(u => u.IsOn && u.RecordedOperatingHours.HasValue && u.Wattage > 0)
            .Sum(ComputeUnitRecordedDailyKwh);
    }

    private static decimal ComputeUnitRecordedDailyKwh(UserAppliance unit)
    {
        var dutyCycle = unit.DutyCycle > 0 ? (decimal)unit.DutyCycle : 1.0m;
        return ((decimal)unit.Wattage * dutyCycle * (decimal)unit.RecordedOperatingHours!.Value) / 1000m;
    }

    private async Task<Dictionary<Guid, ApplianceCatalog>> LoadCatalogMapAsync(
        IEnumerable<UserAppliance> units,
        CancellationToken cancellationToken)
    {
        var ids = units
            .Where(u => u.ApplianceCatalogId.HasValue)
            .Select(u => u.ApplianceCatalogId!.Value)
            .Distinct()
            .ToList();

        return ids.Count == 0
            ? new Dictionary<Guid, ApplianceCatalog>()
            : await _dbContext.ApplianceCatalogs
                .AsNoTracking()
                .Where(c => ids.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, cancellationToken);
    }

    private async Task<Dictionary<Guid, ApplianceModel>> LoadModelMapAsync(
        IEnumerable<UserAppliance> units,
        CancellationToken cancellationToken)
    {
        var ids = units
            .Where(u => u.ApplianceModelId.HasValue)
            .Select(u => u.ApplianceModelId!.Value)
            .Distinct()
            .ToList();

        return ids.Count == 0
            ? new Dictionary<Guid, ApplianceModel>()
            : await _dbContext.ApplianceModels
                .AsNoTracking()
                .Where(m => ids.Contains(m.Id))
                .ToDictionaryAsync(m => m.Id, cancellationToken);
    }

    private static (string NameAr, string NameEn) ResolveTypeNames(
        UserAppliance unit,
        IReadOnlyDictionary<Guid, ApplianceCatalog> catalogs)
    {
        if (unit.ApplianceCatalogId.HasValue && catalogs.TryGetValue(unit.ApplianceCatalogId.Value, out var cat))
        {
            return (cat.NameAr, cat.NameEn);
        }

        var custom = string.IsNullOrWhiteSpace(unit.CustomName) ? "جهاز" : unit.CustomName.Trim();
        return (custom, custom);
    }

    private static ApplianceUnitDetailDto MapToUnitDetailDto(
        UserAppliance ua,
        string typeKey,
        string unitLabel,
        IReadOnlyDictionary<Guid, ApplianceModel> models,
        decimal totalRecordedDailyKwh,
        AccountRole callerRole)
    {
        ApplianceModel? model = null;
        if (ua.ApplianceModelId.HasValue)
        {
            models.TryGetValue(ua.ApplianceModelId.Value, out model);
        }

        decimal? sharePct = null;
        if (ua.RecordedOperatingHours.HasValue)
        {
            if (!ua.IsOn || totalRecordedDailyKwh <= 0m)
            {
                sharePct = 0m;
            }
            else
            {
                var unitDaily = ComputeUnitRecordedDailyKwh(ua);
                sharePct = decimal.Round((unitDaily / totalRecordedDailyKwh) * 100m, 2, MidpointRounding.AwayFromZero);
            }
        }

        var modelDisplay = model is not null
            ? $"{model.Brand} {model.ModelNameOrNumber}".Trim()
            : "Not registered";

        return new ApplianceUnitDetailDto
        {
            UnitId = ua.Id,
            ApplianceCatalogId = ua.ApplianceCatalogId,
            TypeKey = typeKey,
            UnitLabel = unitLabel,
            SequenceNumber = ua.SequenceNumber,
            ModelId = ua.ApplianceModelId,
            ModelName = modelDisplay,
            ModelBrand = model?.Brand,
            ModelNameOrNumber = model?.ModelNameOrNumber,
            IsModelRegistered = ua.ApplianceModelId.HasValue && model is not null,
            AverageDailyHours = ua.DailyOperatingHours,
            RecordedOperatingHours = ua.RecordedOperatingHours,
            IsOn = ua.IsOn,
            Wattage = ua.Wattage,
            IsWattageEstimated = ua.IsWattageEstimated,
            ConsumptionSharePercentage = sharePct,
            IsUsageDataIncomplete = !ua.RecordedOperatingHours.HasValue,
            CanEditModel = callerRole == AccountRole.MainUser,
            CanDeleteUnit = callerRole == AccountRole.MainUser
        };
    }
}
