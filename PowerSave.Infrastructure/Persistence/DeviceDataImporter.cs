using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Common.Helpers;
using PowerSave.Domain.Entities;

namespace PowerSave.Infrastructure.Persistence;

public sealed record DeviceImportIssue(int RowNumber, string? ProductUrl, string Reason);

public sealed class DeviceImportReport
{
    public string FilePath { get; init; } = string.Empty;
    public int TotalRowsInFile { get; set; }
    public int CategoriesCreated { get; set; }
    public int InsertedCount { get; set; }
    public int SkippedExistingCount { get; set; }
    public int SkippedDuplicateInFileCount { get; set; }
    public int InvalidRowCount { get; set; }
    public int TotalDevicesInDatabaseAfterImport { get; set; }
    public List<DeviceImportIssue> Issues { get; } = new();
    public List<string> Warnings { get; } = new();
}

/// <summary>
/// Idempotent Excel (.xlsx) importer for the Devices catalog.
/// Validates every row, prevents duplicate records by ProductUrl,
/// and reports all skipped, duplicate, or invalid rows transparently.
/// </summary>
public static class DeviceDataImporter
{
    public const string DefaultFileName = "appliances_cleaned_v500.xlsx";
    public const string EmbeddedResourceName = "PowerSave.Infrastructure.Data.appliances_cleaned_v500.xlsx";

    private static readonly IReadOnlyDictionary<string, (string NameEn, int Order)> CategoryMetadata =
        new Dictionary<string, (string NameEn, int Order)>(StringComparer.Ordinal)
        {
            ["ثلاجات"] = ("Refrigerators", 1),
            ["ديب فريزر"] = ("Freezers", 2),
            ["تكييفات"] = ("Air Conditioners", 3),
            ["مراوح"] = ("Fans", 4),
            ["غسالات ملابس"] = ("Washing Machines", 5),
            ["غسالات أطباق"] = ("Dishwashers", 6),
            ["سخانات مياه"] = ("Water Heaters", 7),
            ["شاشات تلفزيون"] = ("Televisions", 8),
            ["ميكروويف"] = ("Microwaves", 9),
            ["غلايات مياه (كاتل)"] = ("Kettles", 10),
            ["مكاوي"] = ("Irons", 11),
            ["مكانس كهربائية"] = ("Vacuum Cleaners", 12),
            ["شفاطات"] = ("Cooker Hoods", 13),
            ["شفاطات هواء"] = ("Ventilating Fans", 14),
            ["مبردات مياه (كولر)"] = ("Water Coolers", 15)
        };

    public static string? ResolveDefaultFilePath()
    {
        var candidateInOutput = Path.Combine(AppContext.BaseDirectory, "Data", DefaultFileName);
        if (File.Exists(candidateInOutput))
        {
            return candidateInOutput;
        }

        var candidateInCwd = Path.Combine(Directory.GetCurrentDirectory(), DefaultFileName);
        if (File.Exists(candidateInCwd))
        {
            return candidateInCwd;
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, DefaultFileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return null;
    }

    public static Stream? OpenDefaultExcelStream(out string sourceDescription)
    {
        var filePath = ResolveDefaultFilePath();
        if (filePath is not null)
        {
            sourceDescription = filePath;
            return File.OpenRead(filePath);
        }

        var embeddedStream = typeof(DeviceDataImporter).Assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (embeddedStream is not null)
        {
            sourceDescription = $"embedded:{EmbeddedResourceName}";
            return embeddedStream;
        }

        sourceDescription = string.Empty;
        return null;
    }

    public static async Task<DeviceImportReport> ImportFromExcelAsync(
        PowerSaveDbContext context,
        string filePath,
        DateTime? utcNow = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            throw new FileNotFoundException($"Devices Excel file not found at '{filePath}'.", filePath);
        }

        await using var stream = File.OpenRead(filePath);
        return await ImportFromStreamAsync(context, stream, filePath, utcNow, cancellationToken);
    }

    public static async Task<DeviceImportReport> ImportFromStreamAsync(
        PowerSaveDbContext context,
        Stream excelStream,
        string sourceDescription,
        DateTime? utcNow = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(excelStream);

        var report = new DeviceImportReport { FilePath = sourceDescription };
        var rows = ReadWorksheetRows(excelStream);
        if (rows.Count <= 1)
        {
            report.TotalDevicesInDatabaseAfterImport = await context.Devices.CountAsync(cancellationToken);
            return report;
        }

        var headers = BuildHeaderMap(rows[0]);
        var existingCategories = await context.DeviceCategories
            .ToDictionaryAsync(c => c.NameAr, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var existingUrls = new HashSet<string>(
            await context.Devices.AsNoTracking().Select(d => d.ProductUrl).ToListAsync(cancellationToken),
            StringComparer.OrdinalIgnoreCase);

        var seenFileUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenBrandModels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var seenBrandNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var categoriesToAdd = new List<DeviceCategory>();
        var devicesToAdd = new List<Device>();
        var timestamp = utcNow ?? DateTime.UtcNow;
        int nextDisplayOrder = existingCategories.Count > 0
            ? existingCategories.Values.Max(c => c.DisplayOrder) + 1
            : CategoryMetadata.Count + 1;

        for (int i = 1; i < rows.Count; i++)
        {
            var rowNumber = rows[i].RowNumber;
            var cells = rows[i].Cells;

            if (cells.Values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            report.TotalRowsInFile++;

            if (!TryParseDeviceRow(
                rowNumber,
                cells,
                headers,
                out var parsed,
                out var issueReason))
            {
                report.InvalidRowCount++;
                report.Issues.Add(new DeviceImportIssue(rowNumber, GetCell(cells, headers, "product_url"), issueReason!));
                continue;
            }

            if (!seenFileUrls.Add(parsed!.ProductUrl))
            {
                report.SkippedDuplicateInFileCount++;
                report.Issues.Add(new DeviceImportIssue(rowNumber, parsed.ProductUrl, "Duplicate product_url within source file."));
                continue;
            }

            if (existingUrls.Contains(parsed.ProductUrl))
            {
                report.SkippedExistingCount++;
                continue;
            }

            if (parsed.Model is not null)
            {
                var bmKey = $"{parsed.CategoryNameAr}|{parsed.Brand}|{parsed.Model}";
                if (seenBrandModels.TryGetValue(bmKey, out var firstUrl))
                {
                    report.Warnings.Add(
                        $"Row {rowNumber}: duplicate (Category, Brand, Model) '{bmKey}' under distinct URL '{parsed.ProductUrl}' (first seen at '{firstUrl}').");
                }
                else
                {
                    seenBrandModels[bmKey] = parsed.ProductUrl;
                }
            }

            var bnKey = $"{parsed.CategoryNameAr}|{parsed.Brand}|{parsed.ProductName}";
            if (seenBrandNames.TryGetValue(bnKey, out var firstNameUrl))
            {
                report.Warnings.Add(
                    $"Row {rowNumber}: duplicate (Category, Brand, ProductName) '{bnKey}' under distinct URL '{parsed.ProductUrl}' (first seen at '{firstNameUrl}').");
            }
            else
            {
                seenBrandNames[bnKey] = parsed.ProductUrl;
            }

            if (!existingCategories.TryGetValue(parsed.CategoryNameAr, out var category))
            {
                var meta = CategoryMetadata.TryGetValue(parsed.CategoryNameAr, out var known)
                    ? known
                    : (NameEn: parsed.CategoryNameAr, Order: nextDisplayOrder++);

                category = new DeviceCategory
                {
                    Id = Guid.NewGuid(),
                    NameAr = parsed.CategoryNameAr,
                    NameEn = meta.NameEn,
                    DisplayOrder = meta.Order
                };
                existingCategories[parsed.CategoryNameAr] = category;
                categoriesToAdd.Add(category);
                report.CategoriesCreated++;
            }

            var device = new Device
            {
                Id = Guid.NewGuid(),
                CategoryId = category.Id,
                Source = parsed.Source,
                Brand = parsed.Brand,
                Model = parsed.Model,
                ProductName = parsed.ProductName,
                ProductNameOriginal = parsed.ProductNameOriginal,
                ScreenSizeInch = parsed.ScreenSizeInch,
                Resolution = parsed.Resolution,
                DisplayTechnology = parsed.DisplayTechnology,
                IsSmart = parsed.IsSmart,
                HasBuiltinReceiver = parsed.HasBuiltinReceiver,
                PowerSource = parsed.PowerSource,
                IsInverter = parsed.IsInverter,
                EnergyClass = parsed.EnergyClass,
                CapacityValue = parsed.CapacityValue,
                CapacityUnit = parsed.CapacityUnit,
                RatedWatts = parsed.RatedWatts,
                DutyCycle = parsed.DutyCycle,
                WattsSource = parsed.WattsSource,
                EffectiveWatts = parsed.EffectiveWatts,
                KwhPerHour = parsed.KwhPerHour,
                ProductUrl = parsed.ProductUrl,
                CreatedAtUtc = timestamp,
                UpdatedAtUtc = timestamp
            };

            devicesToAdd.Add(device);
            existingUrls.Add(parsed.ProductUrl);
        }

        if (categoriesToAdd.Count > 0)
        {
            await context.DeviceCategories.AddRangeAsync(categoriesToAdd, cancellationToken);
        }

        if (devicesToAdd.Count > 0)
        {
            await context.Devices.AddRangeAsync(devicesToAdd, cancellationToken);
        }

        if (categoriesToAdd.Count > 0 || devicesToAdd.Count > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        report.InsertedCount = devicesToAdd.Count;
        report.TotalDevicesInDatabaseAfterImport = await context.Devices.CountAsync(cancellationToken);
        return report;
    }

    private static bool TryParseDeviceRow(
        int rowNumber,
        IReadOnlyDictionary<string, string> cells,
        IReadOnlyDictionary<string, string> headers,
        out ParsedDeviceRow? parsed,
        out string? error)
    {
        parsed = null;
        error = null;

        var source = DeviceTextNormalizer.CleanRequired(GetCell(cells, headers, "source"));
        var category = DeviceTextNormalizer.CleanRequired(GetCell(cells, headers, "category"));
        var brand = DeviceTextNormalizer.CleanRequired(GetCell(cells, headers, "brand"));
        var model = DeviceTextNormalizer.CleanOptional(GetCell(cells, headers, "model"));
        var productName = DeviceTextNormalizer.CleanRequired(GetCell(cells, headers, "product_name"));
        var productNameOriginal = DeviceTextNormalizer.CleanOptional(GetCell(cells, headers, "product_name_original")) ?? productName;
        var powerSource = DeviceTextNormalizer.CleanRequired(GetCell(cells, headers, "power_source"));
        var wattsSource = DeviceTextNormalizer.CleanRequired(GetCell(cells, headers, "watts_source"));
        var productUrl = DeviceTextNormalizer.CleanRequired(GetCell(cells, headers, "product_url"));

        if (source.Length == 0 || category.Length == 0 || brand.Length == 0 || productName.Length == 0
            || powerSource.Length == 0 || wattsSource.Length == 0 || productUrl.Length == 0)
        {
            error = $"Row {rowNumber}: missing one or more required fields (source, category, brand, product_name, power_source, watts_source, product_url).";
            return false;
        }

        if (productUrl.Length > 850 || !Uri.TryCreate(productUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = $"Row {rowNumber}: invalid or oversized product_url '{productUrl}'.";
            return false;
        }

        if (!TryParsePositiveDouble(GetCell(cells, headers, "rated_watts"), out var ratedWatts))
        {
            error = $"Row {rowNumber}: invalid rated_watts.";
            return false;
        }

        if (!TryParsePositiveDouble(GetCell(cells, headers, "duty_cycle"), out var dutyCycle) || dutyCycle > 1.0)
        {
            error = $"Row {rowNumber}: invalid duty_cycle.";
            return false;
        }

        var effText = GetCell(cells, headers, "effective_watts");
        double effectiveWatts;
        if (string.IsNullOrWhiteSpace(effText))
        {
            effectiveWatts = Math.Round(ratedWatts * dutyCycle, 4);
        }
        else if (!TryParsePositiveDouble(effText, out effectiveWatts))
        {
            error = $"Row {rowNumber}: invalid effective_watts.";
            return false;
        }

        var kwhText = GetCell(cells, headers, "kwh_per_hour");
        double kwhPerHour;
        if (string.IsNullOrWhiteSpace(kwhText))
        {
            kwhPerHour = Math.Round(effectiveWatts / 1000.0, 6);
        }
        else if (!TryParsePositiveDouble(kwhText, out kwhPerHour))
        {
            error = $"Row {rowNumber}: invalid kwh_per_hour.";
            return false;
        }

        if (!TryParseOptionalDouble(GetCell(cells, headers, "screen_size_inch"), out var screenSizeInch))
        {
            error = $"Row {rowNumber}: invalid screen_size_inch.";
            return false;
        }

        if (!TryParseOptionalDouble(GetCell(cells, headers, "capacity_value"), out var capacityValue))
        {
            error = $"Row {rowNumber}: invalid capacity_value.";
            return false;
        }

        if (!TryParseOptionalBool(GetCell(cells, headers, "is_smart"), out var isSmart))
        {
            error = $"Row {rowNumber}: invalid is_smart boolean.";
            return false;
        }

        if (!TryParseOptionalBool(GetCell(cells, headers, "has_builtin_receiver"), out var hasBuiltinReceiver))
        {
            error = $"Row {rowNumber}: invalid has_builtin_receiver boolean.";
            return false;
        }

        if (!TryParseOptionalBool(GetCell(cells, headers, "is_inverter"), out var isInverterOpt))
        {
            error = $"Row {rowNumber}: invalid is_inverter boolean.";
            return false;
        }

        var resolution = DeviceTextNormalizer.CleanOptional(GetCell(cells, headers, "resolution"));
        var displayTech = DeviceTextNormalizer.CleanOptional(GetCell(cells, headers, "display_technology"));
        var energyClass = DeviceTextNormalizer.CleanOptional(GetCell(cells, headers, "energy_class"));
        var capacityUnit = DeviceTextNormalizer.CleanOptional(GetCell(cells, headers, "capacity_unit"));

        if (source.Length > 50 || category.Length > 150 || brand.Length > 150 || (model?.Length > 150)
            || productName.Length > 500 || productNameOriginal.Length > 500
            || (resolution?.Length > 50) || (displayTech?.Length > 50)
            || powerSource.Length > 50 || (energyClass?.Length > 20)
            || (capacityUnit?.Length > 50) || wattsSource.Length > 50)
        {
            error = $"Row {rowNumber}: one or more fields exceed column max lengths.";
            return false;
        }

        parsed = new ParsedDeviceRow(
            source,
            category,
            brand,
            model,
            productName,
            productNameOriginal,
            screenSizeInch,
            resolution,
            displayTech,
            isSmart,
            hasBuiltinReceiver,
            powerSource,
            isInverterOpt ?? false,
            energyClass,
            capacityValue,
            capacityUnit,
            ratedWatts,
            dutyCycle,
            wattsSource,
            effectiveWatts,
            kwhPerHour,
            productUrl);

        return true;
    }

    private static Dictionary<string, string> BuildHeaderMap(WorksheetRow headerRow)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in headerRow.Cells)
        {
            var headerName = DeviceTextNormalizer.CleanRequired(kvp.Value);
            if (headerName.Length > 0)
            {
                map[headerName] = kvp.Key;
            }
        }

        string[] requiredHeaders =
        {
            "source", "category", "brand", "product_name", "power_source",
            "rated_watts", "duty_cycle", "watts_source", "product_url"
        };

        foreach (var required in requiredHeaders)
        {
            if (!map.ContainsKey(required))
            {
                throw new InvalidDataException($"Excel worksheet is missing required column '{required}'.");
            }
        }

        return map;
    }

    private static string? GetCell(
        IReadOnlyDictionary<string, string> cells,
        IReadOnlyDictionary<string, string> headers,
        string columnName)
    {
        if (!headers.TryGetValue(columnName, out var columnLetter))
        {
            return null;
        }

        return cells.TryGetValue(columnLetter, out var value) ? value : null;
    }

    private static bool TryParsePositiveDouble(string? raw, out double value)
    {
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value) && value > 0)
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryParseOptionalDouble(string? raw, out double? value)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = null;
            return true;
        }

        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            && double.IsFinite(parsed) && parsed > 0)
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }

    private static bool TryParseOptionalBool(string? raw, out bool? value)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = null;
            return true;
        }

        var trimmed = raw.Trim();
        if (trimmed == "1" || trimmed.Equals("true", StringComparison.OrdinalIgnoreCase))
        {
            value = true;
            return true;
        }

        if (trimmed == "0" || trimmed.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            value = false;
            return true;
        }

        value = null;
        return false;
    }

    private static List<WorksheetRow> ReadWorksheetRows(Stream excelStream)
    {
        using var archive = new ZipArchive(excelStream, ZipArchiveMode.Read, leaveOpen: true);
        var sharedStrings = ReadSharedStrings(archive);
        var sheetEntry = ResolveFirstWorksheetEntry(archive);

        using var stream = sheetEntry.Open();
        var doc = XDocument.Load(stream);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        var result = new List<WorksheetRow>();
        foreach (var rowElement in doc.Descendants(ns + "row"))
        {
            int rowNumber = int.TryParse((string?)rowElement.Attribute("r"), out var rNum) ? rNum : result.Count + 1;
            var cells = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var cellElement in rowElement.Elements(ns + "c"))
            {
                var cellRef = (string?)cellElement.Attribute("r");
                if (string.IsNullOrEmpty(cellRef))
                {
                    continue;
                }

                var colLetters = ExtractColumnLetters(cellRef);
                var cellType = (string?)cellElement.Attribute("t");
                string cellValue;

                if (cellType == "inlineStr")
                {
                    cellValue = string.Concat(cellElement.Descendants(ns + "t").Select(t => t.Value));
                }
                else if (cellType == "s")
                {
                    var idxText = cellElement.Element(ns + "v")?.Value;
                    cellValue = int.TryParse(idxText, out var idx) && idx >= 0 && idx < sharedStrings.Count
                        ? sharedStrings[idx]
                        : string.Empty;
                }
                else
                {
                    cellValue = cellElement.Element(ns + "v")?.Value ?? string.Empty;
                }

                cells[colLetters] = cellValue;
            }

            result.Add(new WorksheetRow(rowNumber, cells));
        }

        return result;
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null)
        {
            return new List<string>();
        }

        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        return doc.Descendants(ns + "si")
            .Select(si => string.Concat(si.Descendants(ns + "t").Select(t => t.Value)))
            .ToList();
    }

    private static ZipArchiveEntry ResolveFirstWorksheetEntry(ZipArchive archive)
    {
        return archive.GetEntry("xl/worksheets/sheet1.xml")
            ?? archive.Entries.FirstOrDefault(e => e.FullName.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("No worksheet XML entry found inside the Excel archive.");
    }

    private static string ExtractColumnLetters(string cellRef)
    {
        int i = 0;
        while (i < cellRef.Length && char.IsLetter(cellRef[i]))
        {
            i++;
        }

        return cellRef[..i];
    }

    private sealed record WorksheetRow(int RowNumber, Dictionary<string, string> Cells);

    private sealed record ParsedDeviceRow(
        string Source,
        string CategoryNameAr,
        string Brand,
        string? Model,
        string ProductName,
        string ProductNameOriginal,
        double? ScreenSizeInch,
        string? Resolution,
        string? DisplayTechnology,
        bool? IsSmart,
        bool? HasBuiltinReceiver,
        string PowerSource,
        bool IsInverter,
        string? EnergyClass,
        double? CapacityValue,
        string? CapacityUnit,
        double RatedWatts,
        double DutyCycle,
        string WattsSource,
        double EffectiveWatts,
        double KwhPerHour,
        string ProductUrl);
}
