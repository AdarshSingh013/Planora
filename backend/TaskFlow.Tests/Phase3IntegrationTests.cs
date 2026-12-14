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
using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Dtos.Users;
using TaskFlow.Api.Entities;

namespace TaskFlow.Tests;

public class Phase3IntegrationTests : IAsyncLifetime
{
    private const string TestJwtKey = "TaskFlow-Phase3-Integration-Key-32-Bytes!";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        await SeedInitialUsersAsync(_connection);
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
    public async Task FullPhase3Workflow_EnforcesRoleAndResourceAuthorizationEndToEnd()
    {
        var adminToken = await LoginAsync("admin@tf.local", "AdminPass123!");
        var member1Token = await LoginAsync("member1@tf.local", "UserPass123!");
        var member2Token = await LoginAsync("member2@tf.local", "UserPass123!");

        // 1. Admin lists users and promotes member1 to ProjectManager
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminUsers = await _client.GetFromJsonAsync<PagedResultDto<UserListItemDto>>("/api/users?search=member1");
        Assert.NotNull(adminUsers);
        var promotedUser = Assert.Single(adminUsers.Items);

        var rolePatch = await _client.PatchAsJsonAsync($"/api/users/{promotedUser.Id}/role", new { role = "ProjectManager" });
        Assert.Equal(HttpStatusCode.OK, rolePatch.StatusCode);

        // 2. Team Member cannot access /api/users or change roles
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", member2Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PatchAsJsonAsync($"/api/users/{promotedUser.Id}/role", new { role = "Admin" })).StatusCode);

        // 3. Promoted PM's existing token immediately reflects ProjectManager role via DB-backed check
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", member1Token);
        var pmUsers = await _client.GetFromJsonAsync<PagedResultDto<UserListItemDto>>("/api/users");
        Assert.NotNull(pmUsers);
        Assert.All(pmUsers.Items, u => Assert.Null(u.Role));

        // 4. PM creates a project (becomes manager) and adds member2
        var pmCreate = await _client.PostAsJsonAsync("/api/projects", new
        {
            projectName = "PM Alpha",
            description = "Phase 3 E2E",
            startDate = "2026-12-10",
            endDate = "2026-12-20",
            status = "Active"
        });
        Assert.Equal(HttpStatusCode.Created, pmCreate.StatusCode);
        var pmProject = await pmCreate.Content.ReadFromJsonAsync<ProjectDetailDto>();
        Assert.NotNull(pmProject);
        Assert.Equal(promotedUser.Id, pmProject.ManagerId);

        var member2 = pmUsers.Items.Single(u => u.Email == "member2@tf.local");
        var addMemberResp = await _client.PostAsJsonAsync($"/api/projects/{pmProject.Id}/members", new { userId = member2.Id });
        Assert.Equal(HttpStatusCode.Created, addMemberResp.StatusCode);

        // 5. Admin creates another project without member2; member2 must see only PM Alpha
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminCreate = await _client.PostAsJsonAsync("/api/projects", new
        {
            projectName = "Admin Secret",
            description = "Not for member2",
            startDate = "2026-12-10",
            endDate = "2026-12-22",
            status = "Planning",
            managerId = promotedUser.Id
        });
        Assert.Equal(HttpStatusCode.Created, adminCreate.StatusCode);
        var adminProject = await adminCreate.Content.ReadFromJsonAsync<ProjectDetailDto>();
        Assert.NotNull(adminProject);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", member2Token);
        var member2Projects = await _client.GetFromJsonAsync<PagedResultDto<ProjectSummaryDto>>("/api/projects");
        Assert.NotNull(member2Projects);
        Assert.Single(member2Projects.Items);
        Assert.Equal(pmProject.Id, member2Projects.Items[0].Id);

        // Member2 sees PM Alpha (can't delete -> 403), cannot see Admin Secret (-> 404)
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/projects/{pmProject.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.DeleteAsync($"/api/projects/{pmProject.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{adminProject.Id}")).StatusCode);

        // 6. Admin deactivates member2 -> member2 token immediately rejected (401)
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var deactivateResp = await _client.PatchAsJsonAsync($"/api/users/{member2.Id}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivateResp.StatusCode);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", member2Token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/projects")).StatusCode);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        _client.DefaultRequestHeaders.Authorization = null;
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = email,
            Password = password
        });
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);
        return auth.AccessToken;
    }

    private static async Task SeedInitialUsersAsync(SqliteConnection connection)
    {
        var dbOptions = new DbContextOptionsBuilder<TaskFlowDbContext>().UseSqlite(connection).Options;
        await using var db = new TaskFlowDbContext(dbOptions);
        await db.Database.EnsureCreatedAsync();

        var hasher = new PasswordHasher<User>();
        var now = DateTime.UtcNow;

        var admin = new User { FullName = "Admin", Email = "admin@tf.local", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        admin.PasswordHash = hasher.HashPassword(admin, "AdminPass123!");

        var m1 = new User { FullName = "Member One", Email = "member1@tf.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        m1.PasswordHash = hasher.HashPassword(m1, "UserPass123!");

        var m2 = new User { FullName = "Member Two", Email = "member2@tf.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        m2.PasswordHash = hasher.HashPassword(m2, "UserPass123!");

        db.Users.AddRange(admin, m1, m2);
        await db.SaveChangesAsync();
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
                    ["Jwt:Key"] = TestJwtKey,
                    ["Jwt:Issuer"] = "TaskFlow.Api",
                    ["Jwt:Audience"] = "TaskFlow.Web",
                    ["Jwt:ExpirationMinutes"] = "60",
                    ["RateLimiting:AuthPermitLimit"] = "100",
                    ["RateLimiting:AuthWindowSeconds"] = "60"
                });
            });
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<TaskFlowDbContext>>();
                services.RemoveAll<DbContextOptions<TaskFlowDbContext>>();
                services.AddDbContext<TaskFlowDbContext>(options => options.UseSqlite(connection));
            });
        });
    }
}
