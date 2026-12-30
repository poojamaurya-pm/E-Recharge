using System.Security.Claims;
using E_Recharge.Exceptions;
using Microsoft.AspNetCore.Http;

namespace E_Recharge.Helpers;

/// <summary>
/// Common helper to read the logged-in user's id and role from the current request's JWT claims.
/// Registered as Scoped so controllers and services can both use it.
/// </summary>
public class CurrentUserHelper(IHttpContextAccessor httpContextAccessor)
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    /// <summary>Returns the logged-in Users.Id from the "sub" claim (mapped to NameIdentifier).</summary>
    public int GetLoggedInUserId()
    {
        string? userId = User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userId, out int id))
            throw new UnauthorizedException("User id is missing from the access token.");
        return id;
    }

    /// <summary>True when the token carries the lowercase "admin" role claim.</summary>
    public bool IsAdmin() => User?.IsInRole("admin") ?? false;
}
