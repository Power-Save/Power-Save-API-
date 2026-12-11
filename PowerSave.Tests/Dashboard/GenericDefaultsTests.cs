using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Interfaces;
using PowerSave.Application.Services;
using PowerSave.Domain.Entities;
using PowerSave.Domain.Enums;
using PowerSave.Infrastructure.Persistence;
using PowerSave.Tests.Helpers;
using Xunit;

namespace PowerSave.Tests.Dashboard;

public class GenericDefaultsTests
{
    private sealed class NoOpQueue : ICalculationJobQueue
    {
        public ValueTask EnqueueAsync(Guid jobId, System.Threading.CancellationToken cancellationToken = default)
            => ValueTask.CompletedTask;

        public async System.Collections.Generic.IAsyncEnumerable<Guid> DequeueAllAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] System.Threading.CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    [Fact]
    public async Task SeedPersonalizationCatalogAsync_LoadsAllGenericDefaultsIdempotently()
    {
        var (dbContext, _) = TestAuthDbContextFactory.Create($"GenericSeed_{Guid.NewGuid()}");

        await DbInitializer.SeedPersonalizationCatalogAsync(dbContext);
        var firstCount = await dbContext.ApplianceCatalogs.CountAsync();

        await DbInitializer.SeedPersonalizationCatalogAsync(dbContext);
        var secondCount = await dbContext.ApplianceCatalogs.CountAsync();

        Assert.Equal(firstCount, secondCount);
        Assert.True(firstCount >= 44, $"Expected at least 44 catalog entries, found {firstCount}");

        var fridge = await dbContext.ApplianceCatalogs.FirstOrDefaultAsync(c => c.GenericId == "GEN_FRIDGE_STD");
        Assert.NotNull(fridge);
        Assert.Equal("D001", fridge!.DeviceCode);
        Assert.Equal(160.0, fridge.DefaultWattage);
        Assert.Equal(0.36, fridge.DutyCycle);
        Assert.Equal(1, fridge.ParetoTier);

        var kettle = await dbContext.ApplianceCatalogs.FirstOrDefaultAsync(c => c.GenericId == "GEN_KETTLE_STD");
        Assert.NotNull(kettle);
        Assert.Equal(2, kettle!.ParetoTier);
        Assert.Equal(17.6, kettle.MonthlyKwhMedium);
    }

    [Fact]
    public async Task DashboardCalculation_AppliesDutyCycleAndTierAllowances()
    {
        var (dbContext, _) = TestAuthDbContextFactory.Create($"GenericCalc_{Guid.NewGuid()}");
        var timeProvider = new TestTimeProvider { UtcNow = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc) };
        var tierService = new TierCalculationService();
        var calcService = new DashboardCalculationService(dbContext, tierService, timeProvider, new NoOpQueue());

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "GenericOwner",
            PhoneNumber = "01099887766",
            PhoneNumberConfirmed = true,
            IsActive = true,
            Role = AccountRole.MainUser,
            CreatedAtUtc = timeProvider.UtcNow
        };
        dbContext.Users.Add(user);
        dbContext.MeterSetups.Add(new MeterSetup
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            MeterType = MeterType.Card,
            BillPaymentDay = 1,
            ConsumptionStartDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            CreatedAtUtc = timeProvider.UtcNow,
            LastUpdatedAtUtc = timeProvider.UtcNow
        });

        dbContext.UserAppliances.AddRange(
            new UserAppliance
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                CustomName = "Fridge",
                Wattage = 160,
                DutyCycle = 0.36,
                ParetoTier = 1,
                DailyOperatingHours = 24,
                IsOn = true,
                SequenceNumber = 1,
                CreatedAtUtc = timeProvider.UtcNow,
                LastUpdatedAtUtc = timeProvider.UtcNow
            },
            new UserAppliance
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                CustomName = "Kettle",
                Wattage = 2200,
                DutyCycle = 1.0,
                ParetoTier = 2,
                MonthlyKwhAllowance = 17.6,
                DailyOperatingHours = 0.5,
                IsOn = true,
                SequenceNumber = 2,
                CreatedAtUtc = timeProvider.UtcNow,
                LastUpdatedAtUtc = timeProvider.UtcNow
            });

        await dbContext.SaveChangesAsync();

        var snapshot = await calcService.RecalculateCurrentCycleAsync(user.Id);
        Assert.NotNull(snapshot);

        // 160 * 0.36 * 24 / 1000 = 1.3824 kWh/day; 17.6 / 30.4167 = 0.5786 kWh/day; total = 1.9610 kWh/day
        Assert.InRange(snapshot!.DailyAverageKwh, 1.95m, 1.97m);
    }
}
