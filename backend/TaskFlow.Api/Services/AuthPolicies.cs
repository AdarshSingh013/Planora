using TaskFlow.Api.Entities;

namespace TaskFlow.Api.Services;

/// <summary>
/// Named authorization policy constants for role-based access control.
/// </summary>
public static class AuthPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string ProjectManagerOrAdmin = "ProjectManagerOrAdmin";
    public const string AuthenticatedUser = "AuthenticatedUser";

    public static readonly string[] AllRoles =
    [
        nameof(UserRole.Admin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.TeamMember)
    ];
}
