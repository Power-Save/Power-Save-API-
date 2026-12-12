using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Domain.Entities;
using PowerSave.Domain.Enums;

namespace PowerSave.Infrastructure.Persistence;

internal static class GenericDefaultsSeeder
{
    private const string EmbeddedResourceName = "PowerSave.Infrastructure.Data.generic_defaults_v4.csv";

    internal sealed record GenericDefaultRow(
        string GenericId,
        string DeviceCode,
        int ParetoTier,
        string Variant,
        bool IsDefaultVariant,
        string NameAr,
        bool IsInverter,
        string Confidence,
        double TypicalWatts,
        double DutyCycle,
        double KwhPerHour,
        double? MonthlyKwhMedium);

    private sealed record CatalogMetadata(
        ApplianceCategoryType CategoryType,
        string NameEn,
        double DefaultDailyHours,
        bool IsModelSensitive,
        int MaxAllowedQuantity);

    private static readonly IReadOnlyDictionary<string, CatalogMetadata> MetadataByGenericId =
        new Dictionary<string, CatalogMetadata>(StringComparer.OrdinalIgnoreCase)
        {
            ["GEN_FRIDGE_STD"] = new(ApplianceCategoryType.Kitchen, "Refrigerator (Standard)", 24, true, 5),
            ["GEN_FRIDGE_INV"] = new(ApplianceCategoryType.Kitchen, "Refrigerator (Inverter)", 24, true, 5),
            ["GEN_FREEZER_STD"] = new(ApplianceCategoryType.Kitchen, "Deep Freezer (Standard)", 24, true, 5),
            ["GEN_FREEZER_INV"] = new(ApplianceCategoryType.Kitchen, "Deep Freezer (Inverter)", 24, true, 5),
            ["GEN_AC_STD"] = new(ApplianceCategoryType.CoolingAndHeating, "Air Conditioner (Standard)", 8, true, 10),
            ["GEN_AC_INV"] = new(ApplianceCategoryType.CoolingAndHeating, "Air Conditioner (Inverter)", 8, true, 10),
            ["GEN_CEILING_FAN_STD"] = new(ApplianceCategoryType.CoolingAndHeating, "Ceiling Fan", 12, false, 15),
            ["GEN_STAND_FAN_STD"] = new(ApplianceCategoryType.CoolingAndHeating, "Stand / Desk Fan", 12, false, 15),
            ["GEN_TV_STD"] = new(ApplianceCategoryType.EntertainmentAndScreens, "TV Screen (LED / Smart)", 6, true, 8),
            ["GEN_CONSOLE_STD"] = new(ApplianceCategoryType.EntertainmentAndScreens, "Game Console", 3, false, 4),
            ["GEN_LED_STD"] = new(ApplianceCategoryType.Lighting, "LED Light Bulbs", 6, false, 50),
            ["GEN_CFL_STD"] = new(ApplianceCategoryType.Lighting, "CFL / Fluorescent Lamps", 6, false, 30),
            ["GEN_WASHER_STD"] = new(ApplianceCategoryType.LaundryAndCleaning, "Washing Machine (Standard)", 1.5, true, 3),
            ["GEN_WASHER_INV"] = new(ApplianceCategoryType.LaundryAndCleaning, "Washing Machine (Inverter)", 1.5, true, 3),
            ["GEN_DISHWASHER_STD"] = new(ApplianceCategoryType.Kitchen, "Dishwasher (Standard)", 1.5, true, 3),
            ["GEN_DISHWASHER_INV"] = new(ApplianceCategoryType.Kitchen, "Dishwasher (Inverter)", 1.5, true, 3),
            ["GEN_HEATER_INSTANT"] = new(ApplianceCategoryType.WaterAndHeating, "Instant Electric Water Heater", 0.5, true, 5),
            ["GEN_HEATER_STD"] = new(ApplianceCategoryType.WaterAndHeating, "Electric Water Heater (Tank)", 4, true, 5),
            ["GEN_DISPENSER_STD"] = new(ApplianceCategoryType.WaterAndHeating, "Water Dispenser (Cooler)", 24, false, 3),
            ["GEN_WATER_PUMP_STD"] = new(ApplianceCategoryType.WaterAndHeating, "Water Pump / Motor", 2, false, 3),
            ["GEN_MONITOR_STD"] = new(ApplianceCategoryType.EntertainmentAndScreens, "Computer Monitor", 6, false, 5),
            ["GEN_ROUTER_STD"] = new(ApplianceCategoryType.EntertainmentAndScreens, "Internet Router", 24, false, 3),
            ["GEN_LAPTOP_STD"] = new(ApplianceCategoryType.EntertainmentAndScreens, "Laptop Charger", 6, false, 6),
            ["GEN_CRT_TV_STD"] = new(ApplianceCategoryType.EntertainmentAndScreens, "Old CRT TV", 4, false, 3),
            ["GEN_PC_STD"] = new(ApplianceCategoryType.EntertainmentAndScreens, "Computer PC Setup", 4, false, 4),
            ["GEN_SPACE_HEATER_STD"] = new(ApplianceCategoryType.CoolingAndHeating, "Electric Space Heater", 4, false, 5),
            ["GEN_DRY_IRON_STD"] = new(ApplianceCategoryType.LaundryAndCleaning, "Dry Clothes Iron", 0.5, false, 3),
            ["GEN_VACUUM_STD"] = new(ApplianceCategoryType.LaundryAndCleaning, "Vacuum Cleaner (Corded)", 0.25, true, 3),
            ["GEN_OVEN_STD"] = new(ApplianceCategoryType.Kitchen, "Electric Oven", 0.5, false, 3),
            ["GEN_MICROWAVE_STD"] = new(ApplianceCategoryType.Kitchen, "Microwave", 0.5, false, 3),
            ["GEN_KETTLE_STD"] = new(ApplianceCategoryType.Kitchen, "Electric Kettle", 0.5, false, 3),
            ["GEN_AIR_FRYER_STD"] = new(ApplianceCategoryType.Kitchen, "Air Fryer", 0.5, false, 3),
            ["GEN_COFFEE_STD"] = new(ApplianceCategoryType.Kitchen, "Coffee Machine", 0.25, false, 3),
            ["GEN_HAIR_DRYER_STD"] = new(ApplianceCategoryType.Other, "Hair Dryer", 0.2, false, 4),
            ["GEN_STEAM_IRON_STD"] = new(ApplianceCategoryType.LaundryAndCleaning, "Steam Clothes Iron", 0.5, false, 3),
            ["GEN_STOVE_IGN_STD"] = new(ApplianceCategoryType.Kitchen, "Gas Stove (Auto-Ignition)", 2, false, 2),
            ["GEN_BLENDER_STD"] = new(ApplianceCategoryType.Kitchen, "Electric Blender", 0.1, false, 3),
            ["GEN_HAND_BLENDER_STD"] = new(ApplianceCategoryType.Kitchen, "Hand Blender", 0.1, false, 3),
            ["GEN_CHOPPER_STD"] = new(ApplianceCategoryType.Kitchen, "Food Chopper / Processor", 0.1, false, 3),
            ["GEN_WATER_FILTER_STD"] = new(ApplianceCategoryType.WaterAndHeating, "Electric Water Filter", 1, false, 3),
            ["GEN_HAIR_IRON_STD"] = new(ApplianceCategoryType.Other, "Hair Straightener", 0.3, false, 4),
            ["GEN_SHAVER_STD"] = new(ApplianceCategoryType.Other, "Electric Shaver / Trimmer", 0.2, false, 4),
            ["GEN_TOOTHBRUSH_STD"] = new(ApplianceCategoryType.Other, "Electric Toothbrush", 0.2, false, 6),
            ["GEN_EXHAUST_FAN_STD"] = new(ApplianceCategoryType.CoolingAndHeating, "Exhaust Fan (Bath / Kitchen)", 2, false, 6),
            ["GEN_KITCHEN_HOOD_STD"] = new(ApplianceCategoryType.Kitchen, "Kitchen Range Hood", 2, false, 2),
        };

    private static readonly IReadOnlyDictionary<string, string> LegacyNameEnToGenericId =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Air Conditioner 1.5 HP"] = "GEN_AC_STD",
            ["Ceiling / Stand Fan"] = "GEN_STAND_FAN_STD",
            ["Refrigerator"] = "GEN_FRIDGE_STD",
            ["Deep Freezer"] = "GEN_FREEZER_STD",
            ["Microwave"] = "GEN_MICROWAVE_STD",
            ["Electric Kettle"] = "GEN_KETTLE_STD",
            ["Automatic Washing Machine"] = "GEN_WASHER_STD",
            ["Clothes Iron"] = "GEN_DRY_IRON_STD",
            ["TV Screen (LED / Smart)"] = "GEN_TV_STD",
            ["Electric Water Heater"] = "GEN_HEATER_STD",
            ["LED Light Bulbs"] = "GEN_LED_STD",
        };

    public static IReadOnlyList<GenericDefaultRow> LoadRows()
    {
        using var stream = OpenCsvStream();
        if (stream is null)
        {
            return Array.Empty<GenericDefaultRow>();
        }

        using var reader = new StreamReader(stream);
        var headerLine = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(headerLine))
        {
            return Array.Empty<GenericDefaultRow>();
        }

        var rows = new List<GenericDefaultRow>();
        while (!reader.EndOfStream)
        {
            var line = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var cols = line.Split(',');
            if (cols.Length < 14)
            {
                continue;
            }

            if (!int.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var tier))
            {
                tier = 1;
            }

            _ = bool.TryParse(cols[4], out var isDefaultVariant);
            _ = bool.TryParse(cols[6], out var isInverter);
            _ = double.TryParse(cols[10], NumberStyles.Float, CultureInfo.InvariantCulture, out var typicalWatts);
            if (!double.TryParse(cols[11], NumberStyles.Float, CultureInfo.InvariantCulture, out var dutyCycle) || dutyCycle <= 0)
            {
                dutyCycle = 1.0;
            }

            _ = double.TryParse(cols[12], NumberStyles.Float, CultureInfo.InvariantCulture, out var kwhPerHour);
            double? monthlyKwhMedium = double.TryParse(cols[13], NumberStyles.Float, CultureInfo.InvariantCulture, out var m)
                ? m
                : null;

            rows.Add(new GenericDefaultRow(
                GenericId: cols[0].Trim(),
                DeviceCode: cols[1].Trim(),
                ParetoTier: tier,
                Variant: string.IsNullOrWhiteSpace(cols[3]) ? "default" : cols[3].Trim(),
                IsDefaultVariant: isDefaultVariant,
                NameAr: cols[5].Trim(),
                IsInverter: isInverter,
                Confidence: string.IsNullOrWhiteSpace(cols[9]) ? "medium" : cols[9].Trim().ToLowerInvariant(),
                TypicalWatts: typicalWatts,
                DutyCycle: dutyCycle,
                KwhPerHour: kwhPerHour,
                MonthlyKwhMedium: monthlyKwhMedium));
        }

        if (!rows.Any(r => r.DeviceCode.Equals("D036", StringComparison.OrdinalIgnoreCase)))
        {
            rows.Add(new GenericDefaultRow(
                GenericId: "GEN_PC_STD",
                DeviceCode: "D036",
                ParetoTier: 1,
                Variant: "default",
                IsDefaultVariant: true,
                NameAr: "تجميعة كمبيوتر",
                IsInverter: false,
                Confidence: "low",
                TypicalWatts: 180.0,
                DutyCycle: 1.0,
                KwhPerHour: 0.18,
                MonthlyKwhMedium: null));
        }

        return rows;
    }

    public static async Task SyncGenericDefaultsAsync(PowerSaveDbContext context)
    {
        var rows = LoadRows();
        if (rows.Count == 0)
        {
            return;
        }

        var categories = await context.ApplianceCategories.ToListAsync();
        if (categories.Count == 0)
        {
            return;
        }

        var categoryByType = categories.ToDictionary(c => c.CategoryType);
        var fallbackCategory = categoryByType.TryGetValue(ApplianceCategoryType.Other, out var other)
            ? other
            : categories[0];

        var existingCatalogs = await context.ApplianceCatalogs.ToListAsync();
        var existingByGenericId = existingCatalogs
            .Where(c => !string.IsNullOrWhiteSpace(c.GenericId))
            .ToDictionary(c => c.GenericId!, StringComparer.OrdinalIgnoreCase);

        bool changed = false;

        // Backfill legacy seeded items that don't yet have GenericId/DutyCycle metadata
        foreach (var catalog in existingCatalogs.Where(c => string.IsNullOrWhiteSpace(c.GenericId)))
        {
            if (LegacyNameEnToGenericId.TryGetValue(catalog.NameEn, out var mappedGenericId))
            {
                var row = rows.FirstOrDefault(r => r.GenericId.Equals(mappedGenericId, StringComparison.OrdinalIgnoreCase));
                if (row is not null)
                {
                    ApplyRowToCatalog(catalog, row);
                    existingByGenericId[row.GenericId] = catalog;
                    changed = true;
                }
            }
        }

        foreach (var row in rows)
        {
            if (existingByGenericId.ContainsKey(row.GenericId))
            {
                continue;
            }

            var meta = MetadataByGenericId.TryGetValue(row.GenericId, out var m)
                ? m
                : new CatalogMetadata(ApplianceCategoryType.Other, row.GenericId, 1.0, false, 10);

            var category = categoryByType.TryGetValue(meta.CategoryType, out var cat)
                ? cat
                : fallbackCategory;

            var entity = new ApplianceCatalog
            {
                Id = Guid.NewGuid(),
                CategoryId = category.Id,
                NameAr = row.NameAr,
                NameEn = meta.NameEn,
                IsModelSensitive = meta.IsModelSensitive,
                DefaultWattage = row.TypicalWatts,
                DefaultDailyHours = ResolveDefaultDailyHours(row, meta.DefaultDailyHours),
                MaxAllowedQuantity = meta.MaxAllowedQuantity,
            };

            ApplyRowToCatalog(entity, row);
            context.ApplianceCatalogs.Add(entity);
            existingByGenericId[row.GenericId] = entity;
            changed = true;
        }

        if (changed)
        {
            await context.SaveChangesAsync();
        }
    }

    private static void ApplyRowToCatalog(ApplianceCatalog catalog, GenericDefaultRow row)
    {
        catalog.DeviceCode = row.DeviceCode;
        catalog.GenericId = row.GenericId;
        catalog.ParetoTier = row.ParetoTier;
        catalog.Variant = row.Variant;
        catalog.IsInverter = row.IsInverter;
        catalog.DutyCycle = row.DutyCycle;
        catalog.MonthlyKwhMedium = row.MonthlyKwhMedium;
        catalog.Confidence = row.Confidence;

        // Only update DefaultWattage for generic-backed entries when positive
        if (row.TypicalWatts > 0)
        {
            catalog.DefaultWattage = row.TypicalWatts;
        }
    }

    private static double ResolveDefaultDailyHours(GenericDefaultRow row, double fallbackDailyHours)
    {
        if (row.ParetoTier > 1 && row.MonthlyKwhMedium.HasValue && row.TypicalWatts > 0 && row.DutyCycle > 0)
        {
            // Derive equivalent daily hours so legacy (Wattage * DutyCycle * Hours / 1000 * 30.42) matches MonthlyKwhMedium
            var dailyKwh = row.MonthlyKwhMedium.Value / 30.4167;
            var equivalentHours = (dailyKwh * 1000.0) / (row.TypicalWatts * row.DutyCycle);
            return Math.Round(Math.Clamp(equivalentHours, 0.01, 24.0), 4);
        }

        return fallbackDailyHours;
    }

    private static Stream? OpenCsvStream()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var embedded = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (embedded is not null)
        {
            return embedded;
        }

        var diskPath = Path.Combine(AppContext.BaseDirectory, "generic_defaults_v4.csv");
        if (File.Exists(diskPath))
        {
            return File.OpenRead(diskPath);
        }

        return null;
    }
}
