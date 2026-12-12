using Microsoft.Extensions.DependencyInjection;
using PowerSave.Application.Common.Interfaces;
using PowerSave.Application.Common.Services;
using PowerSave.Application.Interfaces;
using PowerSave.Application.Services;
using PowerSave.Application.Validation;

namespace PowerSave.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();

        services.AddScoped<IPhoneNumberValidator, PhoneNumberValidator>();
        services.AddScoped<IUsernameValidator, UsernameValidator>();
        services.AddScoped<IPasswordPolicyValidator, PasswordPolicyValidator>();
        services.AddScoped<IConsentPolicyValidator, ConsentPolicyValidator>();

        services.AddScoped<IAuthService, AuthService>();

        services.AddSingleton<IOperatingHoursCalculator, OperatingHoursCalculator>();
        services.AddScoped<IPersonalizationService, PersonalizationService>();
        services.AddScoped<IHouseholdProfileService, HouseholdProfileService>();
        services.AddScoped<IApplianceService, ApplianceService>();
        services.AddScoped<IApplianceModelService, ApplianceModelService>();
        services.AddScoped<IMeterSetupService, MeterSetupService>();
        services.AddScoped<ISavingTargetService, SavingTargetService>();
        services.AddScoped<IDeviceService, DeviceService>();

        services.AddSingleton<ITierCalculationService, TierCalculationService>();
        services.AddScoped<IDashboardCalculationService, DashboardCalculationService>();
        services.AddScoped<IDashboardQueryService, DashboardQueryService>();
        services.AddScoped<IFamilyMemberService, FamilyMemberService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IApplianceUnitManagementService, ApplianceUnitManagementService>();
        services.AddScoped<IDeviceQuestionService, DeviceQuestionService>();

        return services;
    }
}

