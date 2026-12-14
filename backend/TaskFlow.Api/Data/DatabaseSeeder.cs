using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TaskFlow.Api.Entities;

namespace TaskFlow.Api.Data;

/// <summary>
/// Applies startup SQL Server migrations and seeds the initial Admin account from environment configuration.
/// </summary>
public static class DatabaseSeeder
{
    public static async Task InitializeAsync(
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var services = scope.ServiceProvider;

        var dbContext = services.GetRequiredService<TaskFlowDbContext>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseSeeder");

        if (dbContext.Database.IsSqlServer())
        {
            if (string.IsNullOrWhiteSpace(dbContext.Database.GetConnectionString()))
            {
                logger.LogWarning("Database connection string is not configured; skipping migrations and admin seeding.");
                return;
            }

            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        var seedOptions = services.GetRequiredService<IOptions<AdminSeedOptions>>().Value;
        var passwordHasher = services.GetRequiredService<IPasswordHasher<User>>();
        var timeProvider = services.GetRequiredService<TimeProvider>();

        await SeedAdminAsync(dbContext, passwordHasher, seedOptions, timeProvider, logger, cancellationToken);
    }

    public static async Task<bool> SeedAdminAsync(
        TaskFlowDbContext dbContext,
        IPasswordHasher<User> passwordHasher,
        AdminSeedOptions options,
        TimeProvider timeProvider,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.Email) || string.IsNullOrWhiteSpace(options.Password))
        {
            logger.LogWarning("SeedAdmin credentials are not configured; skipping initial Admin seeding.");
            return false;
        }

        var normalizedEmail = options.Email.Trim().ToLowerInvariant();

        var adminExists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Email == normalizedEmail || u.Role == UserRole.Admin, cancellationToken);

        if (adminExists)
        {
            return false;
        }

        var fullName = string.IsNullOrWhiteSpace(options.FullName)
            ? "System Administrator"
            : options.FullName.Trim();

        var admin = new User
        {
            FullName = fullName,
            Email = normalizedEmail,
            Role = UserRole.Admin,
            IsActive = true,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        };

        admin.PasswordHash = passwordHasher.HashPassword(admin, options.Password);

        dbContext.Users.Add(admin);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded initial Admin account for {Email}.", normalizedEmail);
        return true;
    }
}
