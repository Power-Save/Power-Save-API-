using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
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
using PowerSave.Domain.Entities;
using PowerSave.Infrastructure;
using PowerSave.Infrastructure.Persistence;
using PowerSave.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

const string legacyCommittedJwtKey = "PowerSave_Super_Secure_Secret_Key_For_Authentication_2026_Minimum_32_Characters!";
const string devOnlyFallbackJwtKey = "Dev_Only_PowerSave_Jwt_Key_Do_Not_Use_In_Production_2026!";

if (builder.Environment.IsDevelopment())
{
    var devOverrides = new Dictionary<string, string?>();

    if (string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SecretKey"]))
    {
        devOverrides["Jwt:SecretKey"] = devOnlyFallbackJwtKey;
    }

    if (string.IsNullOrWhiteSpace(builder.Configuration["SmsProvider:ApiKey"])
        && string.IsNullOrWhiteSpace(builder.Configuration["SmsProvider:ApiUrl"]))
    {
        devOverrides["SmsProvider:Provider"] = "Dev";
    }

    if (devOverrides.Count > 0)
    {
        builder.Configuration.AddInMemoryCollection(devOverrides);
    }
}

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

var allowedCorsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
const string corsPolicyName = "AppCorsPolicy";

builder.Services.AddCors(options =>
{
    options.AddPolicy(corsPolicyName, policy =>
    {
        if (builder.Environment.IsDevelopment() && allowedCorsOrigins.Length == 0)
        {
            policy.AllowAnyOrigin()
                  .AllowAnyMethod()
                  .AllowAnyHeader();
        }
        else if (allowedCorsOrigins.Length > 0)
        {
            policy.WithOrigins(allowedCorsOrigins)
                  .AllowAnyMethod()
                  .AllowAnyHeader();
        }
    });
});

var registerPermitLimit = Math.Max(1, builder.Configuration.GetValue<int?>("RateLimiting:RegisterPermitLimit")
    ?? (builder.Environment.IsDevelopment() ? 100 : 5));
var registerWindowSeconds = Math.Max(1, builder.Configuration.GetValue<int?>("RateLimiting:RegisterWindowSeconds") ?? 60);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("RegisterPolicy", httpContext =>
    {
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown-client";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: clientIp,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = registerPermitLimit,
                Window = TimeSpan.FromSeconds(registerWindowSeconds),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });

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
var secretKey = Encoding.UTF8.GetBytes(jwtOptions.SecretKey ?? string.Empty);

if (!builder.Environment.IsDevelopment())
{
    if (secretKey.Length < 32
        || string.Equals(jwtOptions.SecretKey, legacyCommittedJwtKey, StringComparison.Ordinal)
        || string.Equals(jwtOptions.SecretKey, devOnlyFallbackJwtKey, StringComparison.Ordinal))
    {
        throw new InvalidOperationException(
            "Jwt:SecretKey must be configured with a unique secret of at least 32 bytes in non-Development environments.");
    }
}

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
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

    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var userIdClaim = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var tokenStamp = context.Principal?.FindFirstValue("AspNet.Identity.SecurityStamp");

            if (!Guid.TryParse(userIdClaim, out var userId) || string.IsNullOrEmpty(tokenStamp))
            {
                context.Fail("Invalid token claims.");
                return;
            }

            var dbContext = context.HttpContext.RequestServices.GetRequiredService<PowerSaveDbContext>();
            var userState = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new
                {
                    u.Id,
                    u.SecurityStamp,
                    u.IsActive,
                    u.MainUserId
                })
                .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

            if (userState is null || !userState.IsActive || !string.Equals(userState.SecurityStamp, tokenStamp, StringComparison.Ordinal))
            {
                context.Fail("Session revoked or account removed.");
                return;
            }

            if (userState.MainUserId.HasValue)
            {
                var mainActive = await dbContext.Users
                    .AsNoTracking()
                    .AnyAsync(m => m.Id == userState.MainUserId.Value && m.IsActive, context.HttpContext.RequestAborted);

                if (!mainActive)
                {
                    context.Fail("Main account is inactive.");
                }
            }
        }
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

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await DbInitializer.SeedRolesAndAdminAsync(roleManager, userManager, builder.Configuration, logger);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "An error occurred while migrating or seeding the database.");
    }
}

app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

var swaggerEnabled = app.Environment.IsDevelopment()
    || builder.Configuration.GetValue<bool>("Swagger:Enabled");

if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "PowerSave Authentication API v1");
        c.RoutePrefix = "swagger";
    });
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors(corsPolicyName);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (swaggerEnabled)
{
    app.MapGet("/", () => Results.Redirect("/swagger"));
}
else
{
    app.MapGet("/", () => Results.Ok(new { status = "ok", service = "PowerSave API" }));
}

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
