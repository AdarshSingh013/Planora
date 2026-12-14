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

public class NotificationServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private TaskFlowDbContext _dbContext = null!;
    private readonly Mock<ICurrentUser> _currentUserMock = new();
    private readonly MutableTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 10, 16, 0, 0, TimeSpan.Zero));

    private ProjectAccessService _accessService = null!;
    private TaskService _taskService = null!;
    private CommentService _commentService = null!;
    private NotificationService _sut = null!;

    private int _adminId;
    private int _pmId;
    private int _member1Id;
    private int _member2Id;
    private int _inactiveMemberId;
    private int _project1Id;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TaskFlowDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var admin = new User { FullName = "Admin User", Email = "admin@tf7.local", PasswordHash = "h", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        var pm = new User { FullName = "PM One", Email = "pm@tf7.local", PasswordHash = "h", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        var m1 = new User { FullName = "Member One", Email = "m1@tf7.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        var m2 = new User { FullName = "Member Two", Email = "m2@tf7.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        var inactive = new User { FullName = "Inactive Member", Email = "inactive@tf7.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = false, CreatedAt = now };

        _dbContext.Users.AddRange(admin, pm, m1, m2, inactive);
        await _dbContext.SaveChangesAsync();

        _adminId = admin.Id;
        _pmId = pm.Id;
        _member1Id = m1.Id;
        _member2Id = m2.Id;
        _inactiveMemberId = inactive.Id;

        var project = new Project
        {
            ProjectName = "Notify Alpha",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = ProjectStatus.Active,
            ManagerId = _pmId,
            CreatedBy = _adminId,
            CreatedAt = now
        };
        project.Members.Add(new ProjectMember { UserId = _pmId, JoinedAt = now });
        project.Members.Add(new ProjectMember { UserId = _member1Id, JoinedAt = now });
        project.Members.Add(new ProjectMember { UserId = _member2Id, JoinedAt = now });
        project.Members.Add(new ProjectMember { UserId = _inactiveMemberId, JoinedAt = now });

        _dbContext.Projects.Add(project);
        await _dbContext.SaveChangesAsync();
        _project1Id = project.Id;

        _accessService = new ProjectAccessService(_dbContext, _currentUserMock.Object);
        _taskService = new TaskService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<TaskService>.Instance);
        _commentService = new CommentService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<CommentService>.Instance);
        _sut = new NotificationService(_dbContext, _currentUserMock.Object, NullLogger<NotificationService>.Instance);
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
    public async Task TaskAssignment_NotifiesAssignee_ExcludesActor_AndSkipsSelfAssignment()
    {
        SetActor(_pmId, UserRole.ProjectManager);

        // Self-assignment -> no notification for PM
        var selfTask = await _taskService.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "PM Self Task",
            ProjectId = _project1Id,
            AssignedTo = _pmId,
            Priority = "Medium"
        });
        var pmFeed = await _sut.GetNotificationsAsync();
        Assert.Empty(pmFeed.Items);

        // Assign to Member1 -> notifies Member1 only
        await _taskService.AssignTaskAsync(selfTask.Id, new AssignTaskRequestDto { AssignedTo = _member1Id });

        SetActor(_member1Id, UserRole.TeamMember);
        var m1Feed = await _sut.GetNotificationsAsync();
        Assert.Single(m1Feed.Items);
        Assert.Equal(1, m1Feed.UnreadCount);
        Assert.Equal(NotificationType.TaskAssigned.ToString(), m1Feed.Items[0].Type);
        Assert.Equal(selfTask.Id, m1Feed.Items[0].TaskId);
        Assert.False(m1Feed.Items[0].IsRead);
    }

    [Fact]
    public async Task StatusChange_NotifiesActiveProjectMembers_ExcludesActorAndInactiveUsers_AndAvoidsNoOpDuplicates()
    {
        SetActor(_pmId, UserRole.ProjectManager);
        var task = await _taskService.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Board Card",
            ProjectId = _project1Id,
            AssignedTo = _member1Id,
            Priority = "High"
        });

        // Clear initial assignment notification state check by advancing timestamp and moving status as Member1
        SetActor(_member1Id, UserRole.TeamMember);
        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _taskService.UpdateTaskStatusAsync(task.Id, new UpdateTaskStatusRequestDto { Status = "InProgress" });

        // Setting same status again produces zero additional notifications
        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _taskService.UpdateTaskStatusAsync(task.Id, new UpdateTaskStatusRequestDto { Status = "InProgress" });

        // PM receives exactly 1 status change notification
        SetActor(_pmId, UserRole.ProjectManager);
        var pmFeed = await _sut.GetNotificationsAsync();
        Assert.Single(pmFeed.Items);
        Assert.Equal(NotificationType.TaskStatusChanged.ToString(), pmFeed.Items[0].Type);

        // Member2 receives 1 status change notification
        SetActor(_member2Id, UserRole.TeamMember);
        var m2Feed = await _sut.GetNotificationsAsync();
        Assert.Single(m2Feed.Items);

        // Inactive member receives 0 notifications
        Assert.Empty(await _dbContext.Notifications.Where(n => n.UserId == _inactiveMemberId).ToListAsync());

        // Member1 (actor) did NOT receive their own status change notification (only prior TaskAssigned)
        SetActor(_member1Id, UserRole.TeamMember);
        var m1Feed = await _sut.GetNotificationsAsync();
        Assert.Single(m1Feed.Items);
        Assert.Equal(NotificationType.TaskAssigned.ToString(), m1Feed.Items[0].Type);
    }

    [Fact]
    public async Task Comments_NotifyActiveTaskParticipants_ExcludeActorAndInactiveUsers()
    {
        SetActor(_pmId, UserRole.ProjectManager);
        var task = await _taskService.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Spec Review",
            ProjectId = _project1Id,
            AssignedTo = _member1Id,
            Priority = "Medium"
        });

        // Member2 (prior commenter) leaves a comment first -> notifies PM + Member1, not Member2
        SetActor(_member2Id, UserRole.TeamMember);
        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _commentService.AddCommentAsync(task.Id, new CreateCommentRequestDto { Message = "Initial note" });

        // Inactive user somehow had a prior comment in DB -> must still not receive notifications
        _dbContext.Comments.Add(new Comment
        {
            TaskId = task.Id,
            UserId = _inactiveMemberId,
            Message = "Legacy comment",
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
        });
        await _dbContext.SaveChangesAsync();

        // Member1 replies -> notifies PM + Member2 (prior commenter), NOT Member1, NOT Inactive user
        SetActor(_member1Id, UserRole.TeamMember);
        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _commentService.AddCommentAsync(task.Id, new CreateCommentRequestDto { Message = "Thanks, updated!" });

        SetActor(_member2Id, UserRole.TeamMember);
        var m2Feed = await _sut.GetNotificationsAsync();
        Assert.Single(m2Feed.Items);
        Assert.Equal(NotificationType.CommentAdded.ToString(), m2Feed.Items[0].Type);

        SetActor(_pmId, UserRole.ProjectManager);
        var pmFeed = await _sut.GetNotificationsAsync();
        Assert.Equal(2, pmFeed.Items.Count);
        Assert.All(pmFeed.Items, n => Assert.Equal(NotificationType.CommentAdded.ToString(), n.Type));

        Assert.Empty(await _dbContext.Notifications.Where(n => n.UserId == _inactiveMemberId).ToListAsync());
    }

    [Fact]
    public async Task UsersCannotReadOrModifyAnotherUsersNotifications()
    {
        SetActor(_pmId, UserRole.ProjectManager);
        await _taskService.CreateTaskAsync(new CreateTaskRequestDto
        {
            Title = "Owned Task",
            ProjectId = _project1Id,
            AssignedTo = _member1Id,
            Priority = "Low"
        });

        SetActor(_member1Id, UserRole.TeamMember);
        var m1Feed = await _sut.GetNotificationsAsync();
        var notificationId = m1Feed.Items[0].Id;

        // Member2 cannot see Member1's notification or mark it read
        SetActor(_member2Id, UserRole.TeamMember);
        var m2Feed = await _sut.GetNotificationsAsync();
        Assert.Empty(m2Feed.Items);
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.MarkAsReadAsync(notificationId));

        // Member1 marks their own notification read -> UnreadCount becomes 0
        SetActor(_member1Id, UserRole.TeamMember);
        var updated = await _sut.MarkAsReadAsync(notificationId);
        Assert.True(updated.IsRead);

        var refreshed = await _sut.GetNotificationsAsync();
        Assert.Equal(0, refreshed.UnreadCount);
    }

    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
