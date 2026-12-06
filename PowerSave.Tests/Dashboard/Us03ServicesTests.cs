using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;
using PowerSave.Application.Services;
using PowerSave.Application.Validation;
using PowerSave.Domain.Entities;
using PowerSave.Domain.Enums;
using PowerSave.Infrastructure.BackgroundServices;
using PowerSave.Infrastructure.Persistence;
using PowerSave.Tests.Helpers;
using Xunit;

namespace PowerSave.Tests.Dashboard;

public class Us03ServicesTests
{
    private sealed class RecordingQueue : ICalculationJobQueue
    {
        public List<Guid> EnqueuedJobIds { get; } = new();

        public ValueTask EnqueueAsync(Guid jobId, CancellationToken cancellationToken = default)
        {
            EnqueuedJobIds.Add(jobId);
            return ValueTask.CompletedTask;
        }

        public async IAsyncEnumerable<Guid> DequeueAllAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    [Fact]
    public async Task BackgroundCalculation_ProcessesJobStagesAndQueryServiceLoadsPrecomputedSnapshot()
    {
        var dbName = $"Dash_{Guid.NewGuid()}";
        var (dbContext, userManager) = TestAuthDbContextFactory.Create(dbName);
        var timeProvider = new TestTimeProvider { UtcNow = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc) };
        var tierService = new TierCalculationService();
        var queue = new RecordingQueue();
        var calcService = new DashboardCalculationService(dbContext, tierService, timeProvider, queue);
        var queryService = new DashboardQueryService(dbContext, tierService, calcService, timeProvider);
        var unitOfWork = new UnitOfWork(dbContext);
        var meterService = new MeterSetupService(unitOfWork, timeProvider, calcService);

        var mainUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "MainHouseOwner",
            PhoneNumber = "01012345678",
            PhoneNumberConfirmed = true,
            IsActive = true,
            Role = AccountRole.MainUser,
            CreatedAtUtc = timeProvider.UtcNow,
            SecurityStamp = Guid.NewGuid().ToString()
        };
        await userManager.CreateAsync(mainUser, "StrongPass1");

        var catalogId = Guid.NewGuid();
        dbContext.ApplianceCatalogs.Add(new ApplianceCatalog
        {
            Id = catalogId,
            CategoryId = Guid.NewGuid(),
            NameAr = "تكييف",
            NameEn = "AC",
            DefaultWattage = 1500,
            DefaultDailyHours = 8
        });

        dbContext.UserAppliances.Add(new UserAppliance
        {
            Id = Guid.NewGuid(),
            UserId = mainUser.Id,
            ApplianceCatalogId = catalogId,
            Wattage = 1500,
            DailyOperatingHours = 4, // 6 kWh/day -> 186 kWh over 31 days in Dec
            IsOn = true,
            SequenceNumber = 1,
            CreatedAtUtc = timeProvider.UtcNow,
            LastUpdatedAtUtc = timeProvider.UtcNow
        });
        await dbContext.SaveChangesAsync();

        var saveMeterResult = await meterService.SaveMeterSetupAsync(mainUser.Id, new MeterSetupDto
        {
            MeterType = MeterType.Card,
            BillPaymentDay = 1,
            ConsumptionStartDate = new DateTime(2026, 12, 1),
            MonthlyCardBudget = 300m
        });
        Assert.True(saveMeterResult.IsSuccess);
        Assert.Single(queue.EnqueuedJobIds);

        var jobId = queue.EnqueuedJobIds[0];
        await calcService.ProcessJobAsync(jobId);

        var statusResult = await calcService.GetCalculationStatusAsync(mainUser.Id);
        Assert.True(statusResult.IsSuccess);
        Assert.Equal(CalculationJobStatus.Completed, statusResult.Data!.Status);
        Assert.Equal(100, statusResult.Data.ProgressPercentage);
        Assert.True(statusResult.Data.IsReady);

        var dashResult = await queryService.GetDashboardAsync(mainUser.Id, mainUser.Id, null, null);
        Assert.True(dashResult.IsSuccess);
        Assert.True(dashResult.Data!.IsFromPrecomputedSnapshot);
        Assert.Equal(AuthMessages.DashboardEstimateDisclaimer, dashResult.Data.EstimateNote);
        Assert.Equal(186.00m, dashResult.Data.Summary.ExpectedConsumptionKwh);
        Assert.Equal(197.16m, dashResult.Data.Summary.ExpectedBillEgp); // Tier 3: 186 * 1.06
        Assert.NotNull(dashResult.Data.PrepaidMeterDetails);
        Assert.Single(dashResult.Data.TopAppliances);
    }

    [Fact]
    public async Task FamilyMemberService_AndSettings_EnforceRolesAndIndependentPreferences()
    {
        var dbName = $"Fam_{Guid.NewGuid()}";
        var (dbContext, userManager) = TestAuthDbContextFactory.Create(dbName);
        var timeProvider = new TestTimeProvider();
        var usernameValidator = new UsernameValidator();
        var passwordValidator = new PasswordPolicyValidator();

        var mainUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "MainParent",
            PhoneNumber = "01055556666",
            PhoneNumberConfirmed = true,
            IsActive = true,
            Role = AccountRole.MainUser,
            Theme = AppTheme.Light,
            NotificationsEnabled = true,
            CreatedAtUtc = timeProvider.UtcNow,
            SecurityStamp = Guid.NewGuid().ToString()
        };
        await userManager.CreateAsync(mainUser, "ParentPass1");

        var familyService = new FamilyMemberService(userManager, dbContext, usernameValidator, passwordValidator, timeProvider);
        var settingsService = new SettingsService(dbContext);

        // Create member
        var createRes = await familyService.CreateFamilyMemberAsync(mainUser.Id, new CreateFamilyMemberRequestDto
        {
            Username = "ChildMember1",
            Password = "ChildPassword1",
            FullName = "Ahmed"
        });
        Assert.True(createRes.IsSuccess);
        Assert.Equal(201, createRes.StatusCode);
        var memberId = createRes.Data!.Id;

        // Duplicate username check returns exact Arabic message
        var dupRes = await familyService.CreateFamilyMemberAsync(mainUser.Id, new CreateFamilyMemberRequestDto
        {
            Username = "childmember1",
            Password = "ChildPassword1"
        });
        Assert.False(dupRes.IsSuccess);
        Assert.Equal(409, dupRes.StatusCode);
        Assert.Equal("اسم المستخدم ده مستخدم قبل كده، اختار اسم تاني.", dupRes.Message);

        // Member cannot access family management
        var forbiddenRes = await familyService.GetFamilyMembersAsync(memberId);
        Assert.False(forbiddenRes.IsSuccess);
        Assert.Equal(403, forbiddenRes.StatusCode);
        Assert.Equal("الشاشة دي للمستخدم الأساسي بس.", forbiddenRes.Message);

        // Member toggles Dark mode and Notifications OFF independently
        await settingsService.UpdateThemeAsync(memberId, new UpdateThemeRequestDto { Theme = AppTheme.Dark });
        await settingsService.UpdateNotificationsAsync(memberId, new UpdateNotificationsRequestDto { NotificationsEnabled = false });

        var mainSettings = await settingsService.GetSettingsAsync(mainUser.Id);
        var memberSettings = await settingsService.GetSettingsAsync(memberId);
        Assert.Equal(AppTheme.Light, mainSettings.Data!.Theme);
        Assert.True(mainSettings.Data.NotificationsEnabled);
        Assert.Equal(AppTheme.Dark, memberSettings.Data!.Theme);
        Assert.False(memberSettings.Data.NotificationsEnabled);

        // Reset member password
        var oldStamp = (await userManager.FindByIdAsync(memberId.ToString()))!.SecurityStamp;
        var resetRes = await familyService.ResetPasswordAsync(mainUser.Id, memberId, new ResetFamilyMemberPasswordRequestDto
        {
            NewPassword = "NewChildPass2"
        });
        Assert.True(resetRes.IsSuccess);
        var updatedMember = await userManager.FindByIdAsync(memberId.ToString());
        Assert.NotEqual(oldStamp, updatedMember!.SecurityStamp);
        Assert.True(await userManager.CheckPasswordAsync(updatedMember, "NewChildPass2"));

        // Delete member
        var deleteRes = await familyService.DeleteFamilyMemberAsync(mainUser.Id, memberId);
        Assert.True(deleteRes.IsSuccess);
        Assert.Null(await userManager.FindByIdAsync(memberId.ToString()));
    }

    [Fact]
    public async Task ApplianceUnitManagement_EnforcesShares_RoleLocks_DeleteCleanup_AndSyncRecalc()
    {
        var dbName = $"Units_{Guid.NewGuid()}";
        var (dbContext, userManager) = TestAuthDbContextFactory.Create(dbName);
        var timeProvider = new TestTimeProvider { UtcNow = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc) };
        var tierService = new TierCalculationService();
        var calcService = new DashboardCalculationService(dbContext, tierService, timeProvider);
        var unitService = new ApplianceUnitManagementService(dbContext, timeProvider, calcService);

        var mainUserId = Guid.NewGuid();
        await userManager.CreateAsync(new ApplicationUser
        {
            Id = mainUserId,
            UserName = "UnitOwner",
            PhoneNumber = "01022223333",
            PhoneNumberConfirmed = true,
            IsActive = true,
            Role = AccountRole.MainUser,
            CreatedAtUtc = timeProvider.UtcNow,
            SecurityStamp = Guid.NewGuid().ToString()
        }, "OwnerPass1");

        var catalogId = Guid.NewGuid();
        var modelId = Guid.NewGuid();
        dbContext.ApplianceCatalogs.Add(new ApplianceCatalog
        {
            Id = catalogId,
            CategoryId = Guid.NewGuid(),
            NameAr = "تكييف",
            NameEn = "AC",
            IsModelSensitive = true,
            DefaultWattage = 1500,
            DefaultDailyHours = 8
        });
        dbContext.ApplianceModels.Add(new ApplianceModel
        {
            Id = modelId,
            ApplianceCatalogId = catalogId,
            Brand = "Sharp",
            ModelNameOrNumber = "Inverter 1.5",
            Wattage = 1000
        });

        var ac1 = new UserAppliance
        {
            Id = Guid.NewGuid(),
            UserId = mainUserId,
            ApplianceCatalogId = catalogId,
            Wattage = 1500,
            DailyOperatingHours = 6,
            RecordedOperatingHours = null,
            IsOn = true,
            SequenceNumber = 1,
            CreatedAtUtc = timeProvider.UtcNow,
            LastUpdatedAtUtc = timeProvider.UtcNow
        };
        var ac2 = new UserAppliance
        {
            Id = Guid.NewGuid(),
            UserId = mainUserId,
            ApplianceCatalogId = catalogId,
            Wattage = 1500,
            DailyOperatingHours = 6,
            RecordedOperatingHours = null,
            IsOn = true,
            SequenceNumber = 2,
            CreatedAtUtc = timeProvider.UtcNow,
            LastUpdatedAtUtc = timeProvider.UtcNow
        };
        dbContext.UserAppliances.AddRange(ac1, ac2);
        await dbContext.SaveChangesAsync();

        // AC-5.1: null share until hours are recorded
        var summaryBefore = await unitService.GetAppliancesSummaryAsync(mainUserId, AccountRole.MainUser);
        Assert.Equal(2, summaryBefore.Data!.TotalRegisteredAppliancesCount);
        Assert.Null(summaryBefore.Data.ApplianceTypes[0].ConsumptionSharePercentage);

        // AC-5.2: "Not registered" and IsUsageDataIncomplete = true
        var unitsBefore = await unitService.GetUnitsByTypeAsync(mainUserId, AccountRole.FamilyMember, catalogId.ToString());
        Assert.Equal("Not registered", unitsBefore.Data!.Units[0].ModelName);
        Assert.True(unitsBefore.Data.Units[0].IsUsageDataIncomplete);
        Assert.Null(unitsBefore.Data.Units[0].ConsumptionSharePercentage);

        // AC-4.5: FamilyMember cannot change ModelId
        var forbiddenModel = await unitService.UpdateUnitAsync(mainUserId, AccountRole.FamilyMember, ac1.Id, new UpdateApplianceUnitRequestDto
        {
            ModelId = modelId,
            IsOn = true
        });
        Assert.False(forbiddenModel.IsSuccess);
        Assert.Equal(403, forbiddenModel.StatusCode);
        Assert.Equal("التعديل ده للمستخدم الأساسي بس.", forbiddenModel.Message);

        // FamilyMember CAN update hours and toggle IsOn -> triggers AC-2.6 sync recalc
        var memberEdit = await unitService.UpdateUnitAsync(mainUserId, AccountRole.FamilyMember, ac1.Id, new UpdateApplianceUnitRequestDto
        {
            RecordedOperatingHours = 5.0,
            IsOn = true
        });
        Assert.True(memberEdit.IsSuccess);
        Assert.False(memberEdit.Data!.IsUsageDataIncomplete);

        var snapshotAfterEdit = await dbContext.DashboardSnapshots.FirstOrDefaultAsync(s => s.UserId == mainUserId);
        Assert.NotNull(snapshotAfterEdit);

        // MainUser selects model
        var mainEditModel = await unitService.UpdateUnitAsync(mainUserId, AccountRole.MainUser, ac1.Id, new UpdateApplianceUnitRequestDto
        {
            ModelId = modelId
        });
        Assert.True(mainEditModel.IsSuccess);
        Assert.Equal("Sharp Inverter 1.5", mainEditModel.Data!.ModelName);
        Assert.Equal(1000, mainEditModel.Data.Wattage);

        // AC-5.4: FamilyMember cannot delete unit; MainUser deletes ac1 -> gets next unit ac2; deleting ac2 removes type
        var forbiddenDelete = await unitService.DeleteUnitAsync(mainUserId, AccountRole.FamilyMember, ac1.Id);
        Assert.Equal(403, forbiddenDelete.StatusCode);

        var deleteFirst = await unitService.DeleteUnitAsync(mainUserId, AccountRole.MainUser, ac1.Id);
        Assert.True(deleteFirst.IsSuccess);
        Assert.Equal(ac2.Id, deleteFirst.Data!.NextUnitId);
        Assert.False(deleteFirst.Data.TypeRemoved);

        var deleteLast = await unitService.DeleteUnitAsync(mainUserId, AccountRole.MainUser, ac2.Id);
        Assert.True(deleteLast.IsSuccess);
        Assert.Null(deleteLast.Data!.NextUnitId);
        Assert.True(deleteLast.Data.TypeRemoved);
    }

    [Fact]
    public async Task CalculationRetry_AndPreviousMonthComparison_WorksCleanly()
    {
        var dbName = $"RetryCmp_{Guid.NewGuid()}";
        var (dbContext, userManager) = TestAuthDbContextFactory.Create(dbName);
        var timeProvider = new TestTimeProvider { UtcNow = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc) };
        var tierService = new TierCalculationService();
        var queue = new RecordingQueue();
        var calcService = new DashboardCalculationService(dbContext, tierService, timeProvider, queue);
        var queryService = new DashboardQueryService(dbContext, tierService, calcService, timeProvider);

        var userId = Guid.NewGuid();
        await userManager.CreateAsync(new ApplicationUser
        {
            Id = userId,
            UserName = "CmpOwner",
            PhoneNumber = "01077778888",
            PhoneNumberConfirmed = true,
            IsActive = true,
            Role = AccountRole.MainUser,
            CreatedAtUtc = timeProvider.UtcNow,
            SecurityStamp = Guid.NewGuid().ToString()
        }, "CmpPass123!");

        dbContext.DashboardCalculationJobs.Add(new DashboardCalculationJob
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Status = CalculationJobStatus.Failed,
            CurrentStep = nameof(CalculationJobStatus.Failed),
            ProgressPercentage = 25,
            ErrorMessage = AuthMessages.GetArabicMessage(AuthErrorCode.CalculationFailed),
            AttemptCount = 1,
            CreatedAtUtc = timeProvider.UtcNow.AddMinutes(-1),
            LastUpdatedAtUtc = timeProvider.UtcNow.AddMinutes(-1)
        });

        dbContext.DashboardSnapshots.Add(new DashboardSnapshot
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Year = 2026,
            Month = 11,
            CycleStartDate = new DateTime(2026, 11, 1),
            CycleEndDate = new DateTime(2026, 11, 30),
            MeterType = MeterType.Regular,
            BillPaymentDay = 1,
            ExpectedConsumptionKwh = 200m,
            ExpectedBillEgp = 212m,
            CurrentTierNumber = 3,
            CurrentTierPricePerKwh = 1.06m,
            ExpectedTierNumber = 3,
            CalculatedAtUtc = timeProvider.UtcNow.AddDays(-10),
            LastUpdatedAtUtc = timeProvider.UtcNow.AddDays(-10)
        });

        dbContext.UserAppliances.Add(new UserAppliance
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CustomName = "TV",
            Wattage = 500,
            DailyOperatingHours = 4, // 2 kWh/day -> ~62 kWh vs 200 kWh last month
            IsOn = true,
            SequenceNumber = 1,
            CreatedAtUtc = timeProvider.UtcNow,
            LastUpdatedAtUtc = timeProvider.UtcNow
        });
        await dbContext.SaveChangesAsync();

        var failedStatus = await calcService.GetCalculationStatusAsync(userId);
        Assert.True(failedStatus.Data!.IsFailed);
        Assert.Equal("مقدرناش نجهز لوحتك، جرّب تاني. إجاباتك محفوظة.", failedStatus.Data.ErrorMessage);

        var retryRes = await calcService.RetryCalculationAsync(userId);
        Assert.True(retryRes.IsSuccess);
        Assert.Equal(2, retryRes.Data!.AttemptCount);
        Assert.Single(queue.EnqueuedJobIds);

        await calcService.ProcessJobAsync(queue.EnqueuedJobIds[0]);
        var dashRes = await queryService.GetDashboardAsync(userId, userId, 12, 2026);
        Assert.True(dashRes.IsSuccess);
        Assert.True(dashRes.Data!.Comparison.IsBetterPerformance);
        Assert.Equal("Better performance this month", dashRes.Data.Comparison.BadgeText);
        Assert.True(dashRes.Data.Comparison.PercentageChange < 0m);
    }
}
