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
using TaskFlow.Api.Dtos.Comments;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Dtos.Tasks;
using TaskFlow.Api.Entities;

namespace TaskFlow.Tests;

public class Phase5IntegrationTests : IAsyncLifetime
{
    private const string TestJwtKey = "TaskFlow-Phase5-Integration-Key-32-Bytes!";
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
    public async Task BoardAndCommentsHttpWorkflow_EnforcesAuthorizationAndPersistence()
    {
        var adminToken = await LoginAsync("admin@tf5.local", "AdminPass123!");
        var pmToken = await LoginAsync("pm@tf5.local", "UserPass123!");
        var m1Token = await LoginAsync("m1@tf5.local", "UserPass123!");
        var m2Token = await LoginAsync("m2@tf5.local", "UserPass123!");

        // Admin creates project managed by PM and adds Member1
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var projResp = await _client.PostAsJsonAsync("/api/projects", new
        {
            projectName = "Kanban Alpha",
            startDate = "2026-12-01",
            endDate = "2026-12-31",
            status = "Active",
            managerId = _pmId
        });
        Assert.Equal(HttpStatusCode.Created, projResp.StatusCode);
        var project = await projResp.Content.ReadFromJsonAsync<ProjectDetailDto>();
        Assert.NotNull(project);

        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync($"/api/projects/{project.Id}/members", new { userId = _member1Id })).StatusCode);

        // PM creates task assigned to Member1 and task assigned to PM
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pmToken);
        var t1Resp = await _client.PostAsJsonAsync("/api/tasks", new { title = "M1 Card", projectId = project.Id, assignedTo = _member1Id, priority = "High" });
        var t2Resp = await _client.PostAsJsonAsync("/api/tasks", new { title = "PM Card", projectId = project.Id, assignedTo = _pmId, priority = "Low" });
        var t1 = await t1Resp.Content.ReadFromJsonAsync<TaskDetailDto>();
        var t2 = await t2Resp.Content.ReadFromJsonAsync<TaskDetailDto>();
        Assert.NotNull(t1);
        Assert.NotNull(t2);

        // Member1 views board -> 4 columns, 2 cards in ToDo
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m1Token);
        var board = await _client.GetFromJsonAsync<ProjectBoardDto>($"/api/projects/{project.Id}/board");
        Assert.NotNull(board);
        Assert.Equal(4, board.Columns.Count);
        Assert.Equal(2, board.Columns[0].Tasks.Count);

        // Member1 moves own card to InProgress via PATCH /api/tasks/{id}/status -> persists on board reload
        var moveM1 = await _client.PatchAsJsonAsync($"/api/tasks/{t1.Id}/status", new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.OK, moveM1.StatusCode);

        // Member1 tries to move PM's card -> 403 Forbidden, card stays in ToDo
        var movePm = await _client.PatchAsJsonAsync($"/api/tasks/{t2.Id}/status", new { status = "Completed" });
        Assert.Equal(HttpStatusCode.Forbidden, movePm.StatusCode);

        var reloadedBoard = await _client.GetFromJsonAsync<ProjectBoardDto>($"/api/projects/{project.Id}/board");
        Assert.NotNull(reloadedBoard);
        Assert.Single(reloadedBoard.Columns[0].Tasks); // PM Card still ToDo
        Assert.Single(reloadedBoard.Columns[1].Tasks); // M1 Card now InProgress

        // Member1 posts comment with spoofed userId in body -> server ignores spoofed userId and uses m1
        var commentResp = await _client.PostAsJsonAsync($"/api/tasks/{t1.Id}/comments", new
        {
            userId = 999,
            message = "Moved to In Progress"
        });
        Assert.Equal(HttpStatusCode.Created, commentResp.StatusCode);
        var comment = await commentResp.Content.ReadFromJsonAsync<CommentDto>();
        Assert.NotNull(comment);
        Assert.Equal(_member1Id, comment.UserId);
        Assert.Equal("Member One", comment.AuthorName);

        // Whitespace comment -> 400 BadRequest
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync($"/api/tasks/{t1.Id}/comments", new { message = "   " })).StatusCode);

        // Member2 (not in project) gets 404 on board and comments
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m2Token);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{project.Id}/board")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/tasks/{t1.Id}/comments")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync($"/api/tasks/{t1.Id}/comments", new { message = "Blocked" })).StatusCode);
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

        var admin = new User { FullName = "Admin", Email = "admin@tf5.local", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        admin.PasswordHash = hasher.HashPassword(admin, "AdminPass123!");

        var pm = new User { FullName = "PM One", Email = "pm@tf5.local", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        pm.PasswordHash = hasher.HashPassword(pm, "UserPass123!");

        var m1 = new User { FullName = "Member One", Email = "m1@tf5.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        m1.PasswordHash = hasher.HashPassword(m1, "UserPass123!");

        var m2 = new User { FullName = "Member Two", Email = "m2@tf5.local", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        m2.PasswordHash = hasher.HashPassword(m2, "UserPass123!");

        db.Users.AddRange(admin, pm, m1, m2);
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
