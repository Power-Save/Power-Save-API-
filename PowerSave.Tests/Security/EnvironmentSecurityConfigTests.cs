using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace PowerSave.Tests.Security;

public class EnvironmentSecurityConfigTests : IClassFixture<WebApplicationFactory<Power_Save.Program>>
{
    private readonly WebApplicationFactory<Power_Save.Program> _baseFactory;

    public EnvironmentSecurityConfigTests(WebApplicationFactory<Power_Save.Program> baseFactory)
    {
        _baseFactory = baseFactory;
    }

    [Fact]
    public void ProductionEnvironment_WithoutConfiguredJwtSecret_FailsFastOnStartup()
    {
        using var factory = _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
        });

        var ex = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Jwt:SecretKey", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProductionEnvironment_DisablesSwaggerDevOtpAndWildcardCors()
    {
        using var factory = _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Jwt:SecretKey", "Production_Test_Secret_Key_That_Is_Over_32_Bytes_Long_2026!");
        });

        var client = factory.CreateClient();

        var swaggerResp = await client.GetAsync("/swagger/index.html");
        Assert.Equal(HttpStatusCode.NotFound, swaggerResp.StatusCode);

        var devOtpResp = await client.GetAsync("/api/auth/dev-otp?phoneNumber=01012345678");
        Assert.Equal(HttpStatusCode.NotFound, devOtpResp.StatusCode);

        using var corsReq = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, "/");
        corsReq.Headers.Add("Origin", "https://untrusted.example.com");
        var corsResp = await client.SendAsync(corsReq);
        Assert.Equal(HttpStatusCode.OK, corsResp.StatusCode);
        Assert.False(corsResp.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task DevelopmentEnvironment_KeepsSwaggerDevOtpAndOpenCorsWorking()
    {
        using var factory = _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });

        var client = factory.CreateClient();

        var swaggerResp = await client.GetAsync("/swagger/index.html");
        Assert.Equal(HttpStatusCode.OK, swaggerResp.StatusCode);

        using var corsReq = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, "/api/devices/categories");
        corsReq.Headers.Add("Origin", "http://localhost:5173");
        var corsResp = await client.SendAsync(corsReq);
        Assert.Equal(HttpStatusCode.OK, corsResp.StatusCode);
        Assert.Equal("*", corsResp.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }
}
