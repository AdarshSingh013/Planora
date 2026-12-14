using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Auth;
using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Users;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;

namespace TaskFlow.Api.Services;

/// <summary>
/// Implements role-scoped user directory search, role assignments, and account activation.
/// </summary>
public sealed class UserService(
    TaskFlowDbContext dbContext,
    ICurrentUser currentUser,
    ILogger<UserService> logger) : IUserService
{
    private const int MaxPageSize = 100;

    public async Task<PagedResultDto<UserListItemDto>> GetUsersAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var role = currentUser.Role ?? throw new UnauthorizedException();
        if (role != UserRole.Admin && role != UserRole.ProjectManager)
        {
            throw new ForbiddenException("Only Admins and Project Managers can view the user directory.");
        }

        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = dbContext.Users.AsNoTracking();

        if (role == UserRole.ProjectManager)
        {
            query = query.Where(u => u.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(term) ||
                u.Email.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var orderedQuery = query
            .OrderBy(u => u.FullName)
            .ThenBy(u => u.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize);

        List<UserListItemDto> items = role == UserRole.Admin
            ? await orderedQuery
                .Select(u => new UserListItemDto(
                    u.Id,
                    u.FullName,
                    u.Email,
                    u.Role.ToString(),
                    u.IsActive,
                    u.CreatedAt))
                .ToListAsync(cancellationToken)
            : await orderedQuery
                .Select(u => new UserListItemDto(
                    u.Id,
                    u.FullName,
                    u.Email,
                    null,
                    null,
                    null))
                .ToListAsync(cancellationToken);

        return new PagedResultDto<UserListItemDto>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    public async Task<UserProfileDto> UpdateRoleAsync(
        int userId,
        UpdateUserRoleRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        if (userId <= 0)
        {
            throw new NotFoundException($"User {userId} was not found.");
        }

        if (userId == currentUser.UserId)
        {
            throw new BadRequestException(
                "You cannot modify your own role.",
                new Dictionary<string, string[]>
                {
                    ["role"] = ["Administrators cannot modify their own role."]
                });
        }

        if (!TryParseRole(request.Role, out var newRole))
        {
            throw new BadRequestException(
                "Invalid role specified.",
                new Dictionary<string, string[]>
                {
                    ["role"] = ["Role must be Admin, ProjectManager, or TeamMember."]
                });
        }

        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException($"User {userId} was not found.");

        user.Role = newRole;
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Admin UserId {AdminId} updated role of UserId {TargetUserId} to {Role}.",
            currentUser.UserId,
            userId,
            newRole);

        return MapToProfile(user);
    }

    public async Task<UserProfileDto> UpdateStatusAsync(
        int userId,
        UpdateUserStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        if (userId <= 0)
        {
            throw new NotFoundException($"User {userId} was not found.");
        }

        if (!request.IsActive.HasValue)
        {
            throw new BadRequestException(
                "Validation failed.",
                new Dictionary<string, string[]>
                {
                    ["isActive"] = ["Account status is required."]
                });
        }

        if (userId == currentUser.UserId && !request.IsActive.Value)
        {
            throw new BadRequestException(
                "You cannot deactivate your own account.",
                new Dictionary<string, string[]>
                {
                    ["isActive"] = ["Administrators cannot deactivate their own account."]
                });
        }

        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException($"User {userId} was not found.");

        user.IsActive = request.IsActive.Value;
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Admin UserId {AdminId} set IsActive={IsActive} for UserId {TargetUserId}.",
            currentUser.UserId,
            user.IsActive,
            userId);

        return MapToProfile(user);
    }

    private void EnsureAdmin()
    {
        if (currentUser.Role != UserRole.Admin)
        {
            throw new ForbiddenException("Only Administrators can perform user administration actions.");
        }
    }

    private static bool TryParseRole(string? rawRole, out UserRole role)
    {
        if (!string.IsNullOrWhiteSpace(rawRole) &&
            !int.TryParse(rawRole, out _) &&
            Enum.TryParse(rawRole.Trim(), ignoreCase: true, out role) &&
            Enum.IsDefined(role))
        {
            return true;
        }

        role = default;
        return false;
    }

    private static UserProfileDto MapToProfile(User user) =>
        new(
            user.Id,
            user.FullName,
            user.Email,
            user.Role.ToString(),
            user.IsActive,
            user.CreatedAt);
}
