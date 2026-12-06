using System;
using System.Security.Claims;
using PowerSave.Domain.Enums;

namespace Power_Save.Authorization;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var idStr = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("user_id");
        if (Guid.TryParse(idStr, out var id))
        {
            return id;
        }

        throw new UnauthorizedAccessException("المستخدم غير مصرح له.");
    }

    public static Guid GetHomeOwnerId(this ClaimsPrincipal user)
    {
        var homeOwnerStr = user.FindFirstValue("home_owner_id");
        if (Guid.TryParse(homeOwnerStr, out var homeOwnerId))
        {
            return homeOwnerId;
        }

        return user.GetUserId();
    }

    public static AccountRole GetAccountRole(this ClaimsPrincipal user)
    {
        var roleStr = user.FindFirstValue(ClaimTypes.Role) ?? user.FindFirstValue("role");
        if (Enum.TryParse<AccountRole>(roleStr, ignoreCase: true, out var role))
        {
            return role;
        }

        return AccountRole.MainUser;
    }
}
