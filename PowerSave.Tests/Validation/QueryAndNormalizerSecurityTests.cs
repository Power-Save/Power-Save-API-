using System;
using System.Net;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Common.Helpers;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.DTOs;
using PowerSave.Application.Services;
using PowerSave.Infrastructure.Persistence;
using PowerSave.Infrastructure.Persistence.Repositories;
using PowerSave.Tests.Helpers;
using Xunit;

namespace PowerSave.Tests.Validation;

public class QueryAndNormalizerSecurityTests : IClassFixture<WebApplicationFactory<Power_Save.Program>>
{
    private readonly WebApplicationFactory<Power_Save.Program> _factory;

    public QueryAndNormalizerSecurityTests(WebApplicationFactory<Power_Save.Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public void DeviceTextNormalizer_StripsControlAndInvisibleCharacters()
    {
        Assert.Equal("SharpAC", DeviceTextNormalizer.CleanRequired(" \0Sharp\t\u200BAC\r\n\u007F "));
        Assert.Null(DeviceTextNormalizer.CleanOptional("\0\t\u200B\uFEFF "));
    }

    [Fact]
    public async Task DeviceService_GetAllDevices_RejectsExcessivelyLongFilters()
    {
        var options = new DbContextOptionsBuilder<PowerSaveDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        await using var dbContext = new PowerSaveDbContext(options);
        var service = new DeviceService(
            new DeviceRepository(dbContext),
            new UnitOfWork(dbContext),
            new TestTimeProvider { UtcNow = DateTime.UtcNow });

        var result = await service.GetAllDevicesAsync(new DeviceQueryDto
        {
            Search = new string('s', 101)
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.StatusCode);
        Assert.Equal(AuthErrorCode.InvalidDeviceData, result.ErrorCode);
    }

    [Fact]
    public async Task DevOtpEndpoint_MissingOrOversizedPhoneNumber_Returns400InsteadOf500()
    {
        var client = _factory.CreateClient();

        var missingResp = await client.GetAsync("/api/auth/dev-otp");
        Assert.Equal(HttpStatusCode.BadRequest, missingResp.StatusCode);

        var body = await missingResp.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.NotNull(body);
        Assert.False(body!.Success);

        var longPhoneResp = await client.GetAsync($"/api/auth/dev-otp?phoneNumber={new string('1', 35)}");
        Assert.Equal(HttpStatusCode.BadRequest, longPhoneResp.StatusCode);
    }
}
