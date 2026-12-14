using TaskFlow.Api.Entities;

namespace TaskFlow.Api.Services;

/// <summary>
/// Abstraction representing the authenticated user for the current request.
/// </summary>
public interface ICurrentUser
{
    int? UserId { get; }

    string? Email { get; }

    UserRole? Role { get; }

    bool IsAuthenticated { get; }
}
