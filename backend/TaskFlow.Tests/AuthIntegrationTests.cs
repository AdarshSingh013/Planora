using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Auth;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Services;

namespace TaskFlow.Tests;

public class AuthIntegrationTests : IAsyncLifetime
{
    private const string TestJwtKey = "TaskFlow-Integration-Signing-Key-32-Bytes!";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        await EnsureSchemaAsync(_connection);
        _factory = CreateFactory(_connection, authPermitLimit: 100);
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ProtectedEndpoints_ReturnUnauthorized_WithoutToken()
    {
        var meResponse = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meResponse.StatusCode);

        var updateResponse = await _client.PutAsJsonAsync("/api/auth/me", new UpdateProfileRequestDto { FullName = "Hacker" });
        Assert.Equal(HttpStatusCode.Unauthorized, updateResponse.StatusCode);

        var passwordResponse = await _client.PutAsJsonAsync(
            "/api/auth/me/password",
            new ChangePasswordRequestDto { CurrentPassword = "a", NewPassword = "NewPassword1!" });
        Assert.Equal(HttpStatusCode.Unauthorized, passwordResponse.StatusCode);
    }

    [Fact]
    public async Task ExpiredToken_IsRejectedWithUnauthorized()
    {
        var pastTime = new FixedTimeProvider(DateTimeOffset.UtcNow.AddHours(-2));
        var tokenService = new JwtTokenService(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions
            {
                Key = TestJwtKey,
                Issuer = "TaskFlow.Api",
                Audience = "TaskFlow.Web",
                ExpirationMinutes = 60
            }),
            pastTime);

        var expiredToken = tokenService.GenerateToken(new User
        {
            Id = 1,
            FullName = "Expired User",
            Email = "expired@taskflow.local",
            Role = UserRole.TeamMember
        });

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", expiredToken.AccessToken);

        var response = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_AlwaysAssignsTeamMember_RejectsDuplicateEmail_AndNeverExposesPasswordHash()
    {
        var rawPayload = new
        {
            fullName = "Public User",
            email = "public@taskflow.local",
            password = "Password123!",
            role = "Admin"
        };

        var registerResponse = await _client.PostAsJsonAsync("/api/auth/register", rawPayload);
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var rawBody = await registerResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", rawBody, StringComparison.OrdinalIgnoreCase);

        var auth = await registerResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);
        Assert.Equal("TeamMember", auth.User.Role);

        var duplicateResponse = await _client.PostAsJsonAsync("/api/auth/register", rawPayload);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task DeactivatedUser_CannotLogin_AndExistingTokenIsRejected()
    {
        var registerResponse = await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            FullName = "Toggle User",
            Email = "toggle@taskflow.local",
            Password = "Password123!"
        });
        var auth = await registerResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var beforeDeactivate = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, beforeDeactivate.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaskFlowDbContext>();
            var user = await db.Users.SingleAsync(u => u.Id == auth.User.Id);
            user.IsActive = false;
            await db.SaveChangesAsync();
        }

        var afterDeactivate = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterDeactivate.StatusCode);

        _client.DefaultRequestHeaders.Authorization = null;
        var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = "toggle@taskflow.local",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, loginResponse.StatusCode);
    }

    [Fact]
    public async Task RoleBasedAuthorization_UsesLiveDatabaseRoleInsteadOfStaleJwtClaim()
    {
        var registerResponse = await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            FullName = "Promoted User",
            Email = "promoted@taskflow.local",
            Password = "Password123!"
        });
        var auth = await registerResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);

        // Token was issued with TeamMember claim; AdminOnly route must reject it initially.
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var forbiddenResponse = await _client.GetAsync("/api/test-admin-only");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResponse.StatusCode);

        // Promote user in DB without re-issuing JWT; OnTokenValidated must read fresh Admin role.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaskFlowDbContext>();
            var user = await db.Users.SingleAsync(u => u.Id == auth.User.Id);
            user.Role = UserRole.Admin;
            await db.SaveChangesAsync();
        }

        var allowedResponse = await _client.GetAsync("/api/test-admin-only");
        Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
    }

    [Fact]
    public async Task ProfileAndPasswordFlow_WorksEndToEnd()
    {
        var registerResponse = await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            FullName = "Flow User",
            Email = "flow@taskflow.local",
            Password = "Password123!"
        });
        var auth = await registerResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var getMe = await _client.GetFromJsonAsync<UserProfileDto>("/api/auth/me");
        Assert.NotNull(getMe);
        Assert.Equal("Flow User", getMe.FullName);

        var putMe = await _client.PutAsJsonAsync("/api/auth/me", new UpdateProfileRequestDto
        {
            FullName = "Flow User Updated"
        });
        Assert.Equal(HttpStatusCode.OK, putMe.StatusCode);
        var updatedProfile = await putMe.Content.ReadFromJsonAsync<UserProfileDto>();
        Assert.NotNull(updatedProfile);
        Assert.Equal("Flow User Updated", updatedProfile.FullName);

        var invalidPasswordChange = await _client.PutAsJsonAsync("/api/auth/me/password", new ChangePasswordRequestDto
        {
            CurrentPassword = "WrongPassword1!",
            NewPassword = "NewPassword456!"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPasswordChange.StatusCode);

        var validPasswordChange = await _client.PutAsJsonAsync("/api/auth/me/password", new ChangePasswordRequestDto
        {
            CurrentPassword = "Password123!",
            NewPassword = "NewPassword456!"
        });
        Assert.Equal(HttpStatusCode.NoContent, validPasswordChange.StatusCode);

        _client.DefaultRequestHeaders.Authorization = null;
        var loginNew = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = "flow@taskflow.local",
            Password = "NewPassword456!"
        });
        Assert.Equal(HttpStatusCode.OK, loginNew.StatusCode);
    }

    [Fact]
    public async Task AuthEndpoints_EnforceRateLimiting()
    {
        await using var limitedConnection = new SqliteConnection("DataSource=:memory:");
        await limitedConnection.OpenAsync();
        await EnsureSchemaAsync(limitedConnection);
        using var limitedFactory = CreateFactory(limitedConnection, authPermitLimit: 2);
        using var client = limitedFactory.CreateClient();

        var payload = new LoginRequestDto { Email = "missing@taskflow.local", Password = "Password123!" };

        var first = await client.PostAsJsonAsync("/api/auth/login", payload);
        var second = await client.PostAsJsonAsync("/api/auth/login", payload);
        var third = await client.PostAsJsonAsync("/api/auth/login", payload);

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    private static async Task EnsureSchemaAsync(SqliteConnection connection)
    {
        var dbOptions = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new TaskFlowDbContext(dbOptions);
        await db.Database.EnsureCreatedAsync();
    }

    private static WebApplicationFactory<Program> CreateFactory(SqliteConnection connection, int authPermitLimit)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = TestJwtKey,
                    ["Jwt:Issuer"] = "TaskFlow.Api",
                    ["Jwt:Audience"] = "TaskFlow.Web",
                    ["Jwt:ExpirationMinutes"] = "60",
                    ["RateLimiting:AuthPermitLimit"] = authPermitLimit.ToString(),
                    ["RateLimiting:AuthWindowSeconds"] = "60"
                });
            });
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<TaskFlowDbContext>>();
                services.RemoveAll<DbContextOptions<TaskFlowDbContext>>();
                services.AddDbContext<TaskFlowDbContext>(options => options.UseSqlite(connection));
                services.AddControllers().AddApplicationPart(typeof(TestAuthPolicyController).Assembly);
            });
        });
    }
}

[ApiController]
public sealed class TestAuthPolicyController : ControllerBase
{
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    [HttpGet("/api/test-admin-only")]
    public IActionResult AdminOnly() => Ok(new { status = "ok" });
}

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}
