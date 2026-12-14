using System.Security.Claims;
using TaskFlow.Api.Entities;

namespace TaskFlow.Api.Services;

/// <summary>
/// Reads authenticated user identity from the current <see cref="HttpContext"/> claims principal.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public int? UserId
    {
        get
        {
            var rawId = Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(rawId, out var id) ? id : null;
        }
    }

    public string? Email => Principal?.FindFirstValue(ClaimTypes.Email);

    public UserRole? Role
    {
        get
        {
            var rawRole = Principal?.FindFirstValue(ClaimTypes.Role);
            return Enum.TryParse<UserRole>(rawRole, out var role) ? role : null;
        }
    }
}
