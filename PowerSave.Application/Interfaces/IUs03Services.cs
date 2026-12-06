using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PowerSave.Application.Common.Models;
using PowerSave.Application.DTOs;
using PowerSave.Domain.Enums;

namespace PowerSave.Application.Interfaces;

public interface IFamilyMemberService
{
    Task<Result<IReadOnlyList<FamilyMemberResponseDto>>> GetFamilyMembersAsync(
        Guid callerUserId,
        CancellationToken cancellationToken = default);

    Task<Result<FamilyMemberResponseDto>> CreateFamilyMemberAsync(
        Guid callerUserId,
        CreateFamilyMemberRequestDto request,
        CancellationToken cancellationToken = default);

    Task<Result> ResetPasswordAsync(
        Guid callerUserId,
        Guid memberId,
        ResetFamilyMemberPasswordRequestDto request,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteFamilyMemberAsync(
        Guid callerUserId,
        Guid memberId,
        CancellationToken cancellationToken = default);
}

public interface ISettingsService
{
    Task<Result<UserSettingsResponseDto>> GetSettingsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<Result<UserSettingsResponseDto>> UpdateThemeAsync(
        Guid currentUserId,
        UpdateThemeRequestDto request,
        CancellationToken cancellationToken = default);

    Task<Result<UserSettingsResponseDto>> UpdateNotificationsAsync(
        Guid currentUserId,
        UpdateNotificationsRequestDto request,
        CancellationToken cancellationToken = default);
}

public interface IApplianceUnitManagementService
{
    Task<Result<AppliancesSummaryResponseDto>> GetAppliancesSummaryAsync(
        Guid homeOwnerId,
        AccountRole callerRole,
        CancellationToken cancellationToken = default);

    Task<Result<ApplianceTypeUnitsResponseDto>> GetUnitsByTypeAsync(
        Guid homeOwnerId,
        AccountRole callerRole,
        string typeKey,
        CancellationToken cancellationToken = default);

    Task<Result<ApplianceUnitDetailDto>> UpdateUnitAsync(
        Guid homeOwnerId,
        AccountRole callerRole,
        Guid unitId,
        UpdateApplianceUnitRequestDto request,
        CancellationToken cancellationToken = default);

    Task<Result<DeleteApplianceUnitResponseDto>> DeleteUnitAsync(
        Guid homeOwnerId,
        AccountRole callerRole,
        Guid unitId,
        CancellationToken cancellationToken = default);
}
