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
[Route("api/settings")]
[Authorize]
[Produces("application/json")]
public class SettingsController : ControllerBase
{
    private readonly ISettingsService _settingsService;

    public SettingsController(ISettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    /// <summary>
    /// Retrieve individual settings (Light/Dark theme and Notifications switch) for the logged-in account only.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<UserSettingsResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken)
    {
        var result = await _settingsService.GetSettingsAsync(User.GetUserId(), cancellationToken);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<UserSettingsResponseDto>.Ok(result.Data!));
    }

    /// <summary>
    /// Switch between Light and Dark mode for the current logged-in account only.
    /// </summary>
    [HttpPut("theme")]
    [ProducesResponseType(typeof(ApiResponse<UserSettingsResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateTheme(
        [FromBody] UpdateThemeRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _settingsService.UpdateThemeAsync(User.GetUserId(), request, cancellationToken);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<UserSettingsResponseDto>.Ok(result.Data!, result.Message));
    }

    /// <summary>
    /// Turn notifications On or Off for the current logged-in account only.
    /// </summary>
    [HttpPut("notifications")]
    [ProducesResponseType(typeof(ApiResponse<UserSettingsResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateNotifications(
        [FromBody] UpdateNotificationsRequestDto request,
        CancellationToken cancellationToken)
    {
        var result = await _settingsService.UpdateNotificationsAsync(User.GetUserId(), request, cancellationToken);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, ApiResponse.Fail(result.Message, result.ErrorCode.ToString()));
        }

        return Ok(ApiResponse<UserSettingsResponseDto>.Ok(result.Data!, result.Message));
    }
}
