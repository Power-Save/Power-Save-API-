using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Power_Save.Middleware;
using PowerSave.Application;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.DTOs;
using PowerSave.Infrastructure;
using PowerSave.Infrastructure.Persistence;
using PowerSave.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var message = Power_Save.Program.BuildValidationErrorMessage(context.ModelState);
            var response = ApiResponse.Fail(message, "VALIDATION_ERROR");
            return new BadRequestObjectResult(response);
        };
    });

// إعداد CORS للسماح لتطبيقات الموبايل والفرونت إند بالاتصال بالـ API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("OtpPolicy", httpContext =>
    {
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown-client";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: clientIp,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });

    options.AddPolicy("LoginPolicy", httpContext =>
    {
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown-client";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: clientIp,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        var response = ApiResponse.Fail("تم تجاوز الحد المسموح من الطلبات. يرجى الانتظار والمحاولة لاحقاً.", "RATE_LIMIT_EXCEEDED");
        await context.HttpContext.Response.WriteAsJsonAsync(response, cancellationToken);
    };
});

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
var secretKey = Encoding.UTF8.GetBytes(jwtOptions.SecretKey);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(secretKey),
        ValidateIssuer = true,
        ValidIssuer = jwtOptions.Issuer,
        ValidateAudience = true,
        ValidAudience = jwtOptions.Audience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "PowerSave Authentication API",
        Version = "v1",
        Description = "Production-grade Authentication, Egyptian Mobile OTP Verification, and User Management API for the PowerSave electricity saving platform."
    });

    var securityScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Enter JWT Bearer token to authorize protected endpoints (e.g. 'eyJhbGciOiJIUzI1NiIs...').",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference
        {
            Type = ReferenceType.SecurityScheme,
            Id = JwtBearerDefaults.AuthenticationScheme
        }
    };

    options.AddSecurityDefinition(securityScheme.Reference.Id, securityScheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { securityScheme, Array.Empty<string>() }
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<PowerSaveDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        if (context.Database.IsRelational())
        {
            await context.Database.MigrateAsync();
        }

        await DbInitializer.SeedPersonalizationCatalogAsync(context);
        await DbInitializer.SeedDevicesCatalogAsync(context, logger);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "An error occurred while migrating or seeding the database.");
    }
}

app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

// تفعيل Swagger ليعمل دائماً (محلياً وعلى السيرفر) لتجربة الـ APIs مباشرة
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "PowerSave Authentication API v1");
    c.RoutePrefix = "swagger";
});

app.UseHttpsRedirection();
app.UseCors("AllowAll");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// تحويل الرابط الرئيسي مباشرة إلى صفحة الـ Swagger لسهولة التجربة
app.MapGet("/", () => Results.Redirect("/swagger"));

app.MapControllers();

app.Run();

namespace Power_Save
{
    public partial class Program
    {
        public static string BuildValidationErrorMessage(ModelStateDictionary modelState)
        {
            const string defaultMessage = "بيانات الطلب غير صالحة. يرجى التحقق من القيم المدخلة.";

            var firstError = modelState.Values
                .SelectMany(v => v.Errors)
                .FirstOrDefault();

            if (firstError is null || firstError.Exception is not null || string.IsNullOrWhiteSpace(firstError.ErrorMessage))
            {
                return defaultMessage;
            }

            var errorMessage = firstError.ErrorMessage.Trim();

            if (errorMessage.Equals("A non-empty request body is required.", StringComparison.OrdinalIgnoreCase)
                || (errorMessage.StartsWith("The ", StringComparison.Ordinal)
                    && errorMessage.EndsWith(" field is required.", StringComparison.Ordinal)))
            {
                return AuthMessages.GetArabicMessage(AuthErrorCode.RequiredFieldMissing);
            }

            bool containsArabic = errorMessage.Any(ch => ch >= '\u0600' && ch <= '\u06FF');
            return containsArabic ? errorMessage : defaultMessage;
        }
    }
}
