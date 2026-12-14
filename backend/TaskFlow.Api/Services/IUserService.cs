using TaskFlow.Api.Dtos.Auth;
using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Users;

namespace TaskFlow.Api.Services;

/// <summary>
/// Application service for user directory listing, role updates, and account status management.
/// </summary>
public interface IUserService
{
    Task<PagedResultDto<UserListItemDto>> GetUsersAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<UserProfileDto> UpdateRoleAsync(
        int userId,
        UpdateUserRoleRequestDto request,
        CancellationToken cancellationToken = default);

    Task<UserProfileDto> UpdateStatusAsync(
        int userId,
        UpdateUserStatusRequestDto request,
        CancellationToken cancellationToken = default);
}
