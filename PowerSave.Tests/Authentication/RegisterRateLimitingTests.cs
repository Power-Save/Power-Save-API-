using System.Net;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using PowerSave.Application.DTOs;
using Xunit;

namespace PowerSave.Tests.Authentication;

public class RegisterRateLimitingTests : IClassFixture<WebApplicationFactory<Power_Save.Program>>
{
    private readonly WebApplicationFactory<Power_Save.Program> _factory;

    public RegisterRateLimitingTests(WebApplicationFactory<Power_Save.Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:RegisterPermitLimit", "2");
            builder.UseSetting("RateLimiting:RegisterWindowSeconds", "60");
        });
    }

    [Fact]
    public async Task RegisterEndpoint_ExceedingConfiguredLimit_Returns429RateLimitExceeded()
    {
        var client = _factory.CreateClient();
        var payload = new RegisterRequestDto
        {
            Username = "ab",
            PhoneNumber = "invalid",
            Password = "short"
        };

        var first = await client.PostAsJsonAsync("/api/auth/register", payload);
        var second = await client.PostAsJsonAsync("/api/auth/register", payload);
        var third = await client.PostAsJsonAsync("/api/auth/register", payload);

        Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);

        var body = await third.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("RATE_LIMIT_EXCEEDED", body.ErrorCode);
    }
}
