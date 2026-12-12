using System;
using System.Collections.Generic;
using System.Security.Claims;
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
[Route("api/appliances")]
[Authorize]
public class AppliancesController : ControllerBase
{
    private readonly IApplianceService _applianceService;
    private readonly IApplianceModelService _modelService;
    private readonly IApplianceUnitManagementService _unitManagementService;
    private readonly IDeviceQuestionService _questionService;

    public AppliancesController(
        IApplianceService applianceService,
        IApplianceModelService modelService,
        IApplianceUnitManagementService unitManagementService,
        IDeviceQuestionService questionService)
    {
        _applianceService = applianceService;
        _modelService = modelService;
        _unitManagementService = unitManagementService;
        _questionService = questionService;
    }

    private Guid GetAuthenticatedUserId()
    {
        return User.GetHomeOwnerId();
    }

    [HttpGet("categories")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ApplianceCategoryResponseDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCategories()
    {
        var result = await _applianceService.GetCategoriesWithAppliancesAsync();
        return Ok(ApiResponse<IReadOnlyList<ApplianceCategoryResponseDto>>.Ok(result.Data!));
    }

    [HttpGet("by-category/{categoryId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ApplianceCatalogResponseDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByCategory(Guid categoryId)
    {
        var result = await _applianceService.GetAppliancesByCategoryAsync(categoryId);
        return Ok(ApiResponse<IReadOnlyList<ApplianceCatalogResponseDto>>.Ok(result.Data!));
    }

    [HttpGet("my-appliances")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<UserApplianceResponseDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyAppliances()
    {
        var userId = GetAuthenticatedUserId();
        var result = await _applianceService.GetUserAppliancesAsync(userId);
        return Ok(ApiResponse<IReadOnlyList<UserApplianceResponseDto>>.Ok(result.Data!));
    }

    [HttpPost("selections")]
    [MainUserOnly(MainUserLockScope.Action)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<UserApplianceResponseDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SaveSelections([FromBody] SaveAppliancesRequestDto request)
    {
        var userId = GetAuthenticatedUserId();
        var result = await _applianceService.SaveApplianceSelectionsAsync(userId, request);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }
        return Ok(ApiResponse<IReadOnlyList<UserApplianceResponseDto>>.Ok(result.Data!, "تم تحويل وحفظ الأجهزة كوحدات مستقلة بنجاح."));
    }

    [HttpPost("custom")]
    [MainUserOnly(MainUserLockScope.Action)]
    [ProducesResponseType(typeof(ApiResponse<UserApplianceResponseDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AddCustom([FromBody] ApplianceSelectionItemDto customAppliance)
    {
        var userId = GetAuthenticatedUserId();
        var result = await _applianceService.AddCustomApplianceAsync(userId, customAppliance);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }
        return StatusCode(StatusCodes.Status201Created, ApiResponse<UserApplianceResponseDto>.Ok(result.Data!, result.Message));
    }

    [HttpDelete("{userApplianceId:guid}")]
    [MainUserOnly(MainUserLockScope.Action)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveAppliance(Guid userApplianceId)
    {
        var userId = GetAuthenticatedUserId();
        var result = await _applianceService.RemoveUserApplianceAsync(userId, userApplianceId);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }
        return Ok(ApiResponse.Ok(result.Message));
    }

    [HttpDelete("all")]
    [MainUserOnly(MainUserLockScope.Action)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveAll()
    {
        var userId = GetAuthenticatedUserId();
        var result = await _applianceService.RemoveAllUserAppliancesAsync(userId);
        return Ok(ApiResponse.Ok(result.Message));
    }

    [HttpGet("model-sensitive")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ApplianceCatalogResponseDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetModelSensitive()
    {
        var result = await _modelService.GetModelSensitiveAppliancesAsync();
        return Ok(ApiResponse<IReadOnlyList<ApplianceCatalogResponseDto>>.Ok(result.Data!));
    }

    [HttpGet("models/{applianceCatalogId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ApplianceModelResponseDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetModels(Guid applianceCatalogId)
    {
        var result = await _modelService.GetModelsForApplianceAsync(applianceCatalogId);
        return Ok(ApiResponse<IReadOnlyList<ApplianceModelResponseDto>>.Ok(result.Data!));
    }

    [HttpGet("models/search")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ApplianceModelResponseDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SearchModels([FromQuery] string? q)
    {
        var result = await _modelService.SearchModelsAsync(q ?? string.Empty);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<IReadOnlyList<ApplianceModelResponseDto>>.Ok(result.Data!));
    }

    [HttpPost("models/selections")]
    [MainUserOnly(MainUserLockScope.Action)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<UserApplianceResponseDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SaveModelSelections([FromBody] SaveApplianceModelsRequestDto request)
    {
        var userId = GetAuthenticatedUserId();
        var result = await _modelService.SaveModelSelectionsAsync(userId, request);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }
        return Ok(ApiResponse<IReadOnlyList<UserApplianceResponseDto>>.Ok(result.Data!, result.Message));
    }

    /// <summary>
    /// Retrieve total registered appliances and grouped appliance types with unit counts and consumption shares (AC-5.1).
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(ApiResponse<AppliancesSummaryResponseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAppliancesSummary(CancellationToken cancellationToken)
    {
        var result = await _unitManagementService.GetAppliancesSummaryAsync(
            User.GetHomeOwnerId(),
            User.GetAccountRole(),
            cancellationToken);
        return Ok(ApiResponse<AppliancesSummaryResponseDto>.Ok(result.Data!));
    }

    /// <summary>
    /// Retrieve individual units for a given appliance type key (catalog GUID or custom:{name}) (AC-5.2).
    /// </summary>
    [HttpGet("types/{typeKey}/units")]
    [ProducesResponseType(typeof(ApiResponse<ApplianceTypeUnitsResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUnitsByType(string typeKey, CancellationToken cancellationToken)
    {
        var result = await _unitManagementService.GetUnitsByTypeAsync(
            User.GetHomeOwnerId(),
            User.GetAccountRole(),
            typeKey,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<ApplianceTypeUnitsResponseDto>.Ok(result.Data!));
    }

    /// <summary>
    /// Update an appliance unit (MainUser: ModelId, IsOn, RecordedOperatingHours; FamilyMember: IsOn & RecordedOperatingHours only) and recalculate dashboard (AC-5.3, AC-2.6).
    /// </summary>
    [HttpPut("units/{unitId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<ApplianceUnitDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUnit(
        Guid unitId,
        [FromBody] UpdateApplianceUnitRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _unitManagementService.UpdateUnitAsync(
            User.GetHomeOwnerId(),
            User.GetAccountRole(),
            unitId,
            request,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<ApplianceUnitDetailDto>.Ok(result.Data!, result.Message));
    }

    /// <summary>
    /// Delete an appliance unit (MainUser only), return next unit ID or mark type removed, and recalculate dashboard (AC-5.4, AC-2.6).
    /// </summary>
    [HttpDelete("units/{unitId:guid}")]
    [MainUserOnly(MainUserLockScope.Action)]
    [ProducesResponseType(typeof(ApiResponse<DeleteApplianceUnitResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUnit(Guid unitId, CancellationToken cancellationToken)
    {
        var result = await _unitManagementService.DeleteUnitAsync(
            User.GetHomeOwnerId(),
            User.GetAccountRole(),
            unitId,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<DeleteApplianceUnitResponseDto>.Ok(result.Data!, result.Message));
    }

    /// <summary>
    /// Retrieve device-specific onboarding/usage questions (optionally filtered by deviceCode, e.g. D003).
    /// </summary>
    [HttpGet("questions")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<DeviceQuestionsGroupDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetQuestions([FromQuery] string? deviceCode, CancellationToken cancellationToken)
    {
        var result = await _questionService.GetQuestionsAsync(deviceCode, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<DeviceQuestionsGroupDto>>.Ok(result.Data!));
    }

    /// <summary>
    /// Retrieve saved device question answers for a specific appliance unit.
    /// </summary>
    [HttpGet("units/{unitId:guid}/answers")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<UnitAnswerItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUnitAnswers(Guid unitId, CancellationToken cancellationToken)
    {
        var result = await _questionService.GetUnitAnswersAsync(User.GetHomeOwnerId(), unitId, cancellationToken);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<IReadOnlyList<UnitAnswerItemDto>>.Ok(result.Data!));
    }

    /// <summary>
    /// Save device question answers for a unit and apply temporary kWh consumption adjustments.
    /// </summary>
    [HttpPost("units/{unitId:guid}/answers")]
    [ProducesResponseType(typeof(ApiResponse<SaveUnitAnswersResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SaveUnitAnswers(
        Guid unitId,
        [FromBody] SaveUnitAnswersRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _questionService.SaveUnitAnswersAsync(
            User.GetHomeOwnerId(),
            unitId,
            request,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<SaveUnitAnswersResponseDto>.Ok(result.Data!, "تم حفظ إجابات الجهاز وتحديث الاستهلاك التقديري بنجاح."));
    }
}
