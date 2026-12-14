using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TaskFlow.Api.Background;
using TaskFlow.Api.Data;
using TaskFlow.Api.Entities;

namespace TaskFlow.Tests;

public class DeadlineReminderTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private TaskFlowDbContext _dbContext = null!;
    private readonly MutableTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 10, 23, 0, 0, TimeSpan.Zero));
    private DeadlineReminderProcessor _sut = null!;

    private int _activeUserId;
    private int _inactiveUserId;
    private int _projectId;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TaskFlowDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var admin = new User { FullName = "Admin", Email = "admin@tf7r.local", PasswordHash = "h", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        var active = new User { FullName = "Active Dev", Email = "active@tf7r.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        var inactive = new User { FullName = "Inactive Dev", Email = "inactive@tf7r.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = false, CreatedAt = now };

        _dbContext.Users.AddRange(admin, active, inactive);
        await _dbContext.SaveChangesAsync();

        _activeUserId = active.Id;
        _inactiveUserId = inactive.Id;

        var project = new Project
        {
            ProjectName = "Deadlines",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = ProjectStatus.Active,
            ManagerId = admin.Id,
            CreatedBy = admin.Id,
            CreatedAt = now
        };
        _dbContext.Projects.Add(project);
        await _dbContext.SaveChangesAsync();
        _projectId = project.Id;

        // Today UTC = 2026-12-10, Tomorrow UTC = 2026-12-11
        _dbContext.Tasks.AddRange(
            new TaskItem { Title = "Due Today Active", ProjectId = _projectId, AssignedTo = _activeUserId, CreatedBy = admin.Id, Status = TaskItemStatus.ToDo, DueDate = new DateOnly(2026, 12, 10), CreatedAt = now, UpdatedAt = now },
            new TaskItem { Title = "Due Tomorrow Active", ProjectId = _projectId, AssignedTo = _activeUserId, CreatedBy = admin.Id, Status = TaskItemStatus.InProgress, DueDate = new DateOnly(2026, 12, 11), CreatedAt = now, UpdatedAt = now },
            new TaskItem { Title = "Due Today Completed", ProjectId = _projectId, AssignedTo = _activeUserId, CreatedBy = admin.Id, Status = TaskItemStatus.Completed, DueDate = new DateOnly(2026, 12, 10), CreatedAt = now, UpdatedAt = now },
            new TaskItem { Title = "Due Today Inactive User", ProjectId = _projectId, AssignedTo = _inactiveUserId, CreatedBy = admin.Id, Status = TaskItemStatus.ToDo, DueDate = new DateOnly(2026, 12, 10), CreatedAt = now, UpdatedAt = now },
            new TaskItem { Title = "Due In Two Days", ProjectId = _projectId, AssignedTo = _activeUserId, CreatedBy = admin.Id, Status = TaskItemStatus.ToDo, DueDate = new DateOnly(2026, 12, 12), CreatedAt = now, UpdatedAt = now },
            new TaskItem { Title = "Due Today Unassigned", ProjectId = _projectId, AssignedTo = null, CreatedBy = admin.Id, Status = TaskItemStatus.ToDo, DueDate = new DateOnly(2026, 12, 10), CreatedAt = now, UpdatedAt = now });
        await _dbContext.SaveChangesAsync();

        _sut = new DeadlineReminderProcessor(_dbContext, _timeProvider, NullLogger<DeadlineReminderProcessor>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ProcessRemindersAsync_CreatesUniqueUtcReminders_SkipsCompletedAndInactive_AndRespectsUtcMidnight()
    {
        // First run at 2026-12-10 23:00 UTC -> creates 2 reminders (Due Today 12-10, Due Tomorrow 12-11)
        var firstRunCount = await _sut.ProcessRemindersAsync();
        Assert.Equal(2, firstRunCount);

        var reminders = await _dbContext.Notifications.OrderBy(n => n.ReminderForDate).ToListAsync();
        Assert.Equal(2, reminders.Count);
        Assert.All(reminders, r =>
        {
            Assert.Equal(_activeUserId, r.UserId);
            Assert.Equal(NotificationType.DeadlineReminder, r.Type);
        });
        Assert.Contains(reminders, r => r.ReminderForDate == new DateOnly(2026, 12, 10) && r.Message.Contains("due today", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(reminders, r => r.ReminderForDate == new DateOnly(2026, 12, 11) && r.Message.Contains("due tomorrow", StringComparison.OrdinalIgnoreCase));

        // Second run same hour -> zero duplicate reminders
        var duplicateRunCount = await _sut.ProcessRemindersAsync();
        Assert.Equal(0, duplicateRunCount);
        Assert.Equal(2, await _dbContext.Notifications.CountAsync());

        // Cross UTC midnight (+2h -> 2026-12-11 01:00 UTC):
        // - Task due 12-11 is now due today -> already reminded for 12-11 -> zero duplicate!
        // - Task due 12-12 is now due tomorrow -> gets 1 new reminder for 12-12!
        _timeProvider.Advance(TimeSpan.FromHours(2));
        var nextDayRunCount = await _sut.ProcessRemindersAsync();
        Assert.Equal(1, nextDayRunCount);

        var allReminders = await _dbContext.Notifications.ToListAsync();
        Assert.Equal(3, allReminders.Count);
        Assert.Single(allReminders, r => r.ReminderForDate == new DateOnly(2026, 12, 12));
    }

    [Fact]
    public async Task BackgroundService_LogsProcessorFailure_AndDoesNotCrashWorkerLoop()
    {
        var failingProcessor = new Mock<IDeadlineReminderProcessor>();
        failingProcessor
            .Setup(p => p.ProcessRemindersAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Simulated SQL failure"));

        var services = new ServiceCollection();
        services.AddScoped<IDeadlineReminderProcessor>(_ => failingProcessor.Object);
        await using var provider = services.BuildServiceProvider();

        var loggerMock = new Mock<ILogger<DeadlineReminderService>>();
        var worker = new DeadlineReminderService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            _timeProvider,
            loggerMock.Object);

        // Must swallow processor exceptions cleanly and log an Error
        await worker.RunIterationSafelyAsync(CancellationToken.None);

        loggerMock.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v != null && v.ToString()!.Contains("error", StringComparison.OrdinalIgnoreCase)),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
