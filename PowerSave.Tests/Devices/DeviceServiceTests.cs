using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.DTOs;
using PowerSave.Application.Services;
using PowerSave.Domain.Entities;
using PowerSave.Infrastructure.Persistence;
using PowerSave.Infrastructure.Persistence.Repositories;
using PowerSave.Tests.Helpers;
using Xunit;

namespace PowerSave.Tests.Devices;

public class DeviceServiceTests
{
    private readonly PowerSaveDbContext _dbContext;
    private readonly DeviceService _service;
    private readonly DeviceCategory _fridgeCategory;
    private readonly DeviceCategory _tvCategory;

    public DeviceServiceTests()
    {
        var options = new DbContextOptionsBuilder<PowerSaveDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new PowerSaveDbContext(options);
        var repository = new DeviceRepository(_dbContext);
        var unitOfWork = new UnitOfWork(_dbContext);
        var timeProvider = new TestTimeProvider { UtcNow = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc) };
        _service = new DeviceService(repository, unitOfWork, timeProvider);

        _fridgeCategory = new DeviceCategory
        {
            Id = Guid.NewGuid(),
            NameAr = "ثلاجات",
            NameEn = "Refrigerators",
            DisplayOrder = 1
        };
        _tvCategory = new DeviceCategory
        {
            Id = Guid.NewGuid(),
            NameAr = "شاشات تلفزيون",
            NameEn = "Televisions",
            DisplayOrder = 2
        };

        _dbContext.DeviceCategories.AddRange(_fridgeCategory, _tvCategory);
        _dbContext.SaveChanges();
    }

    [Fact]
    public async Task GetAllDevices_ReturnsCompleteDropdownShapeAndUsesNoTracking()
    {
        _dbContext.Devices.Add(CreateDevice(
            _fridgeCategory.Id,
            "https://example.com/d1",
            "هيتاشي",
            "HR1",
            "ثلاجة هيتاشي انفرتر - HR1",
            isInverter: true));
        await _dbContext.SaveChangesAsync();
        _dbContext.ChangeTracker.Clear();

        var result = await _service.GetAllDevicesAsync();

        Assert.True(result.IsSuccess);
        Assert.Single(result.Data!);
        Assert.Equal("ثلاجة هيتاشي انفرتر - HR1", result.Data![0].DisplayLabel);
        Assert.Equal("ثلاجات", result.Data[0].CategoryNameAr);
        Assert.Equal("Refrigerators", result.Data[0].CategoryNameEn);
        Assert.Empty(_dbContext.ChangeTracker.Entries<Device>());
    }

    [Fact]
    public async Task GetAllDevices_WhenModelNotInProductName_AppendsModelToDisplayLabel()
    {
        _dbContext.Devices.Add(CreateDevice(
            _fridgeCategory.Id,
            "https://example.com/d2",
            "شارب",
            "SJ-58C",
            "ثلاجة شارب نوفروست 450 لتر"));
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetAllDevicesAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal("ثلاجة شارب نوفروست 450 لتر - SJ-58C", result.Data![0].DisplayLabel);
    }

    [Fact]
    public async Task GetAllDevices_WithFilters_FiltersByCategoryBrandSourceIsInverterAndSearch()
    {
        _dbContext.Devices.AddRange(
            CreateDevice(_fridgeCategory.Id, "https://example.com/f1", "شارب", "SJ-1", "ثلاجة شارب انفرتر - SJ-1", isInverter: true, source: "elaraby"),
            CreateDevice(_fridgeCategory.Id, "https://example.com/f2", "تورنيدو", "RF-1", "ثلاجة تورنيدو عادية - RF-1", isInverter: false, source: "elaraby"),
            CreateDevice(_tvCategory.Id, "https://example.com/t1", "سامسونج", "UA55", "شاشة سامسونج 55 بوصة - UA55", isInverter: false, source: "raneen"));
        await _dbContext.SaveChangesAsync();

        var byCategory = await _service.GetAllDevicesAsync(new DeviceQueryDto { CategoryId = _tvCategory.Id });
        Assert.Single(byCategory.Data!);
        Assert.Equal("سامسونج", byCategory.Data![0].Brand);

        var byInverterAndBrand = await _service.GetAllDevicesAsync(new DeviceQueryDto { Brand = "شارب", IsInverter = true });
        Assert.Single(byInverterAndBrand.Data!);
        Assert.Equal("SJ-1", byInverterAndBrand.Data![0].Model);

        var bySearch = await _service.GetAllDevicesAsync(new DeviceQueryDto { Search = "UA55" });
        Assert.Single(bySearch.Data!);
        Assert.Equal("Televisions", bySearch.Data![0].CategoryNameEn);

        var bySource = await _service.GetAllDevicesAsync(new DeviceQueryDto { Source = "raneen" });
        Assert.Single(bySource.Data!);
    }

    [Fact]
    public async Task GetDeviceById_WhenMissingOrEmpty_ReturnsExpectedError()
    {
        var missing = await _service.GetDeviceByIdAsync(Guid.NewGuid());
        Assert.False(missing.IsSuccess);
        Assert.Equal(404, missing.StatusCode);
        Assert.Equal(AuthErrorCode.DeviceNotFound, missing.ErrorCode);

        var empty = await _service.GetDeviceByIdAsync(Guid.Empty);
        Assert.False(empty.IsSuccess);
        Assert.Equal(400, empty.StatusCode);
        Assert.Equal(AuthErrorCode.InvalidDeviceData, empty.ErrorCode);
    }

    [Fact]
    public async Task CreateDevice_WhenProductUrlExistsCaseInsensitive_ReturnsConflict()
    {
        _dbContext.Devices.Add(CreateDevice(_fridgeCategory.Id, "https://example.com/dup", "فريش", "M1", "ثلاجة فريش - M1"));
        await _dbContext.SaveChangesAsync();

        var result = await _service.CreateDeviceAsync(new CreateDeviceRequestDto
        {
            CategoryId = _fridgeCategory.Id,
            Brand = "فريش",
            ProductName = "جهاز آخر",
            ProductUrl = "HTTPS://example.com/dup",
            RatedWatts = 100,
            DutyCycle = 1
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.StatusCode);
        Assert.Equal(AuthErrorCode.DuplicateDevice, result.ErrorCode);
    }

    [Fact]
    public async Task CreateDevice_WhenCategoryMissing_ReturnsNotFound()
    {
        var result = await _service.CreateDeviceAsync(new CreateDeviceRequestDto
        {
            CategoryId = Guid.NewGuid(),
            Brand = "فريش",
            ProductName = "جهاز",
            ProductUrl = "https://example.com/missing-cat",
            RatedWatts = 150,
            DutyCycle = 1
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.StatusCode);
        Assert.Equal(AuthErrorCode.DeviceCategoryNotFound, result.ErrorCode);
    }

    [Theory]
    [InlineData("", "جهاز", "https://example.com/1", 100, 1)]
    [InlineData("فريش", "", "https://example.com/2", 100, 1)]
    [InlineData("فريش", "جهاز", "not-a-valid-url", 100, 1)]
    [InlineData("فريش", "جهاز", "ftp://example.com/3", 100, 1)]
    [InlineData("فريش", "جهاز", "https://example.com/4", 0, 1)]
    [InlineData("فريش", "جهاز", "https://example.com/5", -50, 1)]
    [InlineData("فريش", "جهاز", "https://example.com/6", double.NaN, 1)]
    [InlineData("فريش", "جهاز", "https://example.com/7", 100, 0)]
    [InlineData("فريش", "جهاز", "https://example.com/8", 100, 1.5)]
    public async Task CreateDevice_WithInvalidInputs_ReturnsBadRequest(
        string brand,
        string productName,
        string productUrl,
        double ratedWatts,
        double dutyCycle)
    {
        var result = await _service.CreateDeviceAsync(new CreateDeviceRequestDto
        {
            CategoryId = _fridgeCategory.Id,
            Brand = brand,
            ProductName = productName,
            ProductUrl = productUrl,
            RatedWatts = ratedWatts,
            DutyCycle = dutyCycle
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.StatusCode);
        Assert.Equal(AuthErrorCode.InvalidDeviceData, result.ErrorCode);
    }

    [Fact]
    public async Task CreateDevice_WithMismatchedCapacityAndUnit_ReturnsBadRequest()
    {
        var result = await _service.CreateDeviceAsync(new CreateDeviceRequestDto
        {
            CategoryId = _fridgeCategory.Id,
            Brand = "فريش",
            ProductName = "ثلاجة فريش",
            ProductUrl = "https://example.com/cap-mismatch",
            CapacityValue = 350,
            CapacityUnit = null,
            RatedWatts = 150,
            DutyCycle = 0.5
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.StatusCode);
        Assert.Equal(AuthErrorCode.InvalidDeviceData, result.ErrorCode);
    }

    [Fact]
    public async Task CreateUpdateDelete_WorksEndToEndAndSanitizesInvisibleCharacters()
    {
        var created = await _service.CreateDeviceAsync(new CreateDeviceRequestDto
        {
            CategoryId = _fridgeCategory.Id,
            Brand = "شارب",
            Model = "\u200ESJ-1",
            ProductName = "ثلاجة شارب",
            ProductUrl = "https://example.com/sharp",
            RatedWatts = 200,
            DutyCycle = 0.3
        });

        Assert.True(created.IsSuccess);
        Assert.Equal(201, created.StatusCode);
        Assert.Equal("SJ-1", created.Data!.Model);
        Assert.Equal(60, created.Data.EffectiveWatts, 3);
        Assert.Equal(0.06, created.Data.KwhPerHour, 4);

        var updated = await _service.UpdateDeviceAsync(created.Data.Id, new UpdateDeviceRequestDto
        {
            CategoryId = _fridgeCategory.Id,
            Source = "manual",
            Brand = "شارب",
            Model = "SJ-2",
            ProductName = "ثلاجة شارب محدثة",
            ProductUrl = "https://example.com/sharp",
            PowerSource = "كهرباء",
            WattsSource = "manual",
            RatedWatts = 220,
            DutyCycle = 1
        });

        Assert.True(updated.IsSuccess);
        Assert.Equal("SJ-2", updated.Data!.Model);
        Assert.Equal(220, updated.Data.EffectiveWatts, 3);

        var deleted = await _service.DeleteDeviceAsync(created.Data.Id);
        Assert.True(deleted.IsSuccess);
        Assert.Equal(0, _dbContext.Devices.Count());
    }

    [Fact]
    public async Task GetCategories_ReturnsOrderedCategoriesWithDeviceCounts()
    {
        _dbContext.Devices.Add(CreateDevice(_fridgeCategory.Id, "https://example.com/c1", "هيتاشي", "H1", "ثلاجة H1"));
        await _dbContext.SaveChangesAsync();

        var result = await _service.GetCategoriesAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Data!.Count);
        Assert.Equal("ثلاجات", result.Data[0].NameAr);
        Assert.Equal(1, result.Data[0].DeviceCount);
        Assert.Equal("شاشات تلفزيون", result.Data[1].NameAr);
        Assert.Equal(0, result.Data[1].DeviceCount);
    }

    private static Device CreateDevice(
        Guid categoryId,
        string url,
        string brand,
        string model,
        string productName,
        bool isInverter = false,
        string source = "elaraby")
    {
        return new Device
        {
            Id = Guid.NewGuid(),
            CategoryId = categoryId,
            Source = source,
            Brand = brand,
            Model = model,
            ProductName = productName,
            ProductNameOriginal = productName,
            PowerSource = "كهرباء",
            IsInverter = isInverter,
            WattsSource = "scraped",
            RatedWatts = 100,
            DutyCycle = 1,
            EffectiveWatts = 100,
            KwhPerHour = 0.1,
            ProductUrl = url,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
    }
}
