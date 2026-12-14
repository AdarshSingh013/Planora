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
using TaskFlow.Api.Dtos.Tasks;
using TaskFlow.Api.Entities;

namespace TaskFlow.Tests;

public class Phase4IntegrationTests : IAsyncLifetime
{
    private const string TestJwtKey = "TaskFlow-Phase4-Integration-Key-32-Bytes!";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private int _pm1Id;
    private int _pm2Id;
    private int _member1Id;
    private int _member2Id;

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
    public async Task FullPhase4Workflow_EnforcesPermissionsFilteringAndPersistence()
    {
        var adminToken = await LoginAsync("admin@tf4.local", "AdminPass123!");
        var pm1Token = await LoginAsync("pm1@tf4.local", "UserPass123!");
        var pm2Token = await LoginAsync("pm2@tf4.local", "UserPass123!");
        var m1Token = await LoginAsync("m1@tf4.local", "UserPass123!");
        var m2Token = await LoginAsync("m2@tf4.local", "UserPass123!");

        // 1. Admin creates Project 1 managed by PM1 and adds Member1 & PM2 (joined-only)
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var proj1Resp = await _client.PostAsJsonAsync("/api/projects", new
        {
            projectName = "Phase 4 Alpha",
            description = "Task management test project",
            startDate = "2026-12-01",
            endDate = "2026-12-31",
            status = "Active",
            managerId = _pm1Id
        });
        Assert.Equal(HttpStatusCode.Created, proj1Resp.StatusCode);
        var proj1 = await proj1Resp.Content.ReadFromJsonAsync<ProjectDetailDto>();
        Assert.NotNull(proj1);

        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync($"/api/projects/{proj1.Id}/members", new { userId = _member1Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync($"/api/projects/{proj1.Id}/members", new { userId = _pm2Id })).StatusCode);

        // 2. Admin creates a task assigned to Member1 and updates priority/dueDate/status
        var adminTaskResp = await _client.PostAsJsonAsync("/api/tasks", new
        {
            title = "Setup Pipeline",
            description = "Configure CI",
            projectId = proj1.Id,
            assignedTo = _member1Id,
            priority = "High",
            dueDate = "2026-12-20"
        });
        Assert.Equal(HttpStatusCode.Created, adminTaskResp.StatusCode);
        var adminTask = await adminTaskResp.Content.ReadFromJsonAsync<TaskDetailDto>();
        Assert.NotNull(adminTask);
        Assert.Equal("ToDo", adminTask.Status);

        var editResp = await _client.PutAsJsonAsync($"/api/tasks/{adminTask.Id}", new
        {
            title = "Setup CI Pipeline",
            description = "Configure GitHub Actions",
            assignedTo = _member1Id,
            priority = "Critical",
            status = "InProgress",
            dueDate = "2026-12-22"
        });
        Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);
        var edited = await editResp.Content.ReadFromJsonAsync<TaskDetailDto>();
        Assert.NotNull(edited);
        Assert.Equal("Critical", edited.Priority);
        Assert.Equal("InProgress", edited.Status);

        // 3. Managing PM1 creates a second unassigned task in Project 1
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pm1Token);
        var pmTaskResp = await _client.PostAsJsonAsync("/api/tasks", new
        {
            title = "Write Release Notes",
            projectId = proj1.Id
        });
        Assert.Equal(HttpStatusCode.Created, pmTaskResp.StatusCode);
        var pmTask = await pmTaskResp.Content.ReadFromJsonAsync<TaskDetailDto>();
        Assert.NotNull(pmTask);

        // 4. Joined-only PM2 cannot create, edit, or delete tasks in Project 1 (403)
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pm2Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsJsonAsync("/api/tasks", new { title = "Bad", projectId = proj1.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.DeleteAsync($"/api/tasks/{pmTask.Id}")).StatusCode);

        // 5. Team Member 1 sees tasks, updates own assigned task status, cannot update unassigned task or delete/create
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m1Token);
        var m1Tasks = await _client.GetFromJsonAsync<PagedResultDto<TaskSummaryDto>>("/api/tasks?priority=Critical");
        Assert.NotNull(m1Tasks);
        Assert.Single(m1Tasks.Items);

        var m1StatusUpdate = await _client.PatchAsJsonAsync($"/api/tasks/{adminTask.Id}/status", new { status = "InReview" });
        Assert.Equal(HttpStatusCode.OK, m1StatusUpdate.StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PatchAsJsonAsync($"/api/tasks/{pmTask.Id}/status", new { status = "Completed" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsJsonAsync("/api/tasks", new { title = "Member Bad", projectId = proj1.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.DeleteAsync($"/api/tasks/{adminTask.Id}")).StatusCode);

        // 6. Team Member 2 (not in Project 1) sees 0 tasks and gets 404 on task details
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m2Token);
        var m2Tasks = await _client.GetFromJsonAsync<PagedResultDto<TaskSummaryDto>>("/api/tasks");
        Assert.NotNull(m2Tasks);
        Assert.Empty(m2Tasks.Items);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/tasks/{adminTask.Id}")).StatusCode);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        _client.DefaultRequestHeaders.Authorization = null;
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto { Email = email, Password = password });
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);
        return auth.AccessToken;
    }

    private async Task SeedUsersAsync(SqliteConnection connection)
    {
        var dbOptions = new DbContextOptionsBuilder<TaskFlowDbContext>().UseSqlite(connection).Options;
        await using var db = new TaskFlowDbContext(dbOptions);
        await db.Database.EnsureCreatedAsync();

        var hasher = new PasswordHasher<User>();
        var now = DateTime.UtcNow;

        var admin = new User { FullName = "Admin", Email = "admin@tf4.local", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        admin.PasswordHash = hasher.HashPassword(admin, "AdminPass123!");

        var pm1 = new User { FullName = "PM One", Email = "pm1@tf4.local", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        pm1.PasswordHash = hasher.HashPassword(pm1, "UserPass123!");

        var pm2 = new User { FullName = "PM Two", Email = "pm2@tf4.local", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        pm2.PasswordHash = hasher.HashPassword(pm2, "UserPass123!");

        var m1 = new User { FullName = "Member One", Email = "m1@tf4.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        m1.PasswordHash = hasher.HashPassword(m1, "UserPass123!");

        var m2 = new User { FullName = "Member Two", Email = "m2@tf4.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        m2.PasswordHash = hasher.HashPassword(m2, "UserPass123!");

        db.Users.AddRange(admin, pm1, pm2, m1, m2);
        await db.SaveChangesAsync();

        _pm1Id = pm1.Id;
        _pm2Id = pm2.Id;
        _member1Id = m1.Id;
        _member2Id = m2.Id;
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
