using System;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PowerSave.Application.Common.Localization;
using PowerSave.Application.DTOs;
using PowerSave.Domain.Enums;

namespace Power_Save.Authorization;

public enum MainUserLockScope
{
    Screen = 1,
    Action = 2
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class MainUserOnlyAttribute : ActionFilterAttribute
{
    private readonly MainUserLockScope _scope;

    public MainUserOnlyAttribute(MainUserLockScope scope = MainUserLockScope.Action)
    {
        _scope = scope;
    }

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var user = context.HttpContext.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            base.OnActionExecuting(context);
            return;
        }

        var accountRoleClaim = user.FindFirstValue("role");
        bool hasRoleClaims = user.FindAll(ClaimTypes.Role).Any() || !string.IsNullOrWhiteSpace(accountRoleClaim);
        bool isMainUser = !hasRoleClaims
            ? user.GetHomeOwnerId() == user.GetUserId()
            : string.Equals(accountRoleClaim, AccountRole.MainUser.ToString(), StringComparison.OrdinalIgnoreCase)
              || user.FindAll(ClaimTypes.Role).Any(c => string.Equals(c.Value, AccountRole.MainUser.ToString(), StringComparison.OrdinalIgnoreCase));

        if (!isMainUser)
        {
            var code = _scope == MainUserLockScope.Screen
                ? AuthErrorCode.ForbiddenMainUserScreen
                : AuthErrorCode.ForbiddenMainUserAction;

            var message = AuthMessages.GetArabicMessage(code);
            context.Result = new ObjectResult(ApiResponse.Fail(message, code.ToString()))
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        base.OnActionExecuting(context);
    }
}
