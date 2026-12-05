using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Common.Interfaces;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;
using PowerSave.Application.Services;
using PowerSave.Domain.Enums;
using PowerSave.Infrastructure.Persistence;
using PowerSave.Tests.Helpers;
using Xunit;

namespace PowerSave.Tests.Personalization;

public class PersonalizationValidationTests
{
    private readonly PowerSaveDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TestTimeProvider _timeProvider;
    private readonly IOperatingHoursCalculator _hoursCalculator;

    public PersonalizationValidationTests()
    {
        var options = new DbContextOptionsBuilder<PowerSaveDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new PowerSaveDbContext(options);
        _unitOfWork = new UnitOfWork(_dbContext);
        _timeProvider = new TestTimeProvider { UtcNow = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc) };
        _hoursCalculator = new OperatingHoursCalculator();
    }

    [Fact]
    public async Task ApplianceService_AddCustom_ExceedingMaxLengths_Returns400Failure()
    {
        var service = new ApplianceService(_unitOfWork, _hoursCalculator, _timeProvider);
        var userId = Guid.NewGuid();

        var longNameResult = await service.AddCustomApplianceAsync(userId, new ApplianceSelectionItemDto
        {
            CustomName = new string('A', 201),
            CustomWattage = 250
        });
        Assert.False(longNameResult.IsSuccess);
        Assert.Equal(400, longNameResult.StatusCode);

        var longRoomResult = await service.AddCustomApplianceAsync(userId, new ApplianceSelectionItemDto
        {
            CustomName = "جهاز اختبار",
            RoomLocation = new string('R', 151),
            CustomWattage = 250
        });
        Assert.False(longRoomResult.IsSuccess);
        Assert.Equal(400, longRoomResult.StatusCode);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(100_001)]
    public async Task ApplianceService_AddCustom_NonFiniteOrExcessiveWattage_Returns400Failure(double wattage)
    {
        var service = new ApplianceService(_unitOfWork, _hoursCalculator, _timeProvider);

        var result = await service.AddCustomApplianceAsync(Guid.NewGuid(), new ApplianceSelectionItemDto
        {
            CustomName = "تكييف",
            CustomWattage = wattage
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.StatusCode);
        Assert.Equal(AuthErrorCode.InvalidWattage, result.ErrorCode);
    }

    [Fact]
    public async Task HouseholdService_SaveHousehold_InvalidEnumValue_Returns400Failure()
    {
        var service = new HouseholdProfileService(_unitOfWork, _timeProvider);

        var result = await service.SaveHouseholdProfileAsync(Guid.NewGuid(), new HouseholdProfileDto
        {
            HouseholdSize = (HouseholdSize)999
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.StatusCode);
        Assert.Equal(AuthErrorCode.InvalidHouseholdSize, result.ErrorCode);
    }

    [Fact]
    public async Task HouseholdService_SaveLifestyle_ExceedingMaxLength_Returns400Failure()
    {
        var service = new HouseholdProfileService(_unitOfWork, _timeProvider);
        var userId = Guid.NewGuid();

        var longRoutineResult = await service.SaveLifestyleProfileAsync(userId, new LifestyleProfileDto
        {
            DailyRoutine = new string('X', 201)
        });
        Assert.False(longRoutineResult.IsSuccess);
        Assert.Equal(400, longRoutineResult.StatusCode);
        Assert.Equal(AuthErrorCode.InvalidLifestyleData, longRoutineResult.ErrorCode);

        var longSlotsResult = await service.SaveLifestyleProfileAsync(userId, new LifestyleProfileDto
        {
            HomeTimeSlots = Enumerable.Range(1, 15).Select(i => $"SlotWithLongName_{i}").ToList()
        });
        Assert.False(longSlotsResult.IsSuccess);
        Assert.Equal(400, longSlotsResult.StatusCode);
    }

    [Fact]
    public async Task MeterSetupAndSkipStage_InvalidEnums_Return400Failure()
    {
        var meterService = new MeterSetupService(_unitOfWork, _timeProvider);
        var meterResult = await meterService.SaveMeterSetupAsync(Guid.NewGuid(), new MeterSetupDto
        {
            MeterType = (MeterType)999,
            BillPaymentDay = 1,
            ConsumptionStartDate = _timeProvider.UtcNow.Date
        });
        Assert.False(meterResult.IsSuccess);
        Assert.Equal(400, meterResult.StatusCode);

        var personalizationService = new PersonalizationService(_unitOfWork, _timeProvider);
        var skipResult = await personalizationService.SkipStageAsync(Guid.NewGuid(), (PersonalizationStage)999);
        Assert.False(skipResult.IsSuccess);
        Assert.Equal(400, skipResult.StatusCode);
    }

    [Fact]
    public async Task ApplianceModelService_SearchExceedingMaxLengthAndInvalidWattage_Return400Failure()
    {
        var modelService = new ApplianceModelService(_unitOfWork, _timeProvider);

        var searchResult = await modelService.SearchModelsAsync(new string('q', 101));
        Assert.False(searchResult.IsSuccess);
        Assert.Equal(400, searchResult.StatusCode);

        var saveResult = await modelService.SaveModelSelectionsAsync(Guid.NewGuid(), new SaveApplianceModelsRequestDto
        {
            ModelSelections = new List<ApplianceModelSelectionItemDto>
            {
                new() { UserApplianceId = Guid.NewGuid(), CustomWattage = double.NaN }
            }
        });
        Assert.False(saveResult.IsSuccess);
        Assert.Equal(400, saveResult.StatusCode);
        Assert.Equal(AuthErrorCode.InvalidWattage, saveResult.ErrorCode);
    }
}
