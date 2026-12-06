using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.DTOs;
using PowerSave.Domain.Enums;
using PowerSave.Infrastructure.Sms;
using Xunit;

namespace PowerSave.Tests.Dashboard;

public class Us03IntegrationTests : IClassFixture<WebApplicationFactory<Power_Save.Program>>
{
    private readonly WebApplicationFactory<Power_Save.Program> _factory;

    public Us03IntegrationTests(WebApplicationFactory<Power_Save.Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task Us03_EndToEnd_Dashboard_FamilyMembers_Permissions_Units_Settings_And_LogoutRevocation()
    {
        var mainClient = _factory.CreateClient();
        var (mainUsername, mainPassword) = await RegisterAndVerifyMainUserAsync(mainClient);

        // Login main user
        var loginResp = await mainClient.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Identifier = mainUsername,
            Password = mainPassword
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var loginBody = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>();
        Assert.NotNull(loginBody?.Data);
        Assert.Equal("MainUser", loginBody!.Data!.User.Role);
        mainClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody.Data.AccessToken);

        // Save custom appliance & meter setup -> triggers immediate background calculation
        var addAppResp = await mainClient.PostAsJsonAsync("/api/appliances/custom", new ApplianceSelectionItemDto
        {
            CustomName = "تكييف الصالة",
            Quantity = 1,
            CustomWattage = 2000
        });
        Assert.Equal(HttpStatusCode.Created, addAppResp.StatusCode);
        var createdApp = (await addAppResp.Content.ReadFromJsonAsync<ApiResponse<UserApplianceResponseDto>>())!.Data!;

        var saveMeterResp = await mainClient.PostAsJsonAsync("/api/personalization/meter", new MeterSetupDto
        {
            MeterType = MeterType.Regular,
            BillPaymentDay = 25,
            ConsumptionStartDate = DateTime.UtcNow.Date.AddDays(-5),
            MonthlyBillAmount = 500m
        });
        Assert.Equal(HttpStatusCode.OK, saveMeterResp.StatusCode);

        var completeResp = await mainClient.PostAsync("/api/personalization/complete", null);
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);

        // Poll calculation-status until Completed (up to ~5s)
        CalculationStatusResponseDto? calcStatus = null;
        for (int i = 0; i < 25; i++)
        {
            var pollResp = await mainClient.GetFromJsonAsync<ApiResponse<CalculationStatusResponseDto>>("/api/dashboard/calculation-status");
            calcStatus = pollResp?.Data;
            if (calcStatus is { IsReady: true })
            {
                break;
            }
            await Task.Delay(200);
        }
        Assert.NotNull(calcStatus);
        Assert.True(calcStatus!.IsReady);
        Assert.Equal(100, calcStatus.ProgressPercentage);

        // MainUser opens Dashboard
        var dashResp = await mainClient.GetFromJsonAsync<ApiResponse<DashboardResponseDto>>("/api/dashboard");
        Assert.NotNull(dashResp?.Data);
        Assert.Equal(AuthMessages.DashboardEstimateDisclaimer, dashResp!.Data!.EstimateNote);
        Assert.Equal(7, dashResp.Data.TierInfo.Tiers.Count);
        Assert.NotEmpty(dashResp.Data.TopAppliances);
        decimal initialBill = dashResp.Data.Summary.ExpectedBillEgp;
        Assert.True(initialBill > 0m);

        // MainUser creates FamilyMember
        var memberUsername = $"Fam_{Random.Shared.Next(100000, 999999)}";
        var memberPass = "FamilyPass123!";
        var createMemResp = await mainClient.PostAsJsonAsync("/api/family-members", new CreateFamilyMemberRequestDto
        {
            Username = memberUsername,
            Password = memberPass,
            FullName = "Sara"
        });
        Assert.Equal(HttpStatusCode.Created, createMemResp.StatusCode);
        var createdMember = (await createMemResp.Content.ReadFromJsonAsync<ApiResponse<FamilyMemberResponseDto>>())!.Data!;

        // Member logs in directly
        var memberClient = _factory.CreateClient();
        var wrongLoginResp = await memberClient.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Identifier = memberUsername,
            Password = "WrongPassword9!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, wrongLoginResp.StatusCode);
        var wrongBody = await wrongLoginResp.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.Equal("اسم المستخدم أو كلمة المرور غلط.", wrongBody!.Message);

        var memLoginResp = await memberClient.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Identifier = memberUsername,
            Password = memberPass
        });
        Assert.Equal(HttpStatusCode.OK, memLoginResp.StatusCode);
        var memLoginBody = (await memLoginResp.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>())!.Data!;
        Assert.Equal("FamilyMember", memLoginBody.User.Role);
        Assert.Equal(loginBody.Data.User.Id, memLoginBody.User.HomeOwnerId);

        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", memLoginBody.AccessToken);

        // Member sees SAME home dashboard metrics as MainUser
        var memDashResp = await memberClient.GetFromJsonAsync<ApiResponse<DashboardResponseDto>>("/api/dashboard");
        Assert.Equal(initialBill, memDashResp!.Data!.Summary.ExpectedBillEgp);

        // Member blocked on locked screen (Family Members) & locked actions (Delete unit, Select model, Personalization)
        var lockedFamScreen = await memberClient.GetAsync("/api/family-members");
        Assert.Equal(HttpStatusCode.Forbidden, lockedFamScreen.StatusCode);
        var lockedFamBody = await lockedFamScreen.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.Equal("الشاشة دي للمستخدم الأساسي بس.", lockedFamBody!.Message);

        var lockedDeleteUnit = await memberClient.DeleteAsync($"/api/appliances/units/{createdApp.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, lockedDeleteUnit.StatusCode);
        var lockedDeleteBody = await lockedDeleteUnit.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.Equal("التعديل ده للمستخدم الأساسي بس.", lockedDeleteBody!.Message);

        var lockedModelUpdate = await memberClient.PutAsJsonAsync($"/api/appliances/units/{createdApp.Id}", new UpdateApplianceUnitRequestDto
        {
            ModelId = Guid.NewGuid(),
            IsOn = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, lockedModelUpdate.StatusCode);

        // Member updates RecordedOperatingHours & turns OFF unit -> sync recalculates MainUser dashboard to 0
        var memUpdateUnit = await memberClient.PutAsJsonAsync($"/api/appliances/units/{createdApp.Id}", new UpdateApplianceUnitRequestDto
        {
            IsOn = false,
            RecordedOperatingHours = 2.0
        });
        Assert.Equal(HttpStatusCode.OK, memUpdateUnit.StatusCode);

        var dashAfterOff = await mainClient.GetFromJsonAsync<ApiResponse<DashboardResponseDto>>("/api/dashboard");
        Assert.Equal(0m, dashAfterOff!.Data!.Summary.ExpectedConsumptionKwh);

        // Appliances Summary, Type Units, Month Filter, Swagger JSON, and Unit Delete by MainUser
        var summaryResp = await mainClient.GetFromJsonAsync<ApiResponse<AppliancesSummaryResponseDto>>("/api/appliances/summary");
        Assert.Equal(1, summaryResp!.Data!.TotalRegisteredAppliancesCount);
        var typeKey = Uri.EscapeDataString(summaryResp.Data.ApplianceTypes[0].TypeKey);
        var unitsResp = await mainClient.GetFromJsonAsync<ApiResponse<ApplianceTypeUnitsResponseDto>>($"/api/appliances/types/{typeKey}/units");
        Assert.Single(unitsResp!.Data!.Units);
        Assert.Equal("Not registered", unitsResp.Data.Units[0].ModelName);

        var prevMonthDash = await mainClient.GetFromJsonAsync<ApiResponse<DashboardResponseDto>>("/api/dashboard?month=11&year=2026");
        Assert.Equal(11, prevMonthDash!.Data!.Summary.Month);

        var deleteByMain = await mainClient.DeleteAsync($"/api/appliances/units/{createdApp.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteByMain.StatusCode);
        var delUnitBody = await deleteByMain.Content.ReadFromJsonAsync<ApiResponse<DeleteApplianceUnitResponseDto>>();
        Assert.True(delUnitBody!.Data!.TypeRemoved);

        var swaggerResp = await mainClient.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, swaggerResp.StatusCode);

        // Member toggles theme & notifications independently
        var memThemeResp = await memberClient.PutAsJsonAsync("/api/settings/theme", new UpdateThemeRequestDto { Theme = AppTheme.Dark });
        Assert.Equal(HttpStatusCode.OK, memThemeResp.StatusCode);
        var mainSettingsResp = await mainClient.GetFromJsonAsync<ApiResponse<UserSettingsResponseDto>>("/api/settings");
        Assert.Equal(AppTheme.Light, mainSettingsResp!.Data!.Theme);

        // MainUser deletes FamilyMember -> Member's active JWT immediately returns 401
        var delMemResp = await mainClient.DeleteAsync($"/api/family-members/{createdMember.Id}");
        Assert.Equal(HttpStatusCode.OK, delMemResp.StatusCode);

        var memAfterDelete = await memberClient.GetAsync("/api/settings");
        Assert.Equal(HttpStatusCode.Unauthorized, memAfterDelete.StatusCode);

        // MainUser logs out -> MainUser's JWT immediately returns 401
        var logoutResp = await mainClient.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, logoutResp.StatusCode);

        var mainAfterLogout = await mainClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, mainAfterLogout.StatusCode);
    }

    private static async Task<(string Username, string Password)> RegisterAndVerifyMainUserAsync(HttpClient client)
    {
        var randomDigits = Random.Shared.Next(10000000, 99999999).ToString();
        var phone = $"010{randomDigits}";
        var username = $"Us03_{randomDigits}";
        const string password = "StrongPassword123!";

        var regResp = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Username = username,
            PhoneNumber = phone,
            Password = password,
            ConfirmPassword = password,
            ConsentToAccountCreationAndDataCollection = true,
            ConsentToProductImprovementDataUsage = true,
            ConsentDocumentVersion = "v1.0"
        });
        Assert.Equal(HttpStatusCode.Created, regResp.StatusCode);

        var sms = DevSmsSender.SentMessages
            .Where(m => m.PhoneNumber == phone)
            .OrderByDescending(m => m.TimestampUtc)
            .First();
        var otp = Regex.Match(sms.Message, @"\b\d{6}\b").Value;

        var verifyResp = await client.PostAsJsonAsync("/api/auth/verify-phone", new VerifyPhoneRequestDto
        {
            Identifier = username,
            OtpCode = otp
        });
        Assert.Equal(HttpStatusCode.OK, verifyResp.StatusCode);

        return (username, password);
    }
}
