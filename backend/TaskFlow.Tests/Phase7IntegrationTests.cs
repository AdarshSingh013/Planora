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
using TaskFlow.Api.Dtos.Notifications;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Dtos.Tasks;
using TaskFlow.Api.Entities;

namespace TaskFlow.Tests;

public class Phase7IntegrationTests : IAsyncLifetime
{
    private const string TestJwtKey = "TaskFlow-Phase7-Integration-Key-32-Bytes!";
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private int _pmId;
    private int _member1Id;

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
    public async Task NotificationsHttpWorkflow_CreatesScopedNotificationsAndMarksRead()
    {
        var adminToken = await LoginAsync("admin@tf7i.local", "AdminPass123!");
        var pmToken = await LoginAsync("pm@tf7i.local", "UserPass123!");
        var m1Token = await LoginAsync("m1@tf7i.local", "UserPass123!");

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var projResp = await _client.PostAsJsonAsync("/api/projects", new
        {
            projectName = "Notification Flow",
            startDate = "2026-12-01",
            endDate = "2026-12-31",
            status = "Active",
            managerId = _pmId
        });
        var project = await projResp.Content.ReadFromJsonAsync<ProjectDetailDto>();
        Assert.NotNull(project);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync($"/api/projects/{project.Id}/members", new { userId = _member1Id })).StatusCode);

        // PM creates task assigned to Member1 -> notifies Member1 only
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pmToken);
        var taskResp = await _client.PostAsJsonAsync("/api/tasks", new
        {
            title = "Hook up Notifications",
            projectId = project.Id,
            assignedTo = _member1Id,
            priority = "High"
        });
        var task = await taskResp.Content.ReadFromJsonAsync<TaskDetailDto>();
        Assert.NotNull(task);

        // Member1 sees 1 unread TaskAssigned notification
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m1Token);
        var m1Feed = await _client.GetFromJsonAsync<NotificationsFeedResponseDto>("/api/notifications");
        Assert.NotNull(m1Feed);
        Assert.Equal(1, m1Feed.UnreadCount);
        var assignedNotifId = m1Feed.Items[0].Id;

        // Member1 updates status and posts comment -> PM sees 2 notifications, Member1 still has 1
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsJsonAsync($"/api/tasks/{task.Id}/status", new { status = "InReview" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync($"/api/tasks/{task.Id}/comments", new { message = "Ready for review" })).StatusCode);

        // PM cannot mark Member1's notification as read -> 404
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pmToken);
        var crossMark = await _client.PatchAsync($"/api/notifications/{assignedNotifId}/read", null);
        Assert.Equal(HttpStatusCode.NotFound, crossMark.StatusCode);

        var pmFeed = await _client.GetFromJsonAsync<NotificationsFeedResponseDto>("/api/notifications");
        Assert.NotNull(pmFeed);
        Assert.Equal(2, pmFeed.UnreadCount);

        // Member1 marks own notification as read -> 200 OK & UnreadCount drops to 0
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m1Token);
        var markResp = await _client.PatchAsync($"/api/notifications/{assignedNotifId}/read", null);
        Assert.Equal(HttpStatusCode.OK, markResp.StatusCode);

        var m1After = await _client.GetFromJsonAsync<NotificationsFeedResponseDto>("/api/notifications");
        Assert.NotNull(m1After);
        Assert.Equal(0, m1After.UnreadCount);
        Assert.True(m1After.Items[0].IsRead);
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

        var admin = new User { FullName = "Admin", Email = "admin@tf7i.local", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        admin.PasswordHash = hasher.HashPassword(admin, "AdminPass123!");

        var pm = new User { FullName = "PM", Email = "pm@tf7i.local", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        pm.PasswordHash = hasher.HashPassword(pm, "UserPass123!");

        var m1 = new User { FullName = "Member One", Email = "m1@tf7i.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        m1.PasswordHash = hasher.HashPassword(m1, "UserPass123!");

        db.Users.AddRange(admin, pm, m1);
        await db.SaveChangesAsync();

        _pmId = pm.Id;
        _member1Id = m1.Id;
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
