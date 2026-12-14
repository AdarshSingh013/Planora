using TaskFlow.Api.Dtos.Auth;

namespace TaskFlow.Api.Services;

/// <summary>
/// Application service handling registration, authentication, profile updates, and password changes.
/// </summary>
public interface IAuthService
{
    Task<AuthResponseDto> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken = default);

    Task<AuthResponseDto> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default);

    Task<UserProfileDto> GetCurrentUserProfileAsync(CancellationToken cancellationToken = default);

    Task<UserProfileDto> UpdateProfileAsync(UpdateProfileRequestDto request, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(ChangePasswordRequestDto request, CancellationToken cancellationToken = default);
}
