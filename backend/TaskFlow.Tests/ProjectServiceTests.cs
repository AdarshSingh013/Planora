using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;
using TaskFlow.Api.Services;

namespace TaskFlow.Tests;

public class ProjectServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private TaskFlowDbContext _dbContext = null!;
    private readonly Mock<ICurrentUser> _currentUserMock = new();
    private readonly FixedTestTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 9, 15, 0, 0, TimeSpan.Zero));
    private ProjectAccessService _accessService = null!;
    private ProjectService _sut = null!;

    private int _adminId;
    private int _pm1Id;
    private int _pm2Id;
    private int _member1Id;
    private int _member2Id;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TaskFlowDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        var created = _timeProvider.GetUtcNow().UtcDateTime;
        var admin = new User { FullName = "Admin User", Email = "admin@tf.local", PasswordHash = "h", Role = UserRole.Admin, IsActive = true, CreatedAt = created };
        var pm1 = new User { FullName = "PM One", Email = "pm1@tf.local", PasswordHash = "h", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = created };
        var pm2 = new User { FullName = "PM Two", Email = "pm2@tf.local", PasswordHash = "h", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = created };
        var member1 = new User { FullName = "Member One", Email = "m1@tf.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = created };
        var member2 = new User { FullName = "Member Two", Email = "m2@tf.local", PasswordHash = "h", Role = UserRole.TeamMember, IsActive = true, CreatedAt = created };

        _dbContext.Users.AddRange(admin, pm1, pm2, member1, member2);
        await _dbContext.SaveChangesAsync();

        _adminId = admin.Id;
        _pm1Id = pm1.Id;
        _pm2Id = pm2.Id;
        _member1Id = member1.Id;
        _member2Id = member2.Id;

        _accessService = new ProjectAccessService(_dbContext, _currentUserMock.Object);
        _sut = new ProjectService(_dbContext, _accessService, _currentUserMock.Object, _timeProvider, NullLogger<ProjectService>.Instance);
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
    public async Task CreateProjectAsync_AdminAssignsManager_AndManagerBecomesMemberWithServerTimestamp()
    {
        SetActor(_adminId, UserRole.Admin);

        var created = await _sut.CreateProjectAsync(new CreateProjectRequestDto
        {
            ProjectName = "Platform Launch",
            Description = "Core rollout",
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 30),
            Status = "Active",
            ManagerId = _pm1Id
        });

        Assert.Equal(_pm1Id, created.ManagerId);
        Assert.Equal(_adminId, created.CreatedBy);
        Assert.Equal(_timeProvider.GetUtcNow().UtcDateTime, created.CreatedAt);
        Assert.Single(created.Members);
        Assert.Equal(_pm1Id, created.Members[0].UserId);
        Assert.True(created.Members[0].IsManager);
    }

    [Fact]
    public async Task CreateProjectAsync_PmBecomesManagerAndMember_AndCannotAssignAnotherManager()
    {
        SetActor(_pm1Id, UserRole.ProjectManager);

        var ownProject = await _sut.CreateProjectAsync(new CreateProjectRequestDto
        {
            ProjectName = "PM Project",
            Description = "Owned by PM1",
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 20)
        });

        Assert.Equal(_pm1Id, ownProject.ManagerId);
        Assert.Single(ownProject.Members);
        Assert.Equal(_pm1Id, ownProject.Members[0].UserId);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.CreateProjectAsync(new CreateProjectRequestDto
            {
                ProjectName = "Unauthorized Delegation",
                StartDate = new DateOnly(2026, 12, 10),
                EndDate = new DateOnly(2026, 12, 20),
                ManagerId = _pm2Id
            }));
    }

    [Fact]
    public async Task CreateProjectAsync_RejectsInvalidDates()
    {
        SetActor(_adminId, UserRole.Admin);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _sut.CreateProjectAsync(new CreateProjectRequestDto
            {
                ProjectName = "Backwards Dates",
                StartDate = new DateOnly(2026, 12, 20),
                EndDate = new DateOnly(2026, 12, 10)
            }));
    }

    [Fact]
    public async Task MembershipAndManagerReplacementRules_AreEnforced()
    {
        SetActor(_adminId, UserRole.Admin);
        var project = await _sut.CreateProjectAsync(new CreateProjectRequestDto
        {
            ProjectName = "Membership Rules",
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 25),
            ManagerId = _pm1Id
        });

        await _sut.AddMemberAsync(project.Id, new AddProjectMemberRequestDto { UserId = _member1Id });

        // Duplicate membership blocked
        await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.AddMemberAsync(project.Id, new AddProjectMemberRequestDto { UserId = _member1Id }));

        // Manager cannot be removed without replacement
        await Assert.ThrowsAsync<BadRequestException>(() =>
            _sut.RemoveMemberAsync(project.Id, _pm1Id));

        // Admin replaces manager with PM2 -> PM2 automatically becomes member, PM1 can now be removed
        var updated = await _sut.UpdateProjectAsync(project.Id, new UpdateProjectRequestDto
        {
            ProjectName = "Membership Rules",
            Description = "",
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 25),
            Status = "Active",
            ManagerId = _pm2Id
        });

        Assert.Equal(_pm2Id, updated.ManagerId);
        Assert.Contains(updated.Members, m => m.UserId == _pm2Id && m.IsManager);

        await _sut.RemoveMemberAsync(project.Id, _pm1Id);
        var membersAfter = await _sut.GetMembersAsync(project.Id);
        Assert.DoesNotContain(membersAfter, m => m.UserId == _pm1Id);
    }

    [Fact]
    public async Task AccessControl_Enforces404ForInvisibleAnd403ForNonManagerEditOrDelete()
    {
        SetActor(_pm1Id, UserRole.ProjectManager);
        var project = await _sut.CreateProjectAsync(new CreateProjectRequestDto
        {
            ProjectName = "Restricted Project",
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 25)
        });
        await _sut.AddMemberAsync(project.Id, new AddProjectMemberRequestDto { UserId = _member1Id });

        // Non-member cannot view -> 404
        SetActor(_member2Id, UserRole.TeamMember);
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetProjectByIdAsync(project.Id));

        // Non-managing joined member can view, but cannot edit or delete -> 403
        SetActor(_member1Id, UserRole.TeamMember);
        var visible = await _sut.GetProjectByIdAsync(project.Id);
        Assert.False(visible.CanManage);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.UpdateProjectAsync(project.Id, new UpdateProjectRequestDto
            {
                ProjectName = "Tampered",
                StartDate = new DateOnly(2026, 12, 10),
                EndDate = new DateOnly(2026, 12, 25),
                Status = "Active"
            }));

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.DeleteProjectAsync(project.Id));

        // Joined PM2 (not manager) can view, but cannot edit/delete -> 403
        SetActor(_pm1Id, UserRole.ProjectManager);
        await _sut.AddMemberAsync(project.Id, new AddProjectMemberRequestDto { UserId = _pm2Id });
        SetActor(_pm2Id, UserRole.ProjectManager);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.DeleteProjectAsync(project.Id));
    }

    [Fact]
    public async Task DeleteProjectAsync_CascadesToMembersAndPreservesUsers()
    {
        SetActor(_pm1Id, UserRole.ProjectManager);
        var project = await _sut.CreateProjectAsync(new CreateProjectRequestDto
        {
            ProjectName = "Cascade Delete",
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 20)
        });
        await _sut.AddMemberAsync(project.Id, new AddProjectMemberRequestDto { UserId = _member1Id });

        await _sut.DeleteProjectAsync(project.Id);

        Assert.Empty(await _dbContext.Projects.ToListAsync());
        Assert.Empty(await _dbContext.ProjectMembers.ToListAsync());
        Assert.Equal(5, await _dbContext.Users.CountAsync());
    }

    private sealed class FixedTestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
