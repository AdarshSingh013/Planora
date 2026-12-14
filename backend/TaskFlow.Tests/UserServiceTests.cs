using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Users;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;
using TaskFlow.Api.Services;

namespace TaskFlow.Tests;

public class UserServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private TaskFlowDbContext _dbContext = null!;
    private readonly Mock<ICurrentUser> _currentUserMock = new();
    private UserService _sut = null!;

    private int _adminId;
    private int _pmId;
    private int _activeMemberId;
    private int _inactiveMemberId;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TaskFlowDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        var now = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
        var admin = new User { FullName = "Alice Admin", Email = "alice@taskflow.local", PasswordHash = "hash", Role = UserRole.Admin, IsActive = true, CreatedAt = now };
        var pm = new User { FullName = "Bob Manager", Email = "bob@taskflow.local", PasswordHash = "hash", Role = UserRole.ProjectManager, IsActive = true, CreatedAt = now };
        var activeMember = new User { FullName = "Charlie Member", Email = "charlie@taskflow.local", PasswordHash = "hash", Role = UserRole.TeamMember, IsActive = true, CreatedAt = now };
        var inactiveMember = new User { FullName = "Dana Inactive", Email = "dana@taskflow.local", PasswordHash = "hash", Role = UserRole.TeamMember, IsActive = false, CreatedAt = now };

        _dbContext.Users.AddRange(admin, pm, activeMember, inactiveMember);
        await _dbContext.SaveChangesAsync();

        _adminId = admin.Id;
        _pmId = pm.Id;
        _activeMemberId = activeMember.Id;
        _inactiveMemberId = inactiveMember.Id;

        _sut = new UserService(_dbContext, _currentUserMock.Object, NullLogger<UserService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task GetUsersAsync_AdminListsAndSearchesAllUsersIncludingInactive()
    {
        _currentUserMock.Setup(c => c.UserId).Returns(_adminId);
        _currentUserMock.Setup(c => c.Role).Returns(UserRole.Admin);

        var all = await _sut.GetUsersAsync(null, 1, 20);
        Assert.Equal(4, all.TotalCount);
        Assert.Contains(all.Items, u => u.Id == _inactiveMemberId && u.IsActive == false);

        var filtered = await _sut.GetUsersAsync("dana", 1, 20);
        Assert.Single(filtered.Items);
        Assert.Equal("Dana Inactive", filtered.Items[0].FullName);
    }

    [Fact]
    public async Task GetUsersAsync_PmReceivesOnlyActiveUsersWithBasicFields()
    {
        _currentUserMock.Setup(c => c.UserId).Returns(_pmId);
        _currentUserMock.Setup(c => c.Role).Returns(UserRole.ProjectManager);

        var result = await _sut.GetUsersAsync(null, 1, 20);

        Assert.Equal(3, result.TotalCount);
        Assert.DoesNotContain(result.Items, u => u.Id == _inactiveMemberId);
        Assert.All(result.Items, u =>
        {
            Assert.Null(u.Role);
            Assert.Null(u.IsActive);
            Assert.Null(u.CreatedAt);
        });
    }

    [Fact]
    public async Task UpdateRoleAsync_AdminChangesTargetRole_AndBlocksSelfChange()
    {
        _currentUserMock.Setup(c => c.UserId).Returns(_adminId);
        _currentUserMock.Setup(c => c.Role).Returns(UserRole.Admin);

        var updated = await _sut.UpdateRoleAsync(_activeMemberId, new UpdateUserRoleRequestDto { Role = "ProjectManager" });
        Assert.Equal("ProjectManager", updated.Role);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _sut.UpdateRoleAsync(_adminId, new UpdateUserRoleRequestDto { Role = "TeamMember" }));
    }

    [Fact]
    public async Task UpdateRoleAsync_ThrowsForbidden_ForNonAdmin()
    {
        _currentUserMock.Setup(c => c.UserId).Returns(_pmId);
        _currentUserMock.Setup(c => c.Role).Returns(UserRole.ProjectManager);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _sut.UpdateRoleAsync(_activeMemberId, new UpdateUserRoleRequestDto { Role = "Admin" }));
    }

    [Fact]
    public async Task UpdateStatusAsync_AdminDeactivatesAndReactivatesUser()
    {
        _currentUserMock.Setup(c => c.UserId).Returns(_adminId);
        _currentUserMock.Setup(c => c.Role).Returns(UserRole.Admin);

        var deactivated = await _sut.UpdateStatusAsync(_activeMemberId, new UpdateUserStatusRequestDto { IsActive = false });
        Assert.False(deactivated.IsActive);

        var reactivated = await _sut.UpdateStatusAsync(_activeMemberId, new UpdateUserStatusRequestDto { IsActive = true });
        Assert.True(reactivated.IsActive);
    }

    [Fact]
    public async Task UserAdminMutations_ThrowNotFound_ForInvalidUserIds()
    {
        _currentUserMock.Setup(c => c.UserId).Returns(_adminId);
        _currentUserMock.Setup(c => c.Role).Returns(UserRole.Admin);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.UpdateRoleAsync(99999, new UpdateUserRoleRequestDto { Role = "ProjectManager" }));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.UpdateStatusAsync(99999, new UpdateUserStatusRequestDto { IsActive = false }));
    }
}
