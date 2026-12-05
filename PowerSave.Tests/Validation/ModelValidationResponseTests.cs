using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Testing;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.DTOs;
using Xunit;

namespace PowerSave.Tests.Validation;

public class ModelValidationResponseTests : IClassFixture<WebApplicationFactory<Power_Save.Program>>
{
    private readonly WebApplicationFactory<Power_Save.Program> _factory;

    public ModelValidationResponseTests(WebApplicationFactory<Power_Save.Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task MalformedJsonBody_ReturnsUnifiedApiResponse400WithoutLeakingException()
    {
        var client = _factory.CreateClient();
        using var content = new StringContent("{ invalid json", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/auth/login", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("VALIDATION_ERROR", body.ErrorCode);
        Assert.False(string.IsNullOrWhiteSpace(body.Message));
        Assert.DoesNotContain("JsonException", body.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LineNumber", body.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WrongJsonFieldType_ReturnsUnifiedApiResponse400WithoutLeakingClrType()
    {
        var client = _factory.CreateClient();
        using var content = new StringContent(
            """{"identifier": 12345, "password": "StrongPassword123!"}""",
            Encoding.UTF8,
            "application/json");

        var response = await client.PostAsync("/api/auth/login", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("VALIDATION_ERROR", body.ErrorCode);
        Assert.DoesNotContain("System.", body.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Path:", body.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EmptyJsonBody_ReturnsUnifiedApiResponse400WithArabicRequiredMessage()
    {
        var client = _factory.CreateClient();
        using var content = new StringContent("", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/auth/login", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.NotNull(body);
        Assert.False(body!.Success);
        Assert.Equal("VALIDATION_ERROR", body.ErrorCode);
        Assert.Equal(AuthMessages.GetArabicMessage(AuthErrorCode.RequiredFieldMissing), body.Message);
    }

    [Fact]
    public void BuildValidationErrorMessage_PreservesCustomArabicMessageAndSanitizesExceptions()
    {
        var customState = new ModelStateDictionary();
        customState.AddModelError("CustomName", "يجب ألا يتجاوز اسم الجهاز 200 حرف.");
        Assert.Equal("يجب ألا يتجاوز اسم الجهاز 200 حرف.", Power_Save.Program.BuildValidationErrorMessage(customState));

        var exceptionState = new ModelStateDictionary();
        var metadata = new EmptyModelMetadataProvider().GetMetadataForType(typeof(double));
        exceptionState.AddModelError("RatedWatts", new InvalidOperationException("Internal CLR detail"), metadata);
        var sanitized = Power_Save.Program.BuildValidationErrorMessage(exceptionState);
        Assert.DoesNotContain("Internal CLR detail", sanitized, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(sanitized));

        var englishDefaultState = new ModelStateDictionary();
        englishDefaultState.AddModelError("RatedWatts", "The field RatedWatts must be between 1 and 100.");
        var fallback = Power_Save.Program.BuildValidationErrorMessage(englishDefaultState);
        Assert.DoesNotContain("RatedWatts", fallback, StringComparison.Ordinal);
        Assert.Equal("بيانات الطلب غير صالحة. يرجى التحقق من القيم المدخلة.", fallback);
    }
}
