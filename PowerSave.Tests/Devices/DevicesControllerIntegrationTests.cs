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
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using PowerSave.Application.DTOs;
using PowerSave.Domain.Entities;
using PowerSave.Infrastructure.Persistence;
using PowerSave.Infrastructure.Sms;
using Xunit;

namespace PowerSave.Tests.Devices;

public class DevicesControllerIntegrationTests : IClassFixture<WebApplicationFactory<Power_Save.Program>>
{
    private readonly WebApplicationFactory<Power_Save.Program> _factory;

    public DevicesControllerIntegrationTests(WebApplicationFactory<Power_Save.Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task GetAllDevices_ReturnsSeededCatalogSuitableForDropdownsAndTable()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/devices");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<DeviceResponseDto>>>();
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.NotNull(body.Data);
        Assert.True(body.Data!.Count >= 1334);

        var sample = body.Data[0];
        Assert.NotEqual(Guid.Empty, sample.Id);
        Assert.NotEqual(Guid.Empty, sample.CategoryId);
        Assert.False(string.IsNullOrWhiteSpace(sample.CategoryNameAr));
        Assert.False(string.IsNullOrWhiteSpace(sample.CategoryNameEn));
        Assert.False(string.IsNullOrWhiteSpace(sample.DisplayLabel));
        Assert.True(sample.RatedWatts > 0);
        Assert.True(sample.EffectiveWatts > 0);
        Assert.True(sample.KwhPerHour > 0);
    }

    [Fact]
    public async Task GetAllDevices_WithFiltersAndCategories_ReturnsFilteredSubset()
    {
        var client = _factory.CreateClient();

        var catResp = await client.GetFromJsonAsync<ApiResponse<List<DeviceCategoryResponseDto>>>("/api/devices/categories");
        Assert.NotNull(catResp);
        Assert.True(catResp!.Success);
        Assert.True(catResp.Data!.Count >= 15);

        var fridgeCategory = catResp.Data.First(c => c.NameAr == "ثلاجات");
        Assert.Equal(144, fridgeCategory.DeviceCount);

        var filtered = await client.GetFromJsonAsync<ApiResponse<List<DeviceResponseDto>>>(
            $"/api/devices?categoryId={fridgeCategory.Id}&isInverter=true&search={Uri.EscapeDataString("شارب")}");

        Assert.NotNull(filtered);
        Assert.True(filtered!.Success);
        Assert.NotEmpty(filtered.Data!);
        Assert.All(filtered.Data!, d =>
        {
            Assert.Equal(fridgeCategory.Id, d.CategoryId);
            Assert.True(d.IsInverter);
        });
    }

    [Fact]
    public async Task GetDeviceById_InvalidAndMissingIds_ReturnExpectedErrors()
    {
        var client = _factory.CreateClient();

        var notFoundResp = await client.GetAsync($"/api/devices/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);

        var emptyGuidResp = await client.GetAsync($"/api/devices/{Guid.Empty}");
        Assert.Equal(HttpStatusCode.BadRequest, emptyGuidResp.StatusCode);

        var malformedResp = await client.GetAsync("/api/devices/not-a-guid");
        Assert.Equal(HttpStatusCode.NotFound, malformedResp.StatusCode);
    }

    [Fact]
    public async Task WriteEndpoints_WithoutJwtToken_Return401Unauthorized()
    {
        var client = _factory.CreateClient();

        var postResp = await client.PostAsJsonAsync("/api/devices", new CreateDeviceRequestDto());
        Assert.Equal(HttpStatusCode.Unauthorized, postResp.StatusCode);

        var putResp = await client.PutAsJsonAsync($"/api/devices/{Guid.NewGuid()}", new UpdateDeviceRequestDto());
        Assert.Equal(HttpStatusCode.Unauthorized, putResp.StatusCode);

        var deleteResp = await client.DeleteAsync($"/api/devices/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Unauthorized, deleteResp.StatusCode);
    }

    [Fact]
    public async Task WriteEndpoints_WithRegularUserJwtToken_Return403Forbidden()
    {
        var client = _factory.CreateClient();
        var token = await RegisterAndAuthenticateAsync(client, isAdmin: false);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var postResp = await client.PostAsJsonAsync("/api/devices", new CreateDeviceRequestDto());
        Assert.Equal(HttpStatusCode.Forbidden, postResp.StatusCode);

        var putResp = await client.PutAsJsonAsync($"/api/devices/{Guid.NewGuid()}", new UpdateDeviceRequestDto());
        Assert.Equal(HttpStatusCode.Forbidden, putResp.StatusCode);

        var deleteResp = await client.DeleteAsync($"/api/devices/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Forbidden, deleteResp.StatusCode);
    }

    [Fact]
    public async Task FullCrudLifecycle_Create_Get_Update_Duplicate_Invalid_Delete_WorksEndToEnd()
    {
        var client = _factory.CreateClient();
        var token = await RegisterAndAuthenticateAsync(client, isAdmin: true);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var categories = await client.GetFromJsonAsync<ApiResponse<List<DeviceCategoryResponseDto>>>("/api/devices/categories");
        var categoryId = categories!.Data![0].Id;

        // 1. Invalid request body -> 400
        var badPost = await client.PostAsJsonAsync("/api/devices", new CreateDeviceRequestDto
        {
            CategoryId = categoryId,
            Brand = "",
            ProductName = "جهاز غير مكتمل",
            ProductUrl = "bad-url",
            RatedWatts = 0,
            DutyCycle = 1
        });
        Assert.Equal(HttpStatusCode.BadRequest, badPost.StatusCode);

        // 2. Valid create -> 201 + Location
        var uniqueUrl = $"https://example.com/integration-test/{Guid.NewGuid():N}";
        var createResp = await client.PostAsJsonAsync("/api/devices", new CreateDeviceRequestDto
        {
            CategoryId = categoryId,
            Brand = "شارب",
            Model = "TEST-IT-100",
            ProductName = "جهاز اختبار تكاملي - TEST-IT-100",
            RatedWatts = 500,
            DutyCycle = 0.5,
            ProductUrl = uniqueUrl
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        Assert.NotNull(createResp.Headers.Location);

        var createdBody = await createResp.Content.ReadFromJsonAsync<ApiResponse<DeviceResponseDto>>();
        Assert.NotNull(createdBody);
        Assert.True(createdBody!.Success);
        var createdId = createdBody.Data!.Id;
        Assert.Equal(250, createdBody.Data.EffectiveWatts, 3);

        try
        {
            // 3. Duplicate URL -> 409 Conflict
            var dupResp = await client.PostAsJsonAsync("/api/devices", new CreateDeviceRequestDto
            {
                CategoryId = categoryId,
                Brand = "شارب",
                ProductName = "جهاز مكرر",
                RatedWatts = 400,
                DutyCycle = 1,
                ProductUrl = uniqueUrl
            });
            Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

            // 4. Get by ID -> 200 OK
            var getResp = await client.GetFromJsonAsync<ApiResponse<DeviceResponseDto>>($"/api/devices/{createdId}");
            Assert.NotNull(getResp);
            Assert.Equal("TEST-IT-100", getResp!.Data!.Model);

            // 5. Update -> 200 OK
            var updateResp = await client.PutAsJsonAsync($"/api/devices/{createdId}", new UpdateDeviceRequestDto
            {
                CategoryId = categoryId,
                Source = "manual",
                Brand = "شارب",
                Model = "TEST-IT-200",
                ProductName = "جهاز اختبار محدث - TEST-IT-200",
                PowerSource = "كهرباء",
                WattsSource = "manual",
                RatedWatts = 600,
                DutyCycle = 1,
                ProductUrl = uniqueUrl
            });
            Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
            var updatedBody = await updateResp.Content.ReadFromJsonAsync<ApiResponse<DeviceResponseDto>>();
            Assert.Equal("TEST-IT-200", updatedBody!.Data!.Model);
            Assert.Equal(600, updatedBody.Data.EffectiveWatts, 3);
        }
        finally
        {
            // 6. Delete -> 200 OK & verify 404 afterwards
            var deleteResp = await client.DeleteAsync($"/api/devices/{createdId}");
            Assert.Equal(HttpStatusCode.OK, deleteResp.StatusCode);

            var afterDeleteResp = await client.GetAsync($"/api/devices/{createdId}");
            Assert.Equal(HttpStatusCode.NotFound, afterDeleteResp.StatusCode);
        }
    }

    private async Task<string> RegisterAndAuthenticateAsync(HttpClient client, bool isAdmin = false)
    {
        var randomDigits = Random.Shared.Next(10000000, 99999999).ToString();
        var phone = $"010{randomDigits}";
        var username = $"DevUser_{randomDigits}";

        var registerResp = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Username = username,
            PhoneNumber = phone,
            Password = "StrongPassword123!",
            ConfirmPassword = "StrongPassword123!",
            ConsentToAccountCreationAndDataCollection = true,
            ConsentToProductImprovementDataUsage = true,
            ConsentDocumentVersion = "v1.0"
        });
        Assert.Equal(HttpStatusCode.Created, registerResp.StatusCode);

        var sentMsg = DevSmsSender.SentMessages.First(m => m.PhoneNumber == phone);
        var otpCode = Regex.Match(sentMsg.Message, @"\b\d{6}\b").Value;

        var verifyResp = await client.PostAsJsonAsync("/api/auth/verify-phone", new VerifyPhoneRequestDto
        {
            Identifier = username,
            OtpCode = otpCode
        });
        Assert.Equal(HttpStatusCode.OK, verifyResp.StatusCode);

        if (isAdmin)
        {
            using var scope = _factory.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

            if (!await roleManager.RoleExistsAsync(DbInitializer.AdminRoleName))
            {
                await roleManager.CreateAsync(new IdentityRole<Guid>(DbInitializer.AdminRoleName));
            }

            var user = await userManager.FindByNameAsync(username);
            Assert.NotNull(user);
            await userManager.AddToRoleAsync(user!, DbInitializer.AdminRoleName);
        }

        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Identifier = username,
            Password = "StrongPassword123!"
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

        var loginBody = await loginResp.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>();
        return loginBody!.Data!.AccessToken;
    }
}
