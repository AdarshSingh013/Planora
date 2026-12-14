using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Services;

namespace TaskFlow.Tests;

public class JwtTokenServiceTests
{
    private const string SigningKey = "TaskFlow-Unit-Test-Signing-Key-32-Bytes!";

    [Fact]
    public void GenerateToken_IncludesExpectedClaimsAndSixtyMinuteExpiration()
    {
        var fixedNow = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
        var options = Options.Create(new JwtOptions
        {
            Key = SigningKey,
            Issuer = "TaskFlow.Api",
            Audience = "TaskFlow.Web",
            ExpirationMinutes = 60
        });

        var service = new JwtTokenService(options, new FixedTimeProvider(fixedNow));
        var user = new User
        {
            Id = 42,
            FullName = "Jane Admin",
            Email = "jane@taskflow.local",
            Role = UserRole.Admin
        };

        var generated = service.GenerateToken(user);

        Assert.Equal(fixedNow.UtcDateTime.AddMinutes(60), generated.ExpiresAtUtc);

        var handler = new JwtSecurityTokenHandler();
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "TaskFlow.Api",
            ValidateAudience = true,
            ValidAudience = "TaskFlow.Web",
            ValidateLifetime = false,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey))
        };

        var principal = handler.ValidateToken(generated.AccessToken, validationParameters, out var validatedToken);
        Assert.NotNull(validatedToken);
        Assert.Equal("42", principal.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("Admin", principal.FindFirstValue(ClaimTypes.Role));
        Assert.Equal("jane@taskflow.local", principal.FindFirstValue(ClaimTypes.Email));
    }

    [Fact]
    public void GenerateToken_Throws_WhenSigningKeyIsTooShort()
    {
        var service = new JwtTokenService(
            Options.Create(new JwtOptions { Key = "too-short" }),
            TimeProvider.System);

        Assert.Throws<InvalidOperationException>(() =>
            service.GenerateToken(new User { Id = 1, Email = "a@b.com", FullName = "A" }));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
