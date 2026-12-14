using TaskFlow.Api.Entities;

namespace TaskFlow.Api.Services;

public sealed record GeneratedJwtToken(string AccessToken, DateTime ExpiresAtUtc);

/// <summary>
/// Generates signed JWT access tokens for authenticated users.
/// </summary>
public interface IJwtTokenService
{
    GeneratedJwtToken GenerateToken(User user);
}
