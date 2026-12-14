using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Auth;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;

namespace TaskFlow.Api.Services;

/// <summary>
/// Implements authentication, registration, profile management, and password security rules.
/// </summary>
public sealed class AuthService(
    TaskFlowDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    IJwtTokenService jwtTokenService,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    public async Task<AuthResponseDto> RegisterAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName.Trim();
        if (fullName.Length < 2)
        {
            throw new BadRequestException(
                "Validation failed.",
                new Dictionary<string, string[]>
                {
                    ["fullName"] = ["Full name must be at least 2 characters."]
                });
        }

        ValidatePasswordStrength(request.Password, "password");

        var normalizedEmail = NormalizeEmail(request.Email);

        var emailExists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            throw new ConflictException("An account with this email address already exists.");
        }

        var user = new User
        {
            FullName = fullName,
            Email = normalizedEmail,
            Role = UserRole.TeamMember,
            IsActive = true,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        dbContext.Users.Add(user);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("An account with this email address already exists.");
        }

        logger.LogInformation("Registered new TeamMember account for UserId {UserId}.", user.Id);

        var token = jwtTokenService.GenerateToken(user);
        return new AuthResponseDto(token.AccessToken, token.ExpiresAtUtc, MapToProfile(user));
    }

    public async Task<AuthResponseDto> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);

        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null)
        {
            logger.LogWarning("Failed login attempt for unknown email.");
            throw new UnauthorizedException("Invalid email or password.", "Invalid credentials");
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Failed login attempt due to invalid password for UserId {UserId}.", user.Id);
            throw new UnauthorizedException("Invalid email or password.", "Invalid credentials");
        }

        if (!user.IsActive)
        {
            logger.LogWarning("Blocked login attempt for deactivated UserId {UserId}.", user.Id);
            throw new UnauthorizedException(
                "Your account has been deactivated. Please contact an administrator.",
                "Account deactivated");
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        logger.LogInformation("UserId {UserId} authenticated successfully.", user.Id);

        var token = jwtTokenService.GenerateToken(user);
        return new AuthResponseDto(token.AccessToken, token.ExpiresAtUtc, MapToProfile(user));
    }

    public async Task<UserProfileDto> GetCurrentUserProfileAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireAuthenticatedUserId();

        var profile = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => new UserProfileDto(
                u.Id,
                u.FullName,
                u.Email,
                u.Role.ToString(),
                u.IsActive,
                u.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return profile ?? throw new UnauthorizedException("User session is no longer valid.");
    }

    public async Task<UserProfileDto> UpdateProfileAsync(
        UpdateProfileRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName.Trim();
        if (fullName.Length < 2)
        {
            throw new BadRequestException(
                "Validation failed.",
                new Dictionary<string, string[]>
                {
                    ["fullName"] = ["Full name must be at least 2 characters."]
                });
        }

        var user = await GetTrackedActiveUserAsync(cancellationToken);
        user.FullName = fullName;
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Updated profile for UserId {UserId}.", user.Id);

        return MapToProfile(user);
    }

    public async Task ChangePasswordAsync(
        ChangePasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await GetTrackedActiveUserAsync(cancellationToken);

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword);
        if (verification == PasswordVerificationResult.Failed)
        {
            throw new BadRequestException(
                "Current password is incorrect.",
                new Dictionary<string, string[]>
                {
                    ["currentPassword"] = ["Current password is incorrect."]
                });
        }

        ValidatePasswordStrength(request.NewPassword, "newPassword");

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
        {
            throw new BadRequestException(
                "New password must differ from the current password.",
                new Dictionary<string, string[]>
                {
                    ["newPassword"] = ["New password must be different from your current password."]
                });
        }

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Password changed for UserId {UserId}.", user.Id);
    }

    private int RequireAuthenticatedUserId() =>
        currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

    private async Task<User> GetTrackedActiveUserAsync(CancellationToken cancellationToken)
    {
        var userId = RequireAuthenticatedUserId();
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedException("User session is no longer valid.");
        }

        return user;
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static void ValidatePasswordStrength(string password, string fieldName)
    {
        var issues = new List<string>();

        if (password.Length < 8)
        {
            issues.Add("Password must be at least 8 characters long.");
        }

        if (!password.Any(char.IsUpper))
        {
            issues.Add("Password must include at least one uppercase letter.");
        }

        if (!password.Any(char.IsLower))
        {
            issues.Add("Password must include at least one lowercase letter.");
        }

        if (!password.Any(char.IsDigit))
        {
            issues.Add("Password must include at least one digit.");
        }

        if (issues.Count > 0)
        {
            throw new BadRequestException(
                "Password does not meet complexity requirements.",
                new Dictionary<string, string[]>
                {
                    [fieldName] = [.. issues]
                });
        }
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
