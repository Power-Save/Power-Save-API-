using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.Common.Models;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;
using PowerSave.Domain.Entities;
using PowerSave.Domain.Enums;

namespace PowerSave.Application.Services;

public class SettingsService : ISettingsService
{
    private readonly IPowerSaveDbContext _dbContext;

    public SettingsService(IPowerSaveDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<UserSettingsResponseDto>> GetSettingsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);

        if (user is null)
        {
            return Result<UserSettingsResponseDto>.Failure(AuthErrorCode.UserNotFound, 404);
        }

        return Result<UserSettingsResponseDto>.Success(MapToDto(user));
    }

    public async Task<Result<UserSettingsResponseDto>> UpdateThemeAsync(
        Guid currentUserId,
        UpdateThemeRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(typeof(AppTheme), request.Theme))
        {
            return Result<UserSettingsResponseDto>.Failure(AuthErrorCode.GeneralError, 400, "الوضع المحدد غير صالح.");
        }

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);

        if (user is null)
        {
            return Result<UserSettingsResponseDto>.Failure(AuthErrorCode.UserNotFound, 404);
        }

        user.Theme = request.Theme;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result<UserSettingsResponseDto>.Success(MapToDto(user), 200, "تم تحديث مظهر التطبيق بنجاح.");
    }

    public async Task<Result<UserSettingsResponseDto>> UpdateNotificationsAsync(
        Guid currentUserId,
        UpdateNotificationsRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == currentUserId, cancellationToken);

        if (user is null)
        {
            return Result<UserSettingsResponseDto>.Failure(AuthErrorCode.UserNotFound, 404);
        }

        user.NotificationsEnabled = request.NotificationsEnabled;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result<UserSettingsResponseDto>.Success(MapToDto(user), 200, "تم تحديث إعدادات الإشعارات بنجاح.");
    }

    private static UserSettingsResponseDto MapToDto(ApplicationUser user) => new()
    {
        UserId = user.Id,
        Username = user.UserName ?? string.Empty,
        Role = user.Role.ToString(),
        Theme = user.Theme,
        ThemeName = user.Theme.ToString(),
        NotificationsEnabled = user.NotificationsEnabled
    };
}
