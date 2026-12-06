using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Power_Save.Authorization;
using PowerSave.Application.DTOs;
using PowerSave.Application.Interfaces;

namespace Power_Save.Controllers;

[ApiController]
[Route("api/family-members")]
[Authorize]
[MainUserOnly(MainUserLockScope.Screen)]
[Produces("application/json")]
public class FamilyMembersController : ControllerBase
{
    private readonly IFamilyMemberService _familyMemberService;

    public FamilyMembersController(IFamilyMemberService familyMemberService)
    {
        _familyMemberService = familyMemberService;
    }

    /// <summary>
    /// Retrieve all family member sub-accounts linked to the authenticated main user.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<FamilyMemberResponseDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetFamilyMembers(CancellationToken cancellationToken)
    {
        var result = await _familyMemberService.GetFamilyMembersAsync(User.GetUserId(), cancellationToken);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<IReadOnlyList<FamilyMemberResponseDto>>.Ok(result.Data!));
    }

    /// <summary>
    /// Create a family member sub-account linked to the main user.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<FamilyMemberResponseDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateFamilyMember(
        [FromBody] CreateFamilyMemberRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _familyMemberService.CreateFamilyMemberAsync(User.GetUserId(), request, cancellationToken);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return StatusCode(StatusCodes.Status201Created, ApiResponse<FamilyMemberResponseDto>.Ok(result.Data!, result.Message));
    }

    /// <summary>
    /// Reset a family member sub-account's password immediately and revoke old sessions.
    /// </summary>
    [HttpPut("{memberId:guid}/password")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(
        Guid memberId,
        [FromBody] ResetFamilyMemberPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _familyMemberService.ResetPasswordAsync(User.GetUserId(), memberId, request, cancellationToken);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse.Ok(result.Message));
    }

    /// <summary>
    /// Permanently delete a family member sub-account and invalidate all active tokens immediately.
    /// </summary>
    [HttpDelete("{memberId:guid}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteFamilyMember(Guid memberId, CancellationToken cancellationToken)
    {
        var result = await _familyMemberService.DeleteFamilyMemberAsync(User.GetUserId(), memberId, cancellationToken);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse.Ok(result.Message));
    }
}
