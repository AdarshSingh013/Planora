using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Entities;

namespace TaskFlow.Api.Background;

public interface IDeadlineReminderProcessor
{
    Task<int> ProcessRemindersAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Evaluates active tasks due today or tomorrow (UTC) and creates idempotent deadline reminder notifications.
/// </summary>
public sealed class DeadlineReminderProcessor(
    TaskFlowDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<DeadlineReminderProcessor> logger) : IDeadlineReminderProcessor
{
    public async Task<int> ProcessRemindersAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var todayUtc = DateOnly.FromDateTime(nowUtc);
        var tomorrowUtc = todayUtc.AddDays(1);

        var candidates = await dbContext.Tasks
            .AsNoTracking()
            .Where(t =>
                t.Status != TaskItemStatus.Completed &&
                t.AssignedTo.HasValue &&
                t.Assignee != null &&
                t.Assignee.IsActive &&
                t.DueDate.HasValue &&
                (t.DueDate.Value == todayUtc || t.DueDate.Value == tomorrowUtc))
            .Select(t => new
            {
                t.Id,
                t.Title,
                AssigneeId = t.AssignedTo!.Value,
                DueDate = t.DueDate!.Value
            })
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            logger.LogDebug("Deadline reminder scan completed for {DateUtc}: no tasks due today or tomorrow.", todayUtc);
            return 0;
        }

        var taskIds = candidates.Select(c => c.Id).Distinct().ToList();
        var existingKeys = await dbContext.Notifications
            .AsNoTracking()
            .Where(n =>
                n.TaskId.HasValue &&
                taskIds.Contains(n.TaskId.Value) &&
                n.ReminderForDate.HasValue &&
                (n.ReminderForDate.Value == todayUtc || n.ReminderForDate.Value == tomorrowUtc))
            .Select(n => new
            {
                n.UserId,
                TaskId = n.TaskId!.Value,
                ReminderForDate = n.ReminderForDate!.Value
            })
            .ToListAsync(cancellationToken);

        var existingSet = existingKeys
            .Select(k => (k.UserId, k.TaskId, k.ReminderForDate))
            .ToHashSet();

        var newNotifications = new List<Notification>();

        foreach (var candidate in candidates)
        {
            var key = (candidate.AssigneeId, candidate.Id, candidate.DueDate);
            if (!existingSet.Add(key))
            {
                continue;
            }

            var message = candidate.DueDate == todayUtc
                ? $"Reminder: Task \"{candidate.Title}\" is due today ({candidate.DueDate:yyyy-MM-dd} UTC)."
                : $"Reminder: Task \"{candidate.Title}\" is due tomorrow ({candidate.DueDate:yyyy-MM-dd} UTC).";

            newNotifications.Add(Notification.Create(
                candidate.AssigneeId,
                candidate.Id,
                NotificationType.DeadlineReminder,
                message,
                nowUtc,
                candidate.DueDate));
        }

        if (newNotifications.Count == 0)
        {
            logger.LogDebug("Deadline reminder scan for {DateUtc}: all {CandidateCount} candidate reminders already exist.", todayUtc, candidates.Count);
            return 0;
        }

        dbContext.Notifications.AddRange(newNotifications);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Deadline reminder scan created {CreatedCount} reminder(s) for UTC dates {TodayUtc} and {TomorrowUtc}.",
            newNotifications.Count,
            todayUtc,
            tomorrowUtc);

        return newNotifications.Count;
    }
}
