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
[Route("api/dashboard")]
[Authorize]
[Produces("application/json")]
public class DashboardController : ControllerBase
{
    private readonly IDashboardCalculationService _calculationService;
    private readonly IDashboardQueryService _dashboardQueryService;
    private readonly ITierCalculationService _tierCalculationService;

    public DashboardController(
        IDashboardCalculationService calculationService,
        IDashboardQueryService dashboardQueryService,
        ITierCalculationService tierCalculationService)
    {
        _calculationService = calculationService;
        _dashboardQueryService = dashboardQueryService;
        _tierCalculationService = tierCalculationService;
    }

    /// <summary>
    /// Poll the real background dashboard calculation progress across the 3 preparation steps.
    /// </summary>
    [HttpGet("calculation-status")]
    [ProducesResponseType(typeof(ApiResponse<CalculationStatusResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCalculationStatus(CancellationToken cancellationToken)
    {
        var homeOwnerId = User.GetHomeOwnerId();
        var result = await _calculationService.GetCalculationStatusAsync(homeOwnerId, cancellationToken);
        return Ok(ApiResponse<CalculationStatusResponseDto>.Ok(result.Data!));
    }

    /// <summary>
    /// Retry preparing the dashboard snapshot if calculation failed.
    /// </summary>
    [HttpPost("calculation-retry")]
    [MainUserOnly(MainUserLockScope.Action)]
    [ProducesResponseType(typeof(ApiResponse<CalculationStatusResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RetryCalculation(CancellationToken cancellationToken)
    {
        var homeOwnerId = User.GetHomeOwnerId();
        var result = await _calculationService.RetryCalculationAsync(homeOwnerId, cancellationToken);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<CalculationStatusResponseDto>.Ok(result.Data!, result.Message));
    }

    /// <summary>
    /// Retrieve the pre-computed dashboard summary, tier progress, top 5 appliances, monthly comparison, warnings, and user header.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<DashboardResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetDashboard(
        [FromQuery] int? month,
        [FromQuery] int? year,
        CancellationToken cancellationToken)
    {
        var currentUserId = User.GetUserId();
        var homeOwnerId = User.GetHomeOwnerId();

        var result = await _dashboardQueryService.GetDashboardAsync(
            currentUserId,
            homeOwnerId,
            month,
            year,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<DashboardResponseDto>.Ok(result.Data!));
    }

    /// <summary>
    /// Retrieve official Egyptian residential electricity 7-tier tariff metadata for tooltips.
    /// </summary>
    [HttpGet("tier-rates")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<TierReferenceDto>>), StatusCodes.Status200OK)]
    public IActionResult GetTierRates()
    {
        var tiers = _tierCalculationService.GetAllTiers();
        return Ok(ApiResponse<IReadOnlyList<TierReferenceDto>>.Ok(tiers));
    }
}
