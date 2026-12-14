using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Dtos.Tasks;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;
using TaskFlow.Api.Services;

namespace TaskFlow.Tests;

public class TaskServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private TaskFlowDbContext _dbContext = null!;
    private readonly Mock<ICurrentUser> _currentUserMock = new();
    private readonly MutableTestTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));
    private ProjectAccessService _accessService = null!;
    private ProjectService _projectService = null!;
    private TaskService _sut = null!;

    private int _adminId;
    private int _pm1Id;
    private int _pm2Id;
    private int _member1Id;
    private int _member2Id;
    private int _inactiveMemberId;
    private int _project1Id;
    private int _project2Id;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TaskFlowDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var admin = new User { FullName = "Admin", Email = "admin@tf.local", PasswordHash = "h", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        var pm1 = new User { FullName = "PM One", Email = "pm1@tf.local", PasswordHash = "h", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        var pm2 = new User { FullName = "PM Two", Email = "pm2@tf.local", PasswordHash = "h", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        var m1 = new User { FullName = "Member One", Email = "m1@tf.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        var m2 = new User { FullName = "Member Two", Email = "m2@tf.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        var inactive = new User { FullName = "Inactive User", Email = "inactive@tf.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = false, CreatedAt = now };

        _dbContext.Users.AddRange(admin, pm1, pm2, m1, m2, inactive);
        await _dbContext.SaveChangesAsync();

        _adminId = admin.Id;
        _pm1Id = pm1.Id;
        _pm2Id = pm2.Id;
        _member1Id = m1.Id;
        _member2Id = m2.Id;
        _inactiveMemberId = inactive.Id;

        var p1 = new Project
        {
            ProjectName = "Alpha",
            Description = "Managed by PM1",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = ProjectStatus.Active,
            ManagerId = _pm1Id,
            CreatedBy = _adminId,
            CreatedAt = now
        };
        p1.Members.Add(new ProjectMember { UserId = _pm1Id, JoinedAt = now });
        p1.Members.Add(new ProjectMember { UserId = _pm2Id, JoinedAt = now }); // PM2 is only a joined member in Alpha
        p1.Members.Add(new ProjectMember { UserId = _member1Id, JoinedAt = now });

        var p2 = new Project
        {
            ProjectName = "Beta",
            Description = "Managed by PM2",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = ProjectStatus.Active,
            ManagerId = _pm2Id,
            CreatedBy = _adminId,
            CreatedAt = now
        };
        p2.Members.Add(new ProjectMember { UserId = _pm2Id, JoinedAt = now });
        p2.Members.Add(new ProjectMember { UserId = _member2Id, JoinedAt = now });

        _dbContext.Projects.AddRange(p1, p2);
        await _dbContext.SaveChangesAsync();

        _project1Id = p1.Id;
        _project2Id = p2.Id;

        _accessService = new ProjectAccessService(_dbContext, _currentUserMock.Object);
        _projectService = new ProjectService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<ProjectService>.Instance);
        _sut = new TaskService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<TaskService>.Instance);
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
    public async Task CreateTaskAsync_AdminAndManagingPmCanCreate_WithDefaultToDoAndMedium()
    {
        SetActor(_adminId, UserRole.Admin);
        var adminTask = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Configure CI",
            ProjectId = _project1Id
        });

        Assert.Equal("ToDo", adminTask.Status);
        Assert.Equal("Medium", adminTask.Priority);
        Assert.Equal(_adminId, adminTask.CreatedBy);
        Assert.Null(adminTask.AssignedTo);

        SetActor(_pm1Id, UserRole.ProjectManager);
        var pmTask = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Build API",
            Description = "Create controllers",
            ProjectId = _project1Id,
            AssignedTo = _member1Id,
            Priority = "High",
            DueDate = new DateOnly(2026, 12, 15)
        });

        Assert.Equal(_pm1Id, pmTask.CreatedBy);
        Assert.Equal(_member1Id, pmTask.AssignedTo);
        Assert.Equal("High", pmTask.Priority);
        Assert.Equal("ToDo", pmTask.Status);
    }

    [Fact]
    public async Task CreateTaskAsync_RejectsTeamMember_NonMemberAssignee_InactiveAssignee_AndBadInputs()
    {
        // Team Member cannot create
        SetActor(_member1Id, UserRole.TeamMember);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.CreateTaskAsync(new CreateTaskRequestDto
            {
                Title = "Member Task",
                ProjectId = _project1Id
            }));

        // Joined PM2 cannot create in Alpha (not manager)
        SetActor(_pm2Id, UserRole.ProjectManager);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.CreateTaskAsync(new CreateTaskRequestDto
            {
                Title = "PM2 In Alpha",
                ProjectId = _project1Id
            }));

        SetActor(_pm1Id, UserRole.ProjectManager);

        // Missing title rejected
        await Assert.ThrowsAsync<BadRequestException>(() =>
            _sut.CreateTaskAsync(new CreateTaskRequestDto
            {
                Title = " ",
                ProjectId = _project1Id
            }));

        // Invalid project ID rejected
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.CreateTaskAsync(new CreateTaskRequestDto
            {
                Title = "Missing Project",
                ProjectId = 99999
            }));

        // Member2 is not a member of Project1 -> rejected
        await Assert.ThrowsAsync<BadRequestException>(() =>
            _sut.CreateTaskAsync(new CreateTaskRequestDto
            {
                Title = "Cross Project Assignee",
                ProjectId = _project1Id,
                AssignedTo = _member2Id
            }));

        // Inactive user cannot be assigned (even if membership row exists)
        _dbContext.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = _project1Id,
            UserId = _inactiveMemberId,
            JoinedAt = _timeProvider.GetUtcNow().UtcDateTime
        });
        await _dbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _sut.CreateTaskAsync(new CreateTaskRequestDto
            {
                Title = "Inactive Assignee",
                ProjectId = _project1Id,
                AssignedTo = _inactiveMemberId
            }));
    }

    [Fact]
    public async Task TaskAuthorizationRules_EnforceRoleAndResourceBoundaries()
    {
        SetActor(_pm1Id, UserRole.ProjectManager);
        var taskAssignedToM1 = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "M1 Task",
            ProjectId = _project1Id,
            AssignedTo = _member1Id
        });
        var unassignedTask = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Unassigned Task",
            ProjectId = _project1Id
        });

        // Member2 (not in Alpha) gets 404
        SetActor(_member2Id, UserRole.TeamMember);
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetTaskByIdAsync(taskAssignedToM1.Id));

        // Member1 (in Alpha) can view, can change own assigned task status, cannot change unassigned task status
        SetActor(_member1Id, UserRole.TeamMember);
        var viewed = await _sut.GetTaskByIdAsync(taskAssignedToM1.Id);
        Assert.False(viewed.CanManage);
        Assert.True(viewed.CanChangeStatus);

        var moved = await _sut.UpdateTaskStatusAsync(taskAssignedToM1.Id, new UpdateTaskStatusRequestDto { Status = "InProgress" });
        Assert.Equal("InProgress", moved.Status);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.UpdateTaskStatusAsync(unassignedTask.Id, new UpdateTaskStatusRequestDto { Status = "InProgress" }));

        // Team Member cannot edit or delete tasks
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.UpdateTaskAsync(taskAssignedToM1.Id, new UpdateTaskRequestDto
            {
                Title = "Tamper",
                Priority = "Critical"
            }));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.DeleteTaskAsync(taskAssignedToM1.Id));

        // Joined PM2 (not manager of Alpha) cannot edit or delete Alpha tasks
        SetActor(_pm2Id, UserRole.ProjectManager);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.UpdateTaskAsync(unassignedTask.Id, new UpdateTaskRequestDto
            {
                Title = "PM2 Tamper",
                Priority = "High"
            }));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.DeleteTaskAsync(unassignedTask.Id));

        // Admin can view, edit, and delete across projects
        SetActor(_adminId, UserRole.Admin);
        var adminView = await _sut.GetTaskByIdAsync(taskAssignedToM1.Id);
        Assert.True(adminView.CanManage);
    }

    [Fact]
    public async Task UpdateTaskAsync_AdvancesUpdatedAt_ValidatesAssignment_AndMovesAnyStatus()
    {
        SetActor(_pm1Id, UserRole.ProjectManager);
        var created = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Initial Title",
            ProjectId = _project1Id,
            Priority = "Low",
            DueDate = new DateOnly(2026, 12, 9) // yesterday -> overdue while not Completed
        });
        Assert.True(created.IsOverdue);

        _timeProvider.Advance(TimeSpan.FromMinutes(30));

        var updated = await _sut.UpdateTaskAsync(created.Id, new UpdateTaskRequestDto
        {
            Title = "Updated Title",
            Description = "Detailed scope",
            AssignedTo = _member1Id,
            Priority = "Critical",
            Status = "Completed",
            DueDate = new DateOnly(2026, 12, 9)
        });

        Assert.Equal("Updated Title", updated.Title);
        Assert.Equal("Critical", updated.Priority);
        Assert.Equal("Completed", updated.Status);
        Assert.False(updated.IsOverdue);
        Assert.True(updated.UpdatedAt > created.UpdatedAt);

        // Move back from Completed to InProgress (PRD: any status can move to any other status)
        var reopened = await _sut.UpdateTaskStatusAsync(created.Id, new UpdateTaskStatusRequestDto { Status = "InProgress" });
        Assert.Equal("InProgress", reopened.Status);
        Assert.True(reopened.IsOverdue);

        // Invalid reassignment rejected
        await Assert.ThrowsAsync<BadRequestException>(() =>
            _sut.UpdateTaskAsync(created.Id, new UpdateTaskRequestDto
            {
                Title = "Updated Title",
                AssignedTo = _member2Id,
                Priority = "Critical"
            }));
    }

    [Fact]
    public async Task GetTasksAsync_SupportsSearchFilteringAndPagination()
    {
        SetActor(_adminId, UserRole.Admin);

        var t1 = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Design Auth Flow",
            ProjectId = _project1Id,
            AssignedTo = _member1Id,
            Priority = "High",
            DueDate = new DateOnly(2026, 12, 12)
        });
        await _sut.UpdateTaskStatusAsync(t1.Id, new UpdateTaskStatusRequestDto { Status = "InProgress" });

        var t2 = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Write API Docs",
            ProjectId = _project1Id,
            AssignedTo = _pm1Id,
            Priority = "Low",
            DueDate = new DateOnly(2026, 12, 20)
        });

        var t3 = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Deploy Beta Service",
            ProjectId = _project2Id,
            AssignedTo = _member2Id,
            Priority = "Critical",
            DueDate = new DateOnly(2026, 12, 25)
        });

        // Search by title
        var byTitle = await _sut.GetTasksAsync(new TaskFilterQueryDto(Search: "Auth"));
        Assert.Single(byTitle.Items);
        Assert.Equal(t1.Id, byTitle.Items[0].Id);

        // Filter by status
        var byStatus = await _sut.GetTasksAsync(new TaskFilterQueryDto(Status: "InProgress"));
        Assert.Single(byStatus.Items);

        // Filter by priority
        var byPriority = await _sut.GetTasksAsync(new TaskFilterQueryDto(Priority: "Critical"));
        Assert.Single(byPriority.Items);
        Assert.Equal(t3.Id, byPriority.Items[0].Id);

        // Filter by assignee
        var byAssignee = await _sut.GetTasksAsync(new TaskFilterQueryDto(AssignedTo: _pm1Id));
        Assert.Single(byAssignee.Items);
        Assert.Equal(t2.Id, byAssignee.Items[0].Id);

        // Filter by project
        var byProject = await _sut.GetTasksAsync(new TaskFilterQueryDto(ProjectId: _project1Id));
        Assert.Equal(2, byProject.TotalCount);

        // Filter by due date range
        var byDueRange = await _sut.GetTasksAsync(new TaskFilterQueryDto(
            DueFrom: new DateOnly(2026, 12, 11),
            DueTo: new DateOnly(2026, 12, 21)));
        Assert.Equal(2, byDueRange.TotalCount);

        // Pagination
        var page1 = await _sut.GetTasksAsync(new TaskFilterQueryDto(Page: 1, PageSize: 2));
        var page2 = await _sut.GetTasksAsync(new TaskFilterQueryDto(Page: 2, PageSize: 2));
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Single(page2.Items);
    }

    [Fact]
    public async Task RemoveMemberAndDeleteProject_FollowTaskBusinessRules()
    {
        SetActor(_pm1Id, UserRole.ProjectManager);

        var unfinishedTask = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Unfinished Member Task",
            ProjectId = _project1Id,
            AssignedTo = _member1Id
        });
        var completedTask = await _sut.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Completed Member Task",
            ProjectId = _project1Id,
            AssignedTo = _member1Id
        });
        await _sut.UpdateTaskStatusAsync(completedTask.Id, new UpdateTaskStatusRequestDto { Status = "Completed" });

        // Removing member1 unassigns their unfinished tasks in Alpha while keeping completed tasks assigned
        await _projectService.RemoveMemberAsync(_project1Id, _member1Id);

        var reloadedUnfinished = await _dbContext.Tasks.AsNoTracking().SingleAsync(t => t.Id == unfinishedTask.Id);
        var reloadedCompleted = await _dbContext.Tasks.AsNoTracking().SingleAsync(t => t.Id == completedTask.Id);
        Assert.Null(reloadedUnfinished.AssignedTo);
        Assert.Equal(_member1Id, reloadedCompleted.AssignedTo);

        // Deleting project cascades to tasks while preserving users
        await _projectService.DeleteProjectAsync(_project1Id);
        Assert.Empty(await _dbContext.Tasks.ToListAsync());
        Assert.Equal(6, await _dbContext.Users.CountAsync());
    }

    private sealed class MutableTestTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
