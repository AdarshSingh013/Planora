using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TaskFlow.Api.Data;

/// <summary>
/// Checks connectivity to the configured database with a bounded timeout.
/// </summary>
public sealed class DatabaseHealthCheck(TaskFlowDbContext dbContext) : IHealthCheck
{
    private static readonly TimeSpan HealthCheckTimeout = TimeSpan.FromSeconds(3);

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (dbContext.Database.IsSqlServer() &&
            string.IsNullOrWhiteSpace(dbContext.Database.GetConnectionString()))
        {
            return HealthCheckResult.Unhealthy("Database connection string is not configured.");
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(HealthCheckTimeout);

        try
        {
            var canConnect = await dbContext.Database.CanConnectAsync(timeoutCts.Token);
            return canConnect
                ? HealthCheckResult.Healthy("Database connection succeeded.")
                : HealthCheckResult.Unhealthy("Database connection returned false.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Database is unreachable.");
        }
    }
}
