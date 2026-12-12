using System;
using System.Collections.Generic;
using System.Globalization;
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

namespace PowerSave.Application.Services;

public sealed class DeviceQuestionService : IDeviceQuestionService
{
    private readonly IPowerSaveDbContext _dbContext;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IDashboardCalculationService _dashboardCalculationService;

    public DeviceQuestionService(
        IPowerSaveDbContext dbContext,
        IDateTimeProvider dateTimeProvider,
        IDashboardCalculationService dashboardCalculationService)
    {
        _dbContext = dbContext;
        _dateTimeProvider = dateTimeProvider;
        _dashboardCalculationService = dashboardCalculationService;
    }

    public async Task<Result<IReadOnlyList<DeviceQuestionsGroupDto>>> GetQuestionsAsync(
        string? deviceCode = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.DeviceQuestions.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(deviceCode))
        {
            var normalized = deviceCode.Trim().ToUpperInvariant();
            query = query.Where(q => q.DeviceCode == normalized);
        }

        var rows = await query
            .OrderBy(q => q.DeviceCode)
            .ThenBy(q => q.DisplayOrder)
            .ToListAsync(cancellationToken);

        var groups = rows
            .GroupBy(q => q.DeviceCode, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                return new DeviceQuestionsGroupDto
                {
                    DeviceCode = first.DeviceCode,
                    DeviceNameAr = first.DeviceNameAr,
                    CategoryNameAr = first.CategoryNameAr,
                    VariantsNoteAr = first.VariantsNoteAr,
                    Questions = g.Select(q => new DeviceQuestionDto
                    {
                        Id = q.Id,
                        DeviceCode = q.DeviceCode,
                        QuestionKey = q.QuestionKey,
                        DisplayOrder = q.DisplayOrder,
                        QuestionTextAr = q.QuestionTextAr,
                        QuestionTextEn = q.QuestionTextEn,
                        InputType = q.InputType,
                        InputTypeName = q.InputType.ToString(),
                        UnitAr = q.UnitAr,
                        UnitEn = q.UnitEn,
                        Options = ParseOptions(q.OptionsJson),
                        DependsOnQuestionKey = q.DependsOnQuestionKey,
                        DependsOnValue = q.DependsOnValue
                    }).ToList()
                };
            })
            .ToList();

        return Result<IReadOnlyList<DeviceQuestionsGroupDto>>.Success(groups);
    }

    public async Task<Result<IReadOnlyList<UnitAnswerItemDto>>> GetUnitAnswersAsync(
        Guid homeOwnerId,
        Guid unitId,
        CancellationToken cancellationToken = default)
    {
        var exists = await _dbContext.UserAppliances
            .AsNoTracking()
            .AnyAsync(u => u.Id == unitId && u.UserId == homeOwnerId, cancellationToken);

        if (!exists)
        {
            return Result<IReadOnlyList<UnitAnswerItemDto>>.Failure(AuthErrorCode.ApplianceNotFound, 404);
        }

        var answers = await _dbContext.UserApplianceAnswers
            .AsNoTracking()
            .Where(a => a.UserApplianceId == unitId)
            .OrderBy(a => a.QuestionKey)
            .Select(a => new UnitAnswerItemDto
            {
                QuestionKey = a.QuestionKey,
                AnswerValue = a.AnswerValue
            })
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<UnitAnswerItemDto>>.Success(answers);
    }

    public async Task<Result<SaveUnitAnswersResponseDto>> SaveUnitAnswersAsync(
        Guid homeOwnerId,
        Guid unitId,
        SaveUnitAnswersRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request?.Answers is null || request.Answers.Count == 0)
        {
            return Result<SaveUnitAnswersResponseDto>.Failure(
                AuthErrorCode.RequiredFieldMissing,
                400,
                "يجب إرسال إجابة واحدة على الأقل.");
        }

        if (request.Answers.Any(a =>
            (a.QuestionKey?.Trim().Length ?? 0) > 32 ||
            (a.AnswerValue?.Trim().Length ?? 0) > 200))
        {
            return Result<SaveUnitAnswersResponseDto>.Failure(
                AuthErrorCode.InvalidDeviceData,
                400,
                "قيمة الإجابة أو رمز السؤال يتجاوز الحد المسموح.");
        }

        var unit = await _dbContext.UserAppliances
            .Include(u => u.ApplianceCatalog)
            .FirstOrDefaultAsync(u => u.Id == unitId && u.UserId == homeOwnerId, cancellationToken);

        if (unit is null)
        {
            return Result<SaveUnitAnswersResponseDto>.Failure(AuthErrorCode.ApplianceNotFound, 404);
        }

        var deviceCode = unit.ApplianceCatalog?.DeviceCode?.Trim().ToUpperInvariant() ?? string.Empty;
        var now = _dateTimeProvider.UtcNow;

        var existing = await _dbContext.UserApplianceAnswers
            .Where(a => a.UserApplianceId == unitId)
            .ToListAsync(cancellationToken);

        var existingByKey = existing.ToDictionary(a => a.QuestionKey, StringComparer.OrdinalIgnoreCase);
        var incoming = (request.Answers ?? new List<UnitAnswerItemDto>())
            .Where(a => !string.IsNullOrWhiteSpace(a.QuestionKey))
            .ToList();

        foreach (var item in incoming)
        {
            var key = item.QuestionKey.Trim().ToUpperInvariant();
            var value = (item.AnswerValue ?? string.Empty).Trim();
            if (existingByKey.TryGetValue(key, out var row))
            {
                row.AnswerValue = value;
                row.DeviceCode = deviceCode;
                row.UpdatedAtUtc = now;
            }
            else
            {
                var created = new UserApplianceAnswer
                {
                    Id = Guid.NewGuid(),
                    UserApplianceId = unitId,
                    DeviceCode = deviceCode,
                    QuestionKey = key,
                    AnswerValue = value,
                    UpdatedAtUtc = now
                };
                _dbContext.UserApplianceAnswers.Add(created);
                existingByKey[key] = created;
            }
        }

        var answerMap = existingByKey.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.AnswerValue,
            StringComparer.OrdinalIgnoreCase);

        var (dailyKwh, derivedHours) = ComputeTemporaryDailyKwh(unit, deviceCode, answerMap);
        unit.QuestionAdjustedDailyKwh = Math.Round(dailyKwh, 4);
        if (derivedHours.HasValue)
        {
            unit.RecordedOperatingHours = Math.Round(Math.Clamp(derivedHours.Value, 0.0, 24.0), 2);
        }
        unit.LastUpdatedAtUtc = now;

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _dashboardCalculationService.RecalculateCurrentCycleAsync(homeOwnerId, cancellationToken);

        var savedList = existingByKey.Values
            .OrderBy(a => a.QuestionKey)
            .Select(a => new UnitAnswerItemDto
            {
                QuestionKey = a.QuestionKey,
                AnswerValue = a.AnswerValue
            })
            .ToList();

        return Result<SaveUnitAnswersResponseDto>.Success(new SaveUnitAnswersResponseDto
        {
            UnitId = unit.Id,
            DeviceCode = deviceCode,
            EstimatedDailyKwh = Math.Round(dailyKwh, 4),
            EstimatedMonthlyKwh = Math.Round(dailyKwh * 30.4167, 2),
            RecordedOperatingHours = unit.RecordedOperatingHours,
            SavedAnswers = savedList
        });
    }

    /// <summary>
    /// Hypothetical temporary kWh calculation from device-specific question answers until ML is ready.
    /// </summary>
    private static (double DailyKwh, double? DerivedDailyHours) ComputeTemporaryDailyKwh(
        UserAppliance unit,
        string deviceCode,
        IReadOnlyDictionary<string, string> answers)
    {
        var duty = unit.DutyCycle > 0 ? unit.DutyCycle : 1.0;
        var watts = Math.Max(0.0, unit.Wattage);

        static double? TryNum(IReadOnlyDictionary<string, string> map, string key)
        {
            if (!map.TryGetValue(key, out var raw)) return null;
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= 0
                ? v
                : null;
        }

        static bool? TryBool(IReadOnlyDictionary<string, string> map, string key)
        {
            if (!map.TryGetValue(key, out var raw)) return null;
            var t = raw.Trim().ToLowerInvariant();
            if (t is "true" or "1" or "yes" or "نعم") return true;
            if (t is "false" or "0" or "no" or "لا") return false;
            return null;
        }

        switch (deviceCode)
        {
            // Fridge: type (No-Frost +15%) and doors (2-door +10%)
            case "D001":
            {
                var baseDaily = (watts * duty * 24.0) / 1000.0;
                if (answers.TryGetValue("Q1", out var type) && type.Contains("نوفروست", StringComparison.OrdinalIgnoreCase))
                    baseDaily *= 1.15;
                if (answers.TryGetValue("Q2", out var doors) && doors.Contains("بابين", StringComparison.OrdinalIgnoreCase))
                    baseDaily *= 1.10;
                return (baseDaily, 24.0);
            }

            // Hours/day + Days/week
            case "D003":
            case "D004":
            case "D005":
            case "D047":
            case "D006":
            case "D046":
            case "D008":
            case "D027":
            case "D030":
            case "D036":
            case "D037":
            case "D041":
            {
                var hours = Math.Clamp(TryNum(answers, "Q1") ?? unit.DailyOperatingHours, 0.0, 24.0);
                var days = Math.Clamp(TryNum(answers, "Q2") ?? 7.0, 0.0, 7.0);
                var effectiveHours = hours * (days / 7.0);
                var daily = (watts * duty * effectiveHours) / 1000.0;

                // D006 TV: receiver plugged in standby (~15W * 24h = 0.36 kWh/day)
                if (deviceCode == "D006" && TryBool(answers, "Q3") == true && TryBool(answers, "Q4") == true)
                {
                    daily += 0.36;
                }

                // D036 PC: monitor not included (+35W during usage)
                if (deviceCode == "D036" && TryBool(answers, "Q3") == false)
                {
                    daily += (35.0 * effectiveHours) / 1000.0;
                }

                return (daily, effectiveHours);
            }

            // Wash / Dish cycles per week
            case "D011":
            case "D026":
            {
                var cyclesPerWeek = TryNum(answers, "Q1") ?? 3.0;
                var cycleHours = deviceCode == "D011" ? 1.2 : 1.5;
                var effectiveHours = (cyclesPerWeek * cycleHours) / 7.0;
                var daily = (watts * duty * effectiveHours) / 1000.0;
                return (daily, effectiveHours);
            }

            // Times/week + Minutes/session
            case "D013":
            case "D040":
            case "D014":
            case "D016":
            case "D019":
            case "D031":
            case "D032":
            {
                var timesPerWeek = TryNum(answers, "Q1") ?? 2.0;
                var minutes = TryNum(answers, "Q2") ?? 20.0;
                var effectiveHours = (timesPerWeek * (minutes / 60.0)) / 7.0;
                var daily = (watts * duty * effectiveHours) / 1000.0;
                return (daily, effectiveHours);
            }

            // Times/day + Minutes/use
            case "D017":
            case "D039":
            {
                var timesPerDay = TryNum(answers, "Q1") ?? 2.0;
                var minutes = TryNum(answers, "Q2") ?? (deviceCode == "D017" ? 3.0 : 60.0);
                var effectiveHours = Math.Clamp(timesPerDay * (minutes / 60.0), 0.0, 24.0);
                var daily = (watts * duty * effectiveHours) / 1000.0;
                return (daily, effectiveHours);
            }

            // Times/day only (Kettle / Blender / Coffee)
            case "D018":
            case "D020":
            case "D024":
            {
                var timesPerDay = TryNum(answers, "Q1") ?? 3.0;
                var minutesPerUse = deviceCode == "D020" ? 2.0 : 3.0;
                var effectiveHours = Math.Clamp(timesPerDay * (minutesPerUse / 60.0), 0.0, 24.0);
                var daily = (watts * duty * effectiveHours) / 1000.0;
                return (daily, effectiveHours);
            }

            // Times/week only (Hand blender / Chopper)
            case "D021":
            case "D022":
            {
                var timesPerWeek = TryNum(answers, "Q1") ?? 2.0;
                var effectiveHours = (timesPerWeek * (3.0 / 60.0)) / 7.0;
                var daily = (watts * duty * effectiveHours) / 1000.0;
                return (daily, effectiveHours);
            }

            // Gas stove auto-ignition vs manual
            case "D015":
            {
                var isManual = answers.TryGetValue("Q1", out var val)
                               && val.Contains("يدوي", StringComparison.OrdinalIgnoreCase);
                return (isManual ? 0.0 : 0.3 / 30.4167, null);
            }

            // Dispenser / Router / Water Filter (Boolean all-day / electric)
            case "D028":
            case "D038":
            {
                var allDay = TryBool(answers, "Q1") ?? true;
                var hours = allDay ? 24.0 : 12.0;
                var daily = (watts * duty * hours) / 1000.0;
                return (daily, hours);
            }

            case "D029":
            {
                var isElectric = TryBool(answers, "Q1") ?? true;
                return isElectric ? (0.5 / 30.4167, null) : (0.0, 0.0);
            }

            // Charges/month (Shaver / Toothbrush)
            case "D033":
            case "D034":
            {
                var chargesPerMonth = TryNum(answers, "Q1") ?? 4.0;
                var daily = (chargesPerMonth * (watts / 1000.0)) / 30.4167;
                return (daily, null);
            }

            default:
            {
                var hours = Math.Clamp(unit.RecordedOperatingHours ?? unit.DailyOperatingHours, 0.0, 24.0);
                return ((watts * duty * hours) / 1000.0, null);
            }
        }
    }

    private static List<string> ParseOptions(string? optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson))
        {
            return new List<string>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(optionsJson) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }
}
