using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;
using PowerSave.Application.Services;
using PowerSave.Domain.Entities;
using PowerSave.Domain.Enums;
using PowerSave.Infrastructure.Persistence;
using PowerSave.Tests.Helpers;
using Xunit;

namespace PowerSave.Tests.Dashboard;

public class DeviceQuestionsTests
{
    private sealed class NoOpQueue : ICalculationJobQueue
    {
        public ValueTask EnqueueAsync(Guid jobId, System.Threading.CancellationToken cancellationToken = default)
            => ValueTask.CompletedTask;

        public async IAsyncEnumerable<Guid> DequeueAllAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] System.Threading.CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    [Fact]
    public async Task Seeder_ExcludesDryerAndLamps_IncludesHeaterAndPc()
    {
        var (dbContext, _) = TestAuthDbContextFactory.Create($"QuestionsSeed_{Guid.NewGuid()}");

        await DbInitializer.SeedPersonalizationCatalogAsync(dbContext);
        await DbInitializer.SeedPersonalizationCatalogAsync(dbContext); // idempotent check

        var codes = await dbContext.DeviceQuestions
            .Select(q => q.DeviceCode)
            .Distinct()
            .ToListAsync();

        Assert.DoesNotContain("D012", codes);
        Assert.DoesNotContain("D009", codes);
        Assert.DoesNotContain("D010", codes);
        Assert.Contains("D047", codes);
        Assert.Contains("D036", codes);

        var d006 = await dbContext.DeviceQuestions
            .Where(q => q.DeviceCode == "D006")
            .OrderBy(q => q.DisplayOrder)
            .ToListAsync();

        Assert.Equal(4, d006.Count);
        Assert.Equal("Q3", d006[3].DependsOnQuestionKey);
        Assert.Equal("true", d006[3].DependsOnValue);
    }

    [Fact]
    public async Task SaveUnitAnswers_AppliesTemporaryKwhRulesAndUpdatesDashboard()
    {
        var (dbContext, _) = TestAuthDbContextFactory.Create($"QuestionsCalc_{Guid.NewGuid()}");
        await DbInitializer.SeedPersonalizationCatalogAsync(dbContext);

        var timeProvider = new TestTimeProvider { UtcNow = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc) };
        var tierService = new TierCalculationService();
        var calcService = new DashboardCalculationService(dbContext, tierService, timeProvider, new NoOpQueue());
        var questionService = new DeviceQuestionService(dbContext, timeProvider, calcService);

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "QuestionOwner",
            PhoneNumber = "01055443322",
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

        var heaterCatalog = await dbContext.ApplianceCatalogs.FirstAsync(c => c.DeviceCode == "D047");
        var unit = new UserAppliance
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            ApplianceCatalogId = heaterCatalog.Id,
            Wattage = heaterCatalog.DefaultWattage,
            DutyCycle = heaterCatalog.DutyCycle,
            ParetoTier = heaterCatalog.ParetoTier,
            DailyOperatingHours = 4,
            IsOn = true,
            SequenceNumber = 1,
            CreatedAtUtc = timeProvider.UtcNow,
            LastUpdatedAtUtc = timeProvider.UtcNow
        };
        dbContext.UserAppliances.Add(unit);
        await dbContext.SaveChangesAsync();

        // 2000W * 0.6 duty * (5h * 7d / 7) / 1000 = 6.0 kWh/day
        var saveResult = await questionService.SaveUnitAnswersAsync(
            user.Id,
            unit.Id,
            new SaveUnitAnswersRequestDto
            {
                Answers =
                [
                    new UnitAnswerItemDto { QuestionKey = "Q1", AnswerValue = "5" },
                    new UnitAnswerItemDto { QuestionKey = "Q2", AnswerValue = "7" }
                ]
            });

        Assert.True(saveResult.IsSuccess);
        Assert.Equal(6.0, saveResult.Data!.EstimatedDailyKwh, 3);
        Assert.Equal(5.0, saveResult.Data.RecordedOperatingHours);

        var snapshot = await dbContext.DashboardSnapshots.FirstOrDefaultAsync(s => s.UserId == user.Id);
        Assert.NotNull(snapshot);
        Assert.Equal(6.0m, snapshot!.DailyAverageKwh);

        // Updating RecordedOperatingHours directly via UnitManagementService must clear stale QuestionAdjustedDailyKwh
        var unitMgmt = new ApplianceUnitManagementService(dbContext, timeProvider, calcService);
        var updateResult = await unitMgmt.UpdateUnitAsync(
            user.Id,
            AccountRole.MainUser,
            unit.Id,
            new UpdateApplianceUnitRequestDto { RecordedOperatingHours = 2.0 });

        Assert.True(updateResult.IsSuccess);
        var updatedSnapshot = await dbContext.DashboardSnapshots.FirstAsync(s => s.UserId == user.Id);
        // 2000W * 0.6 duty * 2h / 1000 = 2.4 kWh/day
        Assert.Equal(2.4m, updatedSnapshot.DailyAverageKwh);
    }
}
