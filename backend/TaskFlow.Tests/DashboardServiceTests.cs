using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Comments;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Dtos.Tasks;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;
using TaskFlow.Api.Services;

namespace TaskFlow.Tests;

public class DashboardServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private TaskFlowDbContext _dbContext = null!;
    private readonly Mock<ICurrentUser> _currentUserMock = new();
    private readonly MutableTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 10, 15, 0, 0, TimeSpan.Zero));
    private ProjectAccessService _accessService = null!;
    private ProjectService _projectService = null!;
    private TaskService _taskService = null!;
    private CommentService _commentService = null!;
    private DashboardService _sut = null!;

    private int _adminId;
    private int _pm1Id;
    private int _pm2Id;
    private int _member1Id;
    private int _member2Id;
    private int _outsiderId;

    private int _project1Id; // Active, managed by PM1, members: PM1, Member1
    private int _project2Id; // Active, managed by PM2, members: PM2, PM1, Member2 (PM1 joined)
    private int _project3Id; // Planning, managed by Admin, members: Admin, Member2 (0 tasks)

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TaskFlowDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var admin = new User { FullName = "Admin User", Email = "admin@tf6.local", PasswordHash = "h", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        var pm1 = new User { FullName = "PM One", Email = "pm1@tf6.local", PasswordHash = "h", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        var pm2 = new User { FullName = "PM Two", Email = "pm2@tf6.local", PasswordHash = "h", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        var m1 = new User { FullName = "Member One", Email = "m1@tf6.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        var m2 = new User { FullName = "Member Two", Email = "m2@tf6.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        var outsider = new User { FullName = "Outsider", Email = "out@tf6.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };

        _dbContext.Users.AddRange(admin, pm1, pm2, m1, m2, outsider);
        await _dbContext.SaveChangesAsync();

        _adminId = admin.Id;
        _pm1Id = pm1.Id;
        _pm2Id = pm2.Id;
        _member1Id = m1.Id;
        _member2Id = m2.Id;
        _outsiderId = outsider.Id;

        var p1 = new Project
        {
            ProjectName = "Alpha Launch",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = ProjectStatus.Active,
            ManagerId = _pm1Id,
            CreatedBy = _adminId,
            CreatedAt = now
        };
        p1.Members.Add(new ProjectMember { UserId = _pm1Id, JoinedAt = now });
        p1.Members.Add(new ProjectMember { UserId = _member1Id, JoinedAt = now });

        var p2 = new Project
        {
            ProjectName = "Beta Migration",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = ProjectStatus.Active,
            ManagerId = _pm2Id,
            CreatedBy = _adminId,
            CreatedAt = now
        };
        p2.Members.Add(new ProjectMember { UserId = _pm2Id, JoinedAt = now });
        p2.Members.Add(new ProjectMember { UserId = _pm1Id, JoinedAt = now }); // PM1 joined Beta
        p2.Members.Add(new ProjectMember { UserId = _member2Id, JoinedAt = now });

        var p3 = new Project
        {
            ProjectName = "Gamma Planning",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = ProjectStatus.Planning,
            ManagerId = _adminId,
            CreatedBy = _adminId,
            CreatedAt = now
        };
        p3.Members.Add(new ProjectMember { UserId = _adminId, JoinedAt = now });
        p3.Members.Add(new ProjectMember { UserId = _member2Id, JoinedAt = now });

        _dbContext.Projects.AddRange(p1, p2, p3);
        await _dbContext.SaveChangesAsync();

        _project1Id = p1.Id;
        _project2Id = p2.Id;
        _project3Id = p3.Id;

        // Today UTC is 2026-12-10
        var tasks = new[]
        {
            // Project 1 (3 tasks: 1 completed, 2 pending, 1 overdue, 1 due today NOT overdue)
            new TaskItem { Title = "P1 Overdue ToDo", ProjectId = _project1Id, AssignedTo = _member1Id, CreatedBy = _pm1Id, Priority = TaskPriority.Critical, Status = TaskItemStatus.ToDo, DueDate = new DateOnly(2026, 12, 9), CreatedAt = now, UpdatedAt = now },
            new TaskItem { Title = "P1 Due Today InProgress", ProjectId = _project1Id, AssignedTo = _pm1Id, CreatedBy = _pm1Id, Priority = TaskPriority.High, Status = TaskItemStatus.InProgress, DueDate = new DateOnly(2026, 12, 10), CreatedAt = now, UpdatedAt = now },
            new TaskItem { Title = "P1 PastDue But Completed", ProjectId = _project1Id, AssignedTo = _member1Id, CreatedBy = _pm1Id, Priority = TaskPriority.Low, Status = TaskItemStatus.Completed, DueDate = new DateOnly(2026, 12, 1), CreatedAt = now, UpdatedAt = now },

            // Project 2 (2 tasks: 1 completed, 1 overdue InReview)
            new TaskItem { Title = "P2 Overdue InReview", ProjectId = _project2Id, AssignedTo = _member2Id, CreatedBy = _pm2Id, Priority = TaskPriority.High, Status = TaskItemStatus.InReview, DueDate = new DateOnly(2026, 12, 5), CreatedAt = now, UpdatedAt = now },
            new TaskItem { Title = "P2 Completed", ProjectId = _project2Id, AssignedTo = _pm2Id, CreatedBy = _pm2Id, Priority = TaskPriority.Medium, Status = TaskItemStatus.Completed, DueDate = null, CreatedAt = now, UpdatedAt = now }
        };

        _dbContext.Tasks.AddRange(tasks);
        await _dbContext.SaveChangesAsync();

        _accessService = new ProjectAccessService(_dbContext, _currentUserMock.Object);
        _projectService = new ProjectService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<ProjectService>.Instance);
        _taskService = new TaskService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<TaskService>.Instance);
        _commentService = new CommentService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<CommentService>.Instance);
        _sut = new DashboardService(_dbContext, _accessService, _timeProvider);
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private void SetActor(int userId, UserRole role)
    {
        _currentUserMock.Setup(c => c.UserId).Returns(userId);
        _currentUserMock.Setup(c => c.Role).Returns(role);
    }

    [Fact]
    public async Task GetSummaryAsync_Admin_ReturnsGlobalAccurateMetricsAndUtcOverdueCounts()
    {
        SetActor(_adminId, UserRole.Admin);

        var summary = await _sut.GetSummaryAsync();

        Assert.Equal(3, summary.TotalProjects);
        Assert.Equal(2, summary.ActiveProjects); // Alpha Launch & Beta Migration
        Assert.Equal(5, summary.TotalTasks);
        Assert.Equal(2, summary.CompletedTasks);
        Assert.Equal(3, summary.PendingTasks);
        Assert.Equal(2, summary.OverdueTasks); // P1 Overdue ToDo + P2 Overdue InReview; past-due Completed excluded
    }

    [Fact]
    public async Task GetSummaryAsync_PmAndTeamMember_AreScopedToAccessibleProjectsOnly()
    {
        SetActor(_pm1Id, UserRole.ProjectManager);
        var pm1Summary = await _sut.GetSummaryAsync();
        Assert.Equal(2, pm1Summary.TotalProjects); // Alpha (managed) + Beta (joined)
        Assert.Equal(2, pm1Summary.ActiveProjects);
        Assert.Equal(5, pm1Summary.TotalTasks);

        SetActor(_member1Id, UserRole.TeamMember);
        var member1Summary = await _sut.GetSummaryAsync();
        Assert.Equal(1, member1Summary.TotalProjects); // Alpha only
        Assert.Equal(1, member1Summary.ActiveProjects);
        Assert.Equal(3, member1Summary.TotalTasks);
        Assert.Equal(1, member1Summary.CompletedTasks);
        Assert.Equal(2, member1Summary.PendingTasks);
        Assert.Equal(1, member1Summary.OverdueTasks);

        SetActor(_outsiderId, UserRole.TeamMember);
        var outsiderSummary = await _sut.GetSummaryAsync();
        Assert.Equal(0, outsiderSummary.TotalProjects);
        Assert.Equal(0, outsiderSummary.ActiveProjects);
        Assert.Equal(0, outsiderSummary.TotalTasks);
        Assert.Equal(0, outsiderSummary.OverdueTasks);
    }

    [Fact]
    public async Task GetSummaryAsync_OverdueAdvancesWhenFixedUtcTimeAdvances()
    {
        SetActor(_member1Id, UserRole.TeamMember);

        var before = await _sut.GetSummaryAsync();
        Assert.Equal(1, before.OverdueTasks); // 2026-12-10: task due 12-10 is not overdue yet

        _timeProvider.Advance(TimeSpan.FromDays(1)); // 2026-12-11 UTC
        var after = await _sut.GetSummaryAsync();
        Assert.Equal(2, after.OverdueTasks); // Task due 12-10 is now overdue
    }

    [Fact]
    public async Task GetProjectProgressAsync_ComputesZeroPercentForEmptyProjectsAndAccuratePercentages()
    {
        SetActor(_adminId, UserRole.Admin);

        var progress = await _sut.GetProjectProgressAsync();

        Assert.Equal(3, progress.Count);
        var alpha = progress.Single(p => p.ProjectId == _project1Id);
        Assert.Equal(3, alpha.TotalTasks);
        Assert.Equal(1, alpha.CompletedTasks);
        Assert.Equal(33.3, alpha.CompletionPercentage);

        var beta = progress.Single(p => p.ProjectId == _project2Id);
        Assert.Equal(2, beta.TotalTasks);
        Assert.Equal(1, beta.CompletedTasks);
        Assert.Equal(50.0, beta.CompletionPercentage);

        var gamma = progress.Single(p => p.ProjectId == _project3Id);
        Assert.Equal(0, gamma.TotalTasks);
        Assert.Equal(0, gamma.CompletedTasks);
        Assert.Equal(0.0, gamma.CompletionPercentage);
    }

    [Fact]
    public async Task GetTaskStatisticsAsync_ReturnsAllBucketsWithZeroCountsAndScopedAccess()
    {
        SetActor(_member1Id, UserRole.TeamMember);

        var stats = await _sut.GetTaskStatisticsAsync();

        Assert.Equal(4, stats.ByStatus.Count);
        Assert.Equal(1, stats.ByStatus.Single(s => s.Key == "ToDo").Count);
        Assert.Equal(1, stats.ByStatus.Single(s => s.Key == "InProgress").Count);
        Assert.Equal(0, stats.ByStatus.Single(s => s.Key == "InReview").Count);
        Assert.Equal(1, stats.ByStatus.Single(s => s.Key == "Completed").Count);

        Assert.Equal(4, stats.ByPriority.Count);
        Assert.Equal(1, stats.ByPriority.Single(p => p.Key == "Low").Count);
        Assert.Equal(0, stats.ByPriority.Single(p => p.Key == "Medium").Count);
        Assert.Equal(1, stats.ByPriority.Single(p => p.Key == "High").Count);
        Assert.Equal(1, stats.ByPriority.Single(p => p.Key == "Critical").Count);

        SetActor(_outsiderId, UserRole.TeamMember);
        var emptyStats = await _sut.GetTaskStatisticsAsync();
        Assert.All(emptyStats.ByStatus, b => Assert.Equal(0, b.Count));
        Assert.All(emptyStats.ByPriority, b => Assert.Equal(0, b.Count));
    }

    [Fact]
    public async Task WorkspaceMutations_RecordActivitiesNewestFirstAndRespectProjectVisibility()
    {
        // Admin creates a project + PM1 creates task + assigns + changes status + adds comment + deletes task
        SetActor(_adminId, UserRole.Admin);
        var createdProj = await _projectService.CreateProjectAsync(new CreateProjectRequestDto
        {
            ProjectName = "Audit Trail",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = "Active",
            ManagerId = _pm1Id
        });

        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _projectService.AddMemberAsync(createdProj.Id, new AddProjectMemberRequestDto { UserId = _member1Id });

        SetActor(_pm1Id, UserRole.ProjectManager);
        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        var task = await _taskService.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Configure Audit",
            ProjectId = createdProj.Id,
            Priority = "High"
        });

        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _taskService.AssignTaskAsync(task.Id, new AssignTaskRequestDto { AssignedTo = _member1Id });

        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _taskService.UpdateTaskStatusAsync(task.Id, new UpdateTaskStatusRequestDto { Status = "InProgress" });

        // Setting same status again should not record a duplicate TaskStatusChanged entry
        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _taskService.UpdateTaskStatusAsync(task.Id, new UpdateTaskStatusRequestDto { Status = "InProgress" });

        SetActor(_member1Id, UserRole.TeamMember);
        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _commentService.AddCommentAsync(task.Id, new CreateCommentRequestDto { Message = "Started audit work." });

        // Member1 views activity for joined project, sorted newest first
        var memberFeed = await _sut.GetRecentActivityAsync(10);
        Assert.Equal(6, memberFeed.Count);
        Assert.Equal(
            ["CommentAdded", "TaskStatusChanged", "TaskAssigned", "TaskCreated", "MemberAdded", "ProjectCreated"],
            memberFeed.Select(a => a.Action).ToArray());
        Assert.All(memberFeed, a => Assert.Equal("Audit Trail", a.ProjectName));
        Assert.Equal("Member One", memberFeed[0].ActorName);

        // Outsider / Member2 (not a member of Audit Trail) cannot see these activities
        SetActor(_member2Id, UserRole.TeamMember);
        var m2Feed = await _sut.GetRecentActivityAsync(10);
        Assert.Empty(m2Feed);

        // PM1 deletes task and activity remains visible for the project
        SetActor(_pm1Id, UserRole.ProjectManager);
        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _taskService.DeleteTaskAsync(task.Id);

        var limitedFeed = await _sut.GetRecentActivityAsync(2);
        Assert.Equal(2, limitedFeed.Count);
        Assert.Equal("TaskDeleted", limitedFeed[0].Action);
        Assert.Equal("CommentAdded", limitedFeed[1].Action);

        // Invalid limit throws BadRequestException
        await Assert.ThrowsAsync<BadRequestException>(() => _sut.GetRecentActivityAsync(0));
    }

    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
