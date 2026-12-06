using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PowerSave.Application.Common.Interfaces;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.Common.Models;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;
using PowerSave.Application.Validation;
using PowerSave.Domain.Entities;
using PowerSave.Domain.Enums;

namespace PowerSave.Application.Services;

public class FamilyMemberService : IFamilyMemberService
{
    private const string DuplicateFamilyUsernameMessage = "اسم المستخدم ده مستخدم قبل كده، اختار اسم تاني.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IPowerSaveDbContext _dbContext;
    private readonly IUsernameValidator _usernameValidator;
    private readonly IPasswordPolicyValidator _passwordValidator;
    private readonly IDateTimeProvider _dateTimeProvider;

    public FamilyMemberService(
        UserManager<ApplicationUser> userManager,
        IPowerSaveDbContext dbContext,
        IUsernameValidator usernameValidator,
        IPasswordPolicyValidator passwordValidator,
        IDateTimeProvider dateTimeProvider)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _usernameValidator = usernameValidator;
        _passwordValidator = passwordValidator;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<Result<IReadOnlyList<FamilyMemberResponseDto>>> GetFamilyMembersAsync(
        Guid callerUserId,
        CancellationToken cancellationToken = default)
    {
        var callerCheck = await EnsureMainUserAsync(callerUserId, cancellationToken);
        if (!callerCheck.IsSuccess)
        {
            return Result<IReadOnlyList<FamilyMemberResponseDto>>.Failure(
                callerCheck.ErrorCode,
                callerCheck.StatusCode,
                callerCheck.Message);
        }

        var members = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.MainUserId == callerUserId && u.Role == AccountRole.FamilyMember)
            .OrderBy(u => u.CreatedAtUtc)
            .Select(u => MapToDto(u))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<FamilyMemberResponseDto>>.Success(members);
    }

    public async Task<Result<FamilyMemberResponseDto>> CreateFamilyMemberAsync(
        Guid callerUserId,
        CreateFamilyMemberRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var callerCheck = await EnsureMainUserAsync(callerUserId, cancellationToken);
        if (!callerCheck.IsSuccess)
        {
            return Result<FamilyMemberResponseDto>.Failure(
                callerCheck.ErrorCode,
                callerCheck.StatusCode,
                callerCheck.Message);
        }

        var username = request.Username?.Trim() ?? string.Empty;
        if (!_usernameValidator.Validate(username, out var usernameError))
        {
            var code = string.IsNullOrWhiteSpace(username)
                ? AuthErrorCode.RequiredFieldMissing
                : username.Length < 3 || username.Length > 20
                    ? AuthErrorCode.InvalidUsernameLength
                    : AuthErrorCode.UnsupportedUsernameCharacters;
            return Result<FamilyMemberResponseDto>.Failure(code, 400, usernameError);
        }

        if (!_passwordValidator.Validate(request.Password, out var passwordError))
        {
            return Result<FamilyMemberResponseDto>.Failure(AuthErrorCode.WeakPassword, 400, passwordError);
        }

        var now = _dateTimeProvider.UtcNow;
        var existingUser = await _userManager.FindByNameAsync(username);
        if (existingUser is not null)
        {
            bool isExpiredSignup = existingUser.Role == AccountRole.MainUser
                                   && !existingUser.PhoneNumberConfirmed
                                   && !existingUser.IsActive
                                   && existingUser.CreatedAtUtc < now.Subtract(AuthService.UnverifiedAccountLifespan);
            if (isExpiredSignup)
            {
                await _userManager.DeleteAsync(existingUser);
            }
            else
            {
                return Result<FamilyMemberResponseDto>.Failure(
                    AuthErrorCode.DuplicateUsername,
                    409,
                    DuplicateFamilyUsernameMessage);
            }
        }

        var member = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = username,
            FullName = string.IsNullOrWhiteSpace(request.FullName) ? null : request.FullName.Trim(),
            PhoneNumber = null,
            PhoneNumberConfirmed = false,
            IsActive = true,
            Role = AccountRole.FamilyMember,
            MainUserId = callerUserId,
            Theme = AppTheme.Light,
            NotificationsEnabled = true,
            CreatedAtUtc = now,
            SecurityStamp = Guid.NewGuid().ToString()
        };

        var createResult = await _userManager.CreateAsync(member, request.Password);
        if (!createResult.Succeeded)
        {
            if (createResult.Errors.Any(e => e.Code.Contains("DuplicateUserName", StringComparison.OrdinalIgnoreCase)))
            {
                return Result<FamilyMemberResponseDto>.Failure(
                    AuthErrorCode.DuplicateUsername,
                    409,
                    DuplicateFamilyUsernameMessage);
            }

            var firstError = createResult.Errors.FirstOrDefault()?.Description ?? "تعذر إنشاء حساب عضو الأسرة.";
            return Result<FamilyMemberResponseDto>.Failure(AuthErrorCode.GeneralError, 400, firstError);
        }

        return Result<FamilyMemberResponseDto>.Success(
            MapToDto(member),
            201,
            "تم إضافة عضو الأسرة بنجاح.");
    }

    public async Task<Result> ResetPasswordAsync(
        Guid callerUserId,
        Guid memberId,
        ResetFamilyMemberPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var callerCheck = await EnsureMainUserAsync(callerUserId, cancellationToken);
        if (!callerCheck.IsSuccess)
        {
            return Result.Failure(callerCheck.ErrorCode, callerCheck.StatusCode, callerCheck.Message);
        }

        if (!_passwordValidator.Validate(request.NewPassword, out var passwordError))
        {
            return Result.Failure(AuthErrorCode.WeakPassword, 400, passwordError);
        }

        var member = await _dbContext.Users
            .FirstOrDefaultAsync(
                u => u.Id == memberId && u.MainUserId == callerUserId && u.Role == AccountRole.FamilyMember,
                cancellationToken);

        if (member is null)
        {
            return Result.Failure(AuthErrorCode.FamilyMemberNotFound, 404);
        }

        var removeResult = await _userManager.RemovePasswordAsync(member);
        if (!removeResult.Succeeded)
        {
            return Result.Failure(AuthErrorCode.GeneralError, 400, removeResult.Errors.FirstOrDefault()?.Description);
        }

        var addResult = await _userManager.AddPasswordAsync(member, request.NewPassword);
        if (!addResult.Succeeded)
        {
            return Result.Failure(AuthErrorCode.GeneralError, 400, addResult.Errors.FirstOrDefault()?.Description);
        }

        await _userManager.UpdateSecurityStampAsync(member);
        return Result.Success(200, "تم تحديث كلمة مرور عضو الأسرة بنجاح.");
    }

    public async Task<Result> DeleteFamilyMemberAsync(
        Guid callerUserId,
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        var callerCheck = await EnsureMainUserAsync(callerUserId, cancellationToken);
        if (!callerCheck.IsSuccess)
        {
            return Result.Failure(callerCheck.ErrorCode, callerCheck.StatusCode, callerCheck.Message);
        }

        var member = await _dbContext.Users
            .FirstOrDefaultAsync(
                u => u.Id == memberId && u.MainUserId == callerUserId && u.Role == AccountRole.FamilyMember,
                cancellationToken);

        if (member is null)
        {
            return Result.Failure(AuthErrorCode.FamilyMemberNotFound, 404);
        }

        var deleteResult = await _userManager.DeleteAsync(member);
        if (!deleteResult.Succeeded)
        {
            return Result.Failure(AuthErrorCode.GeneralError, 400, deleteResult.Errors.FirstOrDefault()?.Description);
        }

        return Result.Success(200, "تم حذف عضو الأسرة وإنهاء جميع جلساته بنجاح.");
    }

    private async Task<Result> EnsureMainUserAsync(Guid callerUserId, CancellationToken cancellationToken)
    {
        var caller = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == callerUserId, cancellationToken);

        if (caller is null)
        {
            return Result.Failure(AuthErrorCode.UserNotFound, 404);
        }

        if (caller.Role != AccountRole.MainUser || caller.MainUserId.HasValue)
        {
            return Result.Failure(AuthErrorCode.ForbiddenMainUserScreen, 403);
        }

        return Result.Success();
    }

    private static FamilyMemberResponseDto MapToDto(ApplicationUser user) => new()
    {
        Id = user.Id,
        Username = user.UserName ?? string.Empty,
        FullName = user.FullName,
        Role = user.Role.ToString(),
        MainUserId = user.MainUserId ?? Guid.Empty,
        IsActive = user.IsActive,
        Theme = user.Theme.ToString(),
        NotificationsEnabled = user.NotificationsEnabled,
        CreatedAtUtc = user.CreatedAtUtc,
        LastLoginAtUtc = user.LastLoginAtUtc
    };
}
