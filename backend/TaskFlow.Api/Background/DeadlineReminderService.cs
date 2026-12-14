namespace TaskFlow.Api.Background;

/// <summary>
/// Periodically executes the deadline reminder processor once every hour without blocking host startup.
/// </summary>
public sealed class DeadlineReminderService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<DeadlineReminderService> logger) : BackgroundService
{
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        await RunIterationSafelyAsync(stoppingToken);

        using var timer = new PeriodicTimer(CheckInterval, timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunIterationSafelyAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("DeadlineReminderService stopped cleanly.");
        }
    }

    public async Task RunIterationSafelyAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<IDeadlineReminderProcessor>();
            await processor.ProcessRemindersAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "DeadlineReminderService encountered an error while processing deadline reminders. Worker will retry next hour.");
        }
    }
}
