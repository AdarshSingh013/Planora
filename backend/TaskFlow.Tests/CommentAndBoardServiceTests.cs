using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Comments;
using TaskFlow.Api.Dtos.Tasks;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;
using TaskFlow.Api.Services;

namespace TaskFlow.Tests;

public class CommentAndBoardServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private TaskFlowDbContext _dbContext = null!;
    private readonly Mock<ICurrentUser> _currentUserMock = new();
    private readonly MutableTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.Zero));
    private ProjectAccessService _accessService = null!;
    private ProjectService _projectService = null!;
    private TaskService _taskService = null!;
    private CommentService _commentService = null!;

    private int _adminId;
    private int _pmId;
    private int _member1Id;
    private int _member2Id;
    private int _project1Id;
    private int _project2Id;
    private int _taskToDoId;
    private int _taskInProgressId;
    private int _taskCompletedId;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TaskFlowDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var admin = new User { FullName = "Admin", Email = "admin@tf5.local", PasswordHash = "h", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        var pm = new User { FullName = "PM One", Email = "pm@tf5.local", PasswordHash = "h", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        var m1 = new User { FullName = "Member One", Email = "m1@tf5.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        var m2 = new User { FullName = "Member Two", Email = "m2@tf5.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };

        _dbContext.Users.AddRange(admin, pm, m1, m2);
        await _dbContext.SaveChangesAsync();

        _adminId = admin.Id;
        _pmId = pm.Id;
        _member1Id = m1.Id;
        _member2Id = m2.Id;

        var p1 = new Project
        {
            ProjectName = "Board Project",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = ProjectStatus.Active,
            ManagerId = _pmId,
            CreatedBy = _adminId,
            CreatedAt = now
        };
        p1.Members.Add(new ProjectMember { UserId = _pmId, JoinedAt = now });
        p1.Members.Add(new ProjectMember { UserId = _member1Id, JoinedAt = now });

        var p2 = new Project
        {
            ProjectName = "Restricted Project",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = ProjectStatus.Planning,
            ManagerId = _adminId,
            CreatedBy = _adminId,
            CreatedAt = now
        };
        p2.Members.Add(new ProjectMember { UserId = _adminId, JoinedAt = now });
        p2.Members.Add(new ProjectMember { UserId = _member2Id, JoinedAt = now });

        _dbContext.Projects.AddRange(p1, p2);
        await _dbContext.SaveChangesAsync();

        _project1Id = p1.Id;
        _project2Id = p2.Id;

        var t1 = new TaskItem { Title = "Task ToDo", ProjectId = _project1Id, AssignedTo = _member1Id, CreatedBy = _pmId, Priority = TaskPriority.High, Status = TaskItemStatus.ToDo, CreatedAt = now, UpdatedAt = now };
        var t2 = new TaskItem { Title = "Task InProgress", ProjectId = _project1Id, AssignedTo = _pmId, CreatedBy = _pmId, Priority = TaskPriority.Medium, Status = TaskItemStatus.InProgress, CreatedAt = now, UpdatedAt = now };
        var t3 = new TaskItem { Title = "Task Completed", ProjectId = _project1Id, AssignedTo = null, CreatedBy = _pmId, Priority = TaskPriority.Low, Status = TaskItemStatus.Completed, CreatedAt = now, UpdatedAt = now };

        _dbContext.Tasks.AddRange(t1, t2, t3);
        await _dbContext.SaveChangesAsync();

        _taskToDoId = t1.Id;
        _taskInProgressId = t2.Id;
        _taskCompletedId = t3.Id;

        _accessService = new ProjectAccessService(_dbContext, _currentUserMock.Object);
        _projectService = new ProjectService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<ProjectService>.Instance);
        _taskService = new TaskService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<TaskService>.Instance);
        _commentService = new CommentService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<CommentService>.Instance);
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
    public async Task GetProjectBoardAsync_GroupsTasksIntoFourColumns_AndSupportsAssigneeFilter()
    {
        SetActor(_member1Id, UserRole.TeamMember);

        var board = await _projectService.GetProjectBoardAsync(_project1Id);

        Assert.Equal(4, board.Columns.Count);
        Assert.Equal(["ToDo", "InProgress", "InReview", "Completed"], board.Columns.Select(c => c.Status));
        Assert.Single(board.Columns[0].Tasks);
        Assert.Equal(_taskToDoId, board.Columns[0].Tasks[0].Id);
        Assert.True(board.Columns[0].Tasks[0].CanChangeStatus); // Assigned to member1

        Assert.Single(board.Columns[1].Tasks);
        Assert.False(board.Columns[1].Tasks[0].CanChangeStatus); // Assigned to PM, not member1
        Assert.Empty(board.Columns[2].Tasks);
        Assert.Single(board.Columns[3].Tasks);

        var filtered = await _projectService.GetProjectBoardAsync(_project1Id, assignedTo: _member1Id);
        Assert.Single(filtered.Columns[0].Tasks);
        Assert.Empty(filtered.Columns[1].Tasks);
        Assert.Empty(filtered.Columns[3].Tasks);
    }

    [Fact]
    public async Task GetProjectBoardAsync_ThrowsNotFound_ForUnauthorizedUser()
    {
        SetActor(_member2Id, UserRole.TeamMember);

        await Assert.ThrowsAsync<NotFoundException>(() => _projectService.GetProjectBoardAsync(_project1Id));
    }

    [Fact]
    public async Task Comments_AuthorizeProjectMembers_PreserveChronologicalOrder_AndRejectEmptyMessages()
    {
        // Member1 (in project1) adds comment
        SetActor(_member1Id, UserRole.TeamMember);
        var first = await _commentService.AddCommentAsync(_taskToDoId, new CreateCommentRequestDto { Message = "  Started investigation  " });
        Assert.Equal(_member1Id, first.UserId);
        Assert.Equal("Member One", first.AuthorName);
        Assert.Equal("Started investigation", first.Message);

        _timeProvider.Advance(TimeSpan.FromMinutes(5));

        // PM adds reply
        SetActor(_pmId, UserRole.ProjectManager);
        var second = await _commentService.AddCommentAsync(_taskToDoId, new CreateCommentRequestDto { Message = "Looks good!" });
        Assert.Equal(_pmId, second.UserId);

        var comments = await _commentService.GetCommentsAsync(_taskToDoId);
        Assert.Equal(2, comments.Count);
        Assert.Equal(first.Id, comments[0].Id);
        Assert.Equal(second.Id, comments[1].Id);

        // Whitespace / empty comment rejected
        await Assert.ThrowsAsync<BadRequestException>(() =>
            _commentService.AddCommentAsync(_taskToDoId, new CreateCommentRequestDto { Message = "   \t\n  " }));

        // Member2 (not in project1) cannot view or add comments on project1 task
        SetActor(_member2Id, UserRole.TeamMember);
        await Assert.ThrowsAsync<NotFoundException>(() => _commentService.GetCommentsAsync(_taskToDoId));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _commentService.AddCommentAsync(_taskToDoId, new CreateCommentRequestDto { Message = "Sneaky comment" }));
    }

    [Fact]
    public async Task FailedStatusUpdate_DoesNotPersistIncorrectStatus()
    {
        SetActor(_member1Id, UserRole.TeamMember);

        // Member1 tries to update PM's InProgress task -> 403
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _taskService.UpdateTaskStatusAsync(_taskInProgressId, new UpdateTaskStatusRequestDto { Status = "Completed" }));

        var reloaded = await _dbContext.Tasks.AsNoTracking().SingleAsync(t => t.Id == _taskInProgressId);
        Assert.Equal(TaskItemStatus.InProgress, reloaded.Status);
    }

    [Fact]
    public async Task DeleteProject_CascadesToTasksAndComments_PreservingUsers()
    {
        SetActor(_pmId, UserRole.ProjectManager);
        await _commentService.AddCommentAsync(_taskCompletedId, new CreateCommentRequestDto { Message = "Closing note" });

        SetActor(_adminId, UserRole.Admin);
        await _projectService.DeleteProjectAsync(_project1Id);

        Assert.Empty(await _dbContext.Comments.ToListAsync());
        Assert.Empty(await _dbContext.Tasks.ToListAsync());
        Assert.Equal(4, await _dbContext.Users.CountAsync());
    }

    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
