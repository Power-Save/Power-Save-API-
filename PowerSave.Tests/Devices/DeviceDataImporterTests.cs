using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Infrastructure.Persistence;
using Xunit;

namespace PowerSave.Tests.Devices;

public class DeviceDataImporterTests
{
    [Fact]
    public async Task ImportFromExcel_RealDataset_ImportsAll1334ValidDevicesAndIsIdempotent()
    {
        var filePath = DeviceDataImporter.ResolveDefaultFilePath();
        Assert.NotNull(filePath);
        Assert.True(File.Exists(filePath));

        var options = new DbContextOptionsBuilder<PowerSaveDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        await using var context = new PowerSaveDbContext(options);

        var firstReport = await DeviceDataImporter.ImportFromExcelAsync(context, filePath!);

        Assert.Equal(1334, firstReport.TotalRowsInFile);
        Assert.Equal(15, firstReport.CategoriesCreated);
        Assert.Equal(1334, firstReport.InsertedCount);
        Assert.Equal(0, firstReport.InvalidRowCount);
        Assert.Equal(0, firstReport.SkippedDuplicateInFileCount);
        Assert.Equal(0, firstReport.SkippedExistingCount);
        Assert.Equal(1334, firstReport.TotalDevicesInDatabaseAfterImport);
        Assert.Empty(firstReport.Issues);
        Assert.NotEmpty(firstReport.Warnings);

        var bekoSample = await context.Devices.FirstOrDefaultAsync(
            d => d.ProductUrl == "https://www.raneen.com/ar/beko-freestanding-dishwasher-15-place-settings-6-programs-bdfn26520xq-silver-bdfn26520xqslv");
        Assert.NotNull(bekoSample);
        Assert.Equal("BDFN26520XQ", bekoSample!.Model);

        var secondReport = await DeviceDataImporter.ImportFromExcelAsync(context, filePath!);

        Assert.Equal(1334, secondReport.TotalRowsInFile);
        Assert.Equal(0, secondReport.CategoriesCreated);
        Assert.Equal(0, secondReport.InsertedCount);
        Assert.Equal(1334, secondReport.SkippedExistingCount);
        Assert.Equal(1334, secondReport.TotalDevicesInDatabaseAfterImport);
    }

    [Fact]
    public async Task ImportFromStream_EmbeddedResource_ImportsAll1334DevicesEvenWithoutDiskFile()
    {
        await using var embeddedStream = typeof(DeviceDataImporter).Assembly
            .GetManifestResourceStream(DeviceDataImporter.EmbeddedResourceName);

        Assert.NotNull(embeddedStream);

        var options = new DbContextOptionsBuilder<PowerSaveDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        await using var context = new PowerSaveDbContext(options);

        var report = await DeviceDataImporter.ImportFromStreamAsync(
            context,
            embeddedStream!,
            $"embedded:{DeviceDataImporter.EmbeddedResourceName}");

        Assert.Equal(1334, report.TotalRowsInFile);
        Assert.Equal(15, report.CategoriesCreated);
        Assert.Equal(1334, report.InsertedCount);
        Assert.Equal(0, report.InvalidRowCount);
        Assert.Equal(1334, report.TotalDevicesInDatabaseAfterImport);
    }

    [Fact]
    public async Task ImportFromExcel_WithInvalidAndDuplicateRows_ReportsEveryFailedRowClearly()
    {
        var tempXlsx = Path.Combine(Path.GetTempPath(), $"devices_test_{Guid.NewGuid():N}.xlsx");
        try
        {
            CreateSyntheticWorkbook(tempXlsx);

            var options = new DbContextOptionsBuilder<PowerSaveDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            await using var context = new PowerSaveDbContext(options);

            var report = await DeviceDataImporter.ImportFromExcelAsync(context, tempXlsx);

            Assert.Equal(5, report.TotalRowsInFile);
            Assert.Equal(1, report.InsertedCount);
            Assert.Equal(1, report.SkippedDuplicateInFileCount);
            Assert.Equal(3, report.InvalidRowCount);
            Assert.Equal(4, report.Issues.Count);
            Assert.Equal(1, report.TotalDevicesInDatabaseAfterImport);
        }
        finally
        {
            if (File.Exists(tempXlsx))
            {
                File.Delete(tempXlsx);
            }
        }
    }

    private static void CreateSyntheticWorkbook(string path)
    {
        var sheetXml = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <sheetData>
                <row r="1">
                  <c r="A1" t="inlineStr"><is><t>source</t></is></c>
                  <c r="B1" t="inlineStr"><is><t>category</t></is></c>
                  <c r="C1" t="inlineStr"><is><t>brand</t></is></c>
                  <c r="D1" t="inlineStr"><is><t>model</t></is></c>
                  <c r="E1" t="inlineStr"><is><t>product_name</t></is></c>
                  <c r="F1" t="inlineStr"><is><t>product_name_original</t></is></c>
                  <c r="L1" t="inlineStr"><is><t>power_source</t></is></c>
                  <c r="M1" t="inlineStr"><is><t>is_inverter</t></is></c>
                  <c r="Q1" t="inlineStr"><is><t>rated_watts</t></is></c>
                  <c r="R1" t="inlineStr"><is><t>duty_cycle</t></is></c>
                  <c r="S1" t="inlineStr"><is><t>watts_source</t></is></c>
                  <c r="T1" t="inlineStr"><is><t>effective_watts</t></is></c>
                  <c r="U1" t="inlineStr"><is><t>kwh_per_hour</t></is></c>
                  <c r="V1" t="inlineStr"><is><t>product_url</t></is></c>
                </row>
                <row r="2">
                  <c r="A2" t="inlineStr"><is><t>manual</t></is></c>
                  <c r="B2" t="inlineStr"><is><t>ثلاجات</t></is></c>
                  <c r="C2" t="inlineStr"><is><t>شارب</t></is></c>
                  <c r="D2" t="inlineStr"><is><t>SJ-VALID</t></is></c>
                  <c r="E2" t="inlineStr"><is><t>ثلاجة شارب - SJ-VALID</t></is></c>
                  <c r="F2" t="inlineStr"><is><t>ثلاجة شارب SJ-VALID</t></is></c>
                  <c r="L2" t="inlineStr"><is><t>كهرباء</t></is></c>
                  <c r="M2" t="b"><v>1</v></c>
                  <c r="Q2" t="n"><v>160</v></c>
                  <c r="R2" t="n"><v>0.28</v></c>
                  <c r="S2" t="inlineStr"><is><t>estimated</t></is></c>
                  <c r="T2" t="n"><v>44.8</v></c>
                  <c r="U2" t="n"><v>0.0448</v></c>
                  <c r="V2" t="inlineStr"><is><t>https://example.com/valid</t></is></c>
                </row>
                <row r="3">
                  <c r="A3" t="inlineStr"><is><t>manual</t></is></c>
                  <c r="B3" t="inlineStr"><is><t>ثلاجات</t></is></c>
                  <c r="C3" t="inlineStr"><is><t>شارب</t></is></c>
                  <c r="D3" t="inlineStr"><is><t>SJ-DUP</t></is></c>
                  <c r="E3" t="inlineStr"><is><t>ثلاجة مكررة</t></is></c>
                  <c r="F3" t="inlineStr"><is><t>ثلاجة مكررة</t></is></c>
                  <c r="L3" t="inlineStr"><is><t>كهرباء</t></is></c>
                  <c r="M3" t="b"><v>0</v></c>
                  <c r="Q3" t="n"><v>160</v></c>
                  <c r="R3" t="n"><v>0.28</v></c>
                  <c r="S3" t="inlineStr"><is><t>estimated</t></is></c>
                  <c r="T3" t="n"><v>44.8</v></c>
                  <c r="U3" t="n"><v>0.0448</v></c>
                  <c r="V3" t="inlineStr"><is><t>https://example.com/valid</t></is></c>
                </row>
                <row r="4">
                  <c r="A4" t="inlineStr"><is><t>manual</t></is></c>
                  <c r="B4" t="inlineStr"><is><t>ثلاجات</t></is></c>
                  <c r="C4" t="inlineStr"><is><t>شارب</t></is></c>
                  <c r="E4" t="inlineStr"><is><t>واط سالب</t></is></c>
                  <c r="L4" t="inlineStr"><is><t>كهرباء</t></is></c>
                  <c r="M4" t="b"><v>0</v></c>
                  <c r="Q4" t="n"><v>-50</v></c>
                  <c r="R4" t="n"><v>1</v></c>
                  <c r="S4" t="inlineStr"><is><t>manual</t></is></c>
                  <c r="V4" t="inlineStr"><is><t>https://example.com/bad-watts</t></is></c>
                </row>
                <row r="5">
                  <c r="A5" t="inlineStr"><is><t>manual</t></is></c>
                  <c r="B5" t="inlineStr"><is><t>ثلاجات</t></is></c>
                  <c r="C5" t="inlineStr"><is><t>شارب</t></is></c>
                  <c r="E5" t="inlineStr"><is><t>رابط غير صالح</t></is></c>
                  <c r="L5" t="inlineStr"><is><t>كهرباء</t></is></c>
                  <c r="M5" t="b"><v>0</v></c>
                  <c r="Q5" t="n"><v>100</v></c>
                  <c r="R5" t="n"><v>1</v></c>
                  <c r="S5" t="inlineStr"><is><t>manual</t></is></c>
                  <c r="V5" t="inlineStr"><is><t>not-a-url</t></is></c>
                </row>
                <row r="6">
                  <c r="A6" t="inlineStr"><is><t>manual</t></is></c>
                  <c r="B6" t="inlineStr"><is><t>ثلاجات</t></is></c>
                  <c r="C6" t="inlineStr"><is><t></t></is></c>
                  <c r="E6" t="inlineStr"><is><t>بدون براند</t></is></c>
                  <c r="L6" t="inlineStr"><is><t>كهرباء</t></is></c>
                  <c r="M6" t="b"><v>0</v></c>
                  <c r="Q6" t="n"><v>100</v></c>
                  <c r="R6" t="n"><v>1</v></c>
                  <c r="S6" t="inlineStr"><is><t>manual</t></is></c>
                  <c r="V6" t="inlineStr"><is><t>https://example.com/no-brand</t></is></c>
                </row>
              </sheetData>
            </worksheet>
            """;

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        var entry = archive.CreateEntry("xl/worksheets/sheet1.xml");
        using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(sheetXml);
    }
}
