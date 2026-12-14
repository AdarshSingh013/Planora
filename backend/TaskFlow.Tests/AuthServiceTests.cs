using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Auth;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;
using TaskFlow.Api.Services;

namespace TaskFlow.Tests;

public class AuthServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private TaskFlowDbContext _dbContext = null!;
    private readonly PasswordHasher<User> _passwordHasher = new();
    private readonly Mock<ICurrentUser> _currentUserMock = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));
    private JwtTokenService _jwtTokenService = null!;
    private AuthService _sut = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TaskFlowDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        _jwtTokenService = new JwtTokenService(
            Options.Create(new JwtOptions
            {
                Key = "TaskFlow-Test-Signing-Key-At-Least-32-Bytes!",
                Issuer = "TaskFlow.Api",
                Audience = "TaskFlow.Web",
                ExpirationMinutes = 60
            }),
            _timeProvider);

        _sut = new AuthService(
            _dbContext,
            _passwordHasher,
            _jwtTokenService,
            _currentUserMock.Object,
            _timeProvider,
            NullLogger<AuthService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task RegisterAsync_CreatesTeamMemberWithHashedPassword_AndReturnsToken()
    {
        var result = await _sut.RegisterAsync(new RegisterRequestDto
        {
            FullName = "Ada Lovelace",
            Email = "ADA@Example.com",
            Password = "Password123!"
        });

        Assert.NotEmpty(result.AccessToken);
        Assert.Equal("ada@example.com", result.User.Email);
        Assert.Equal("TeamMember", result.User.Role);
        Assert.True(result.User.IsActive);

        var savedUser = await _dbContext.Users.SingleAsync(u => u.Email == "ada@example.com");
        Assert.NotEqual("Password123!", savedUser.PasswordHash);
        Assert.Equal(UserRole.TeamMember, savedUser.Role);
        Assert.Equal(
            PasswordVerificationResult.Success,
            _passwordHasher.VerifyHashedPassword(savedUser, savedUser.PasswordHash, "Password123!"));
    }

    [Fact]
    public async Task RegisterAsync_ThrowsConflict_WhenEmailAlreadyExists()
    {
        await _sut.RegisterAsync(new RegisterRequestDto
        {
            FullName = "First User",
            Email = "dup@example.com",
            Password = "Password123!"
        });

        await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.RegisterAsync(new RegisterRequestDto
            {
                FullName = "Second User",
                Email = "DUP@example.com",
                Password = "Password123!"
            }));
    }

    [Fact]
    public async Task LoginAsync_ReturnsToken_WhenCredentialsAreValid()
    {
        await _sut.RegisterAsync(new RegisterRequestDto
        {
            FullName = "Grace Hopper",
            Email = "grace@example.com",
            Password = "Password123!"
        });

        var result = await _sut.LoginAsync(new LoginRequestDto
        {
            Email = "grace@example.com",
            Password = "Password123!"
        });

        Assert.NotEmpty(result.AccessToken);
        Assert.Equal("Grace Hopper", result.User.FullName);
        Assert.Equal("TeamMember", result.User.Role);
    }

    [Fact]
    public async Task LoginAsync_ThrowsUnauthorized_WhenPasswordIsInvalid()
    {
        await _sut.RegisterAsync(new RegisterRequestDto
        {
            FullName = "Grace Hopper",
            Email = "grace@example.com",
            Password = "Password123!"
        });

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            _sut.LoginAsync(new LoginRequestDto
            {
                Email = "grace@example.com",
                Password = "WrongPassword1!"
            }));
    }

    [Fact]
    public async Task LoginAsync_ThrowsUnauthorized_WhenUserIsDeactivated()
    {
        var registered = await _sut.RegisterAsync(new RegisterRequestDto
        {
            FullName = "Inactive User",
            Email = "inactive@example.com",
            Password = "Password123!"
        });

        var entity = await _dbContext.Users.FindAsync(registered.User.Id);
        Assert.NotNull(entity);
        entity.IsActive = false;
        await _dbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            _sut.LoginAsync(new LoginRequestDto
            {
                Email = "inactive@example.com",
                Password = "Password123!"
            }));
    }

    [Fact]
    public async Task GetAndUpdateProfileAsync_ReturnsAndUpdatesCurrentUser()
    {
        var registered = await _sut.RegisterAsync(new RegisterRequestDto
        {
            FullName = "Original Name",
            Email = "profile@example.com",
            Password = "Password123!"
        });

        _currentUserMock.Setup(c => c.UserId).Returns(registered.User.Id);

        var profile = await _sut.GetCurrentUserProfileAsync();
        Assert.Equal("Original Name", profile.FullName);

        var updated = await _sut.UpdateProfileAsync(new UpdateProfileRequestDto
        {
            FullName = "Updated Name"
        });
        Assert.Equal("Updated Name", updated.FullName);

        var reloaded = await _dbContext.Users.AsNoTracking().SingleAsync(u => u.Id == registered.User.Id);
        Assert.Equal("Updated Name", reloaded.FullName);
    }

    [Fact]
    public async Task ChangePasswordAsync_UpdatesHash_WhenCurrentPasswordIsValid()
    {
        var registered = await _sut.RegisterAsync(new RegisterRequestDto
        {
            FullName = "Pwd User",
            Email = "pwd@example.com",
            Password = "OldPassword1!"
        });

        _currentUserMock.Setup(c => c.UserId).Returns(registered.User.Id);

        await _sut.ChangePasswordAsync(new ChangePasswordRequestDto
        {
            CurrentPassword = "OldPassword1!",
            NewPassword = "NewPassword2!"
        });

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            _sut.LoginAsync(new LoginRequestDto
            {
                Email = "pwd@example.com",
                Password = "OldPassword1!"
            }));

        var loginWithNew = await _sut.LoginAsync(new LoginRequestDto
        {
            Email = "pwd@example.com",
            Password = "NewPassword2!"
        });
        Assert.NotEmpty(loginWithNew.AccessToken);
    }

    [Fact]
    public async Task ChangePasswordAsync_ThrowsBadRequest_WhenCurrentPasswordIsIncorrect()
    {
        var registered = await _sut.RegisterAsync(new RegisterRequestDto
        {
            FullName = "Pwd User",
            Email = "pwd2@example.com",
            Password = "OldPassword1!"
        });

        _currentUserMock.Setup(c => c.UserId).Returns(registered.User.Id);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _sut.ChangePasswordAsync(new ChangePasswordRequestDto
            {
                CurrentPassword = "WrongPassword1!",
                NewPassword = "NewPassword2!"
            }));
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
