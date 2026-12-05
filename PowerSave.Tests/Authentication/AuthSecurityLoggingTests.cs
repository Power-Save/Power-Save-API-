using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PowerSave.Application.DTOs;
using PowerSave.Application.Services;
using PowerSave.Application.Validation;
using PowerSave.Infrastructure.Security;
using PowerSave.Tests.Helpers;
using Xunit;

namespace PowerSave.Tests.Authentication;

public class AuthSecurityLoggingTests
{
    private readonly TestTimeProvider _timeProvider = new();
    private readonly TestSmsSender _smsSender = new();

    private (AuthService Service, ListLogger<AuthService> Logger) CreateServiceWithLogger()
    {
        var (dbContext, userManager) = TestAuthDbContextFactory.Create(Guid.NewGuid().ToString());
        var tokenService = new JwtTokenService(Options.Create(new JwtOptions
        {
            SecretKey = "Test_Secret_Key_For_Unit_Testing_PowerSave_Platform_2026!",
            Issuer = "PowerSave.API",
            Audience = "PowerSave.App",
            ExpirationMinutes = 60
        }));

        var logger = new ListLogger<AuthService>();
        var service = new AuthService(
            userManager,
            dbContext,
            new PhoneNumberValidator(),
            new UsernameValidator(),
            new PasswordPolicyValidator(),
            new ConsentPolicyValidator(),
            new OtpService(),
            _smsSender,
            tokenService,
            _timeProvider,
            logger);

        return (service, logger);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_LogsWarningWithoutLeakingSecret()
    {
        var (service, logger) = CreateServiceWithLogger();

        await service.RegisterAsync(new RegisterRequestDto
        {
            Username = "SecLogUser1",
            PhoneNumber = "01011223344",
            Password = "StrongPassword123!",
            ConfirmPassword = "StrongPassword123!"
        }, "127.0.0.1");

        var sentOtp = _smsSender.SentMessages.Single().Message;
        var otp = System.Text.RegularExpressions.Regex.Match(sentOtp, @"\d{6}").Value;

        await service.VerifyPhoneAsync(new VerifyPhoneRequestDto
        {
            Identifier = "SecLogUser1",
            OtpCode = otp
        });

        const string wrongPassword = "VerySecretWrongPassword99!";
        var loginResult = await service.LoginAsync(new LoginRequestDto
        {
            Identifier = "SecLogUser1",
            Password = wrongPassword
        });

        Assert.False(loginResult.IsSuccess);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("invalid password", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(logger.Entries, e => e.Message.Contains(wrongPassword, StringComparison.Ordinal));
    }

    [Fact]
    public async Task VerifyPhone_WithWrongOtp_LogsWarningWithoutLeakingOtp()
    {
        var (service, logger) = CreateServiceWithLogger();

        await service.RegisterAsync(new RegisterRequestDto
        {
            Username = "SecLogUser2",
            PhoneNumber = "01055667788",
            Password = "StrongPassword123!",
            ConfirmPassword = "StrongPassword123!"
        }, "127.0.0.1");

        const string guessedOtp = "000000";
        var result = await service.VerifyPhoneAsync(new VerifyPhoneRequestDto
        {
            Identifier = "SecLogUser2",
            OtpCode = guessedOtp
        });

        Assert.False(result.IsSuccess);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("Failed OTP attempt", StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Entries, e => e.Message.Contains(guessedOtp, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Register_InvalidInputWithInjectedNewlinesInClientIp_SanitizesLogEntry()
    {
        var (service, logger) = CreateServiceWithLogger();

        var result = await service.RegisterAsync(new RegisterRequestDto
        {
            Username = "ab",
            PhoneNumber = "invalid-phone",
            Password = "StrongPassword123!",
            ConfirmPassword = "StrongPassword123!"
        }, "127.0.0.1\r\nFakeLogLine");

        Assert.False(result.IsSuccess);
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning
            && !e.Message.Contains('\r')
            && !e.Message.Contains('\n'));
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }
}
