using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskFlow.Api.Data;
using TaskFlow.Api.Entities;

namespace TaskFlow.Tests;

public class DatabaseSeederTests
{
    [Fact]
    public async Task SeedAdminAsync_CreatesAdminUser_WhenConfiguredAndMissing()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>().UseSqlite(connection).Options;
        await using var dbContext = new TaskFlowDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        var hasher = new PasswordHasher<User>();
        var seeded = await DatabaseSeeder.SeedAdminAsync(
            dbContext,
            hasher,
            new AdminSeedOptions
            {
                FullName = "Root Admin",
                Email = "Admin@TaskFlow.Local",
                Password = "StrongAdminPassword1!"
            },
            TimeProvider.System,
            NullLogger.Instance);

        Assert.True(seeded);
        var admin = await dbContext.Users.SingleAsync();
        Assert.Equal("admin@taskflow.local", admin.Email);
        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.True(admin.IsActive);
        Assert.Equal(
            PasswordVerificationResult.Success,
            hasher.VerifyHashedPassword(admin, admin.PasswordHash, "StrongAdminPassword1!"));

        var secondRun = await DatabaseSeeder.SeedAdminAsync(
            dbContext,
            hasher,
            new AdminSeedOptions
            {
                FullName = "Root Admin",
                Email = "admin@taskflow.local",
                Password = "StrongAdminPassword1!"
            },
            TimeProvider.System,
            NullLogger.Instance);

        Assert.False(secondRun);
    }

    [Fact]
    public async Task SeedAdminAsync_SkipsSeeding_WhenCredentialsAreMissing()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TaskFlowDbContext>().UseSqlite(connection).Options;
        await using var dbContext = new TaskFlowDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        var seeded = await DatabaseSeeder.SeedAdminAsync(
            dbContext,
            new PasswordHasher<User>(),
            new AdminSeedOptions(),
            TimeProvider.System,
            NullLogger.Instance);

        Assert.False(seeded);
        Assert.Empty(await dbContext.Users.ToListAsync());
    }
}
