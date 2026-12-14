using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Auth;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Entities;

namespace TaskFlow.Tests;

public class SecurityHardeningTests : IAsyncLifetime
{
    private const string TestJwtKey = "TaskFlow-Phase8-Security-Test-Key-32-Bytes!";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private int _pmId;
    private int _memberId;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        await SeedUsersAsync(_connection);
        _factory = CreateFactory(_connection);
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task DeactivatedUserAndRoleDemotion_AreEnforcedImmediatelyOnExistingJwt()
    {
        var adminToken = await LoginAsync("admin@tf8.local", "AdminPass123!");
        var pmToken = await LoginAsync("pm@tf8.local", "UserPass123!");

        // PM can create a project initially
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pmToken);
        var createBefore = await _client.PostAsJsonAsync("/api/projects", new
        {
            projectName = "Pre-Demotion Project",
            startDate = "2026-12-01",
            endDate = "2026-12-31",
            status = "Active"
        });
        Assert.Equal(HttpStatusCode.Created, createBefore.StatusCode);

        // Admin demotes PM -> TeamMember
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsJsonAsync($"/api/users/{_pmId}/role", new { role = "TeamMember" })).StatusCode);

        // Old PM JWT still works for /api/auth/me but immediately gets 403 on PM endpoints
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pmToken);
        var createAfterDemotion = await _client.PostAsJsonAsync("/api/projects", new
        {
            projectName = "Post-Demotion Project",
            startDate = "2026-12-01",
            endDate = "2026-12-31",
            status = "Active"
        });
        Assert.Equal(HttpStatusCode.Forbidden, createAfterDemotion.StatusCode);

        // Admin deactivates the user -> existing valid JWT immediately gets 401
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsJsonAsync($"/api/users/{_pmId}/status", new { isActive = false })).StatusCode);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pmToken);
        var meAfterDeactivate = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfterDeactivate.StatusCode);
    }

    [Fact]
    public async Task ApiResponses_IncludeSecurityHeaders_AndRejectForgedTokens()
    {
        var healthResp = await _client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);
        Assert.Contains("nosniff", healthResp.Headers.GetValues("X-Content-Type-Options"));
        Assert.Contains("DENY", healthResp.Headers.GetValues("X-Frame-Options"));
        Assert.False(healthResp.Headers.Contains("Server"));

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.jwt.signature");
        var rejected = await _client.GetAsync("/api/projects");
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
    }

    [Fact]
    public void ProductionHost_RejectsMissingJwtKey()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = string.Empty,
                    ["Jwt:Key"] = "too-short"
                });
            });
        });

        Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponseDto>();
        return auth!.AccessToken;
    }

    private async Task SeedUsersAsync(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new TaskFlowDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var hasher = new PasswordHasher<User>();
        var now = DateTime.UtcNow;

        var admin = new User { FullName = "Admin", Email = "admin@tf8.local", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        admin.PasswordHash = hasher.HashPassword(admin, "AdminPass123!");

        var pm = new User { FullName = "PM", Email = "pm@tf8.local", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        pm.PasswordHash = hasher.HashPassword(pm, "UserPass123!");

        var member = new User { FullName = "Member", Email = "member@tf8.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        member.PasswordHash = hasher.HashPassword(member, "UserPass123!");

        db.Users.AddRange(admin, pm, member);
        await db.SaveChangesAsync();

        _pmId = pm.Id;
        _memberId = member.Id;
        _ = _memberId;
    }

    private static WebApplicationFactory<Program> CreateFactory(SqliteConnection connection)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = "DataSource=:memory:",
                    ["Jwt:Key"] = TestJwtKey,
                    ["Jwt:Issuer"] = "TaskFlow.Api",
                    ["Jwt:Audience"] = "TaskFlow.Web",
                    ["Jwt:ExpirationMinutes"] = "60",
                    ["Cors:AllowedOrigins:0"] = "http://localhost:4200"
                });
            });

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<TaskFlowDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TaskFlowDbContext>>();
                services.AddDbContext<TaskFlowDbContext>(options => options.UseSqlite(connection));
            });
        });
    }
}
