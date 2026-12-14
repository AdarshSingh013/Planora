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
using TaskFlow.Api.Dtos.Dashboard;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Dtos.Tasks;
using TaskFlow.Api.Entities;

namespace TaskFlow.Tests;

public class Phase6IntegrationTests : IAsyncLifetime
{
    private const string TestJwtKey = "TaskFlow-Phase6-Integration-Key-32-Bytes!";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private int _pmId;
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
    public async Task DashboardEndpoints_EnforceRoleVisibilityAndReflectDatabaseMutations()
    {
        var adminToken = await LoginAsync("admin@tf6.local", "AdminPass123!");
        var m1Token = await LoginAsync("m1@tf6.local", "UserPass123!");
        var m2Token = await LoginAsync("m2@tf6.local", "UserPass123!");

        // Admin creates Project A (PM + Member1) and Project B (Admin + Member2)
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var projAResp = await _client.PostAsJsonAsync("/api/projects", new
        {
            projectName = "Project A",
            startDate = "2026-12-01",
            endDate = "2026-12-31",
            status = "Active",
            managerId = _pmId
        });
        var projA = await projAResp.Content.ReadFromJsonAsync<ProjectDetailDto>();
        Assert.NotNull(projA);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync($"/api/projects/{projA.Id}/members", new { userId = _member1Id })).StatusCode);

        var projBResp = await _client.PostAsJsonAsync("/api/projects", new
        {
            projectName = "Project B",
            startDate = "2026-12-01",
            endDate = "2026-12-31",
            status = "Planning"
        });
        var projB = await projBResp.Content.ReadFromJsonAsync<ProjectDetailDto>();
        Assert.NotNull(projB);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync($"/api/projects/{projB.Id}/members", new { userId = _member2Id })).StatusCode);

        // Create tasks: 2 in Project A (1 completed, 1 overdue pending), 1 in Project B
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2).ToString("yyyy-MM-dd");
        var tA1Resp = await _client.PostAsJsonAsync("/api/tasks", new { title = "A1", projectId = projA.Id, assignedTo = _member1Id, priority = "High", dueDate = yesterday });
        var tA1 = await tA1Resp.Content.ReadFromJsonAsync<TaskDetailDto>();
        Assert.NotNull(tA1);

        var tA2Resp = await _client.PostAsJsonAsync("/api/tasks", new { title = "A2", projectId = projA.Id, priority = "Low" });
        var tA2 = await tA2Resp.Content.ReadFromJsonAsync<TaskDetailDto>();
        Assert.NotNull(tA2);
        await _client.PatchAsJsonAsync($"/api/tasks/{tA2.Id}/status", new { status = "Completed" });

        await _client.PostAsJsonAsync("/api/tasks", new { title = "B1", projectId = projB.Id, priority = "Critical" });

        // Admin sees global totals
        var adminSummary = await _client.GetFromJsonAsync<DashboardSummaryDto>("/api/dashboard/summary");
        Assert.NotNull(adminSummary);
        Assert.Equal(2, adminSummary.TotalProjects);
        Assert.Equal(1, adminSummary.ActiveProjects);
        Assert.Equal(3, adminSummary.TotalTasks);
        Assert.Equal(1, adminSummary.CompletedTasks);
        Assert.Equal(2, adminSummary.PendingTasks);
        Assert.Equal(1, adminSummary.OverdueTasks);

        // Member1 sees only Project A data across all 4 dashboard endpoints
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m1Token);
        var m1Summary = await _client.GetFromJsonAsync<DashboardSummaryDto>("/api/dashboard/summary");
        Assert.NotNull(m1Summary);
        Assert.Equal(1, m1Summary.TotalProjects);
        Assert.Equal(2, m1Summary.TotalTasks);
        Assert.Equal(1, m1Summary.OverdueTasks);

        var m1Progress = await _client.GetFromJsonAsync<List<ProjectProgressDto>>("/api/dashboard/project-progress");
        Assert.NotNull(m1Progress);
        Assert.Single(m1Progress);
        Assert.Equal("Project A", m1Progress[0].ProjectName);
        Assert.Equal(50.0, m1Progress[0].CompletionPercentage);

        var m1Stats = await _client.GetFromJsonAsync<TaskStatisticsDto>("/api/dashboard/task-statistics");
        Assert.NotNull(m1Stats);
        Assert.Equal(1, m1Stats.ByStatus.Single(b => b.Key == "ToDo").Count);
        Assert.Equal(1, m1Stats.ByStatus.Single(b => b.Key == "Completed").Count);
        Assert.Equal(0, m1Stats.ByPriority.Single(b => b.Key == "Critical").Count);

        var m1Activity = await _client.GetFromJsonAsync<List<RecentActivityDto>>("/api/dashboard/recent-activity?limit=10");
        Assert.NotNull(m1Activity);
        Assert.NotEmpty(m1Activity);
        Assert.All(m1Activity, a => Assert.Equal("Project A", a.ProjectName));

        // Invalid limit returns 400
        var badLimit = await _client.GetAsync("/api/dashboard/recent-activity?limit=0");
        Assert.Equal(HttpStatusCode.BadRequest, badLimit.StatusCode);

        // Member2 sees only Project B
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m2Token);
        var m2Activity = await _client.GetFromJsonAsync<List<RecentActivityDto>>("/api/dashboard/recent-activity?limit=10");
        Assert.NotNull(m2Activity);
        Assert.All(m2Activity, a => Assert.Equal("Project B", a.ProjectName));

        // Unauthenticated fails
        _client.DefaultRequestHeaders.Authorization = null;
        var unauth = await _client.GetAsync("/api/dashboard/summary");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);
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

        var admin = new User { FullName = "Admin", Email = "admin@tf6.local", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        admin.PasswordHash = hasher.HashPassword(admin, "AdminPass123!");

        var pm = new User { FullName = "PM", Email = "pm@tf6.local", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        pm.PasswordHash = hasher.HashPassword(pm, "UserPass123!");

        var m1 = new User { FullName = "Member One", Email = "m1@tf6.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        m1.PasswordHash = hasher.HashPassword(m1, "UserPass123!");

        var m2 = new User { FullName = "Member Two", Email = "m2@tf6.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        m2.PasswordHash = hasher.HashPassword(m2, "UserPass123!");

        db.Users.AddRange(admin, pm, m1, m2);
        await db.SaveChangesAsync();

        _pmId = pm.Id;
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
