using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Entities;

namespace TaskFlow.Api.Services;

/// <summary>
/// Centralizes recipient resolution and atomic queueing of task, status, and comment notifications.
/// </summary>
internal static class TaskNotificationHelper
{
    public static async Task<string> GetActorDisplayNameAsync(
        TaskFlowDbContext dbContext,
        int userId,
        CancellationToken cancellationToken)
    {
        return await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? $"User #{userId}";
    }

    public static async Task EnqueueAssignmentNotificationAsync(
        TaskFlowDbContext dbContext,
        int actorId,
        string actorName,
        TaskItem task,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        if (!task.AssignedTo.HasValue || task.AssignedTo.Value == actorId)
        {
            return;
        }

        var assigneeId = task.AssignedTo.Value;
        var isActiveAssignee = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Id == assigneeId && u.IsActive, cancellationToken);

        if (!isActiveAssignee)
        {
            return;
        }

        var notification = CreateForTask(
            assigneeId,
            task,
            NotificationType.TaskAssigned,
            $"{actorName} assigned you to task \"{task.Title}\".",
            createdAtUtc);

        dbContext.Notifications.Add(notification);
    }

    public static async Task EnqueueStatusChangeNotificationsAsync(
        TaskFlowDbContext dbContext,
        int actorId,
        string actorName,
        TaskItem task,
        TaskItemStatus newStatus,
        DateTime createdAtUtc,
        int? excludeUserId = null,
        CancellationToken cancellationToken = default)
    {
        var projectInfo = await dbContext.Projects
            .AsNoTracking()
            .Where(p => p.Id == task.ProjectId)
            .Select(p => new
            {
                p.ManagerId,
                ManagerActive = p.Manager.IsActive
            })
            .FirstOrDefaultAsync(cancellationToken);

        var memberIds = await dbContext.ProjectMembers
            .AsNoTracking()
            .Where(pm => pm.ProjectId == task.ProjectId && pm.User.IsActive)
            .Select(pm => pm.UserId)
            .ToListAsync(cancellationToken);

        var recipients = new HashSet<int>(memberIds);
        if (projectInfo is { ManagerActive: true })
        {
            recipients.Add(projectInfo.ManagerId);
        }

        recipients.Remove(actorId);
        if (excludeUserId.HasValue)
        {
            recipients.Remove(excludeUserId.Value);
        }

        if (recipients.Count == 0)
        {
            return;
        }

        var statusLabel = FormatStatusLabel(newStatus);
        var message = $"{actorName} updated task \"{task.Title}\" status to {statusLabel}.";

        foreach (var recipientId in recipients)
        {
            dbContext.Notifications.Add(CreateForTask(
                recipientId,
                task,
                NotificationType.TaskStatusChanged,
                message,
                createdAtUtc));
        }
    }

    public static async Task EnqueueCommentNotificationsAsync(
        TaskFlowDbContext dbContext,
        int actorId,
        string actorName,
        int taskId,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        var taskParticipants = await dbContext.Tasks
            .AsNoTracking()
            .Where(t => t.Id == taskId)
            .Select(t => new
            {
                t.Title,
                t.ProjectId,
                t.CreatedBy,
                t.AssignedTo,
                t.Project.ManagerId
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (taskParticipants is null)
        {
            return;
        }

        var priorCommenterIds = await dbContext.Comments
            .AsNoTracking()
            .Where(c => c.TaskId == taskId)
            .Select(c => c.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var candidateIds = new HashSet<int>
        {
            taskParticipants.CreatedBy,
            taskParticipants.ManagerId
        };

        if (taskParticipants.AssignedTo.HasValue)
        {
            candidateIds.Add(taskParticipants.AssignedTo.Value);
        }

        foreach (var commenterId in priorCommenterIds)
        {
            candidateIds.Add(commenterId);
        }

        candidateIds.Remove(actorId);
        if (candidateIds.Count == 0)
        {
            return;
        }

        // Only notify active users who currently have project access.
        var activeProjectRecipients = await dbContext.Users
            .AsNoTracking()
            .Where(u =>
                u.IsActive &&
                candidateIds.Contains(u.Id) &&
                (u.Id == taskParticipants.ManagerId ||
                 dbContext.ProjectMembers.Any(pm =>
                     pm.ProjectId == taskParticipants.ProjectId && pm.UserId == u.Id)))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        var message = $"{actorName} commented on task \"{taskParticipants.Title}\".";

        foreach (var recipientId in activeProjectRecipients)
        {
            dbContext.Notifications.Add(Notification.Create(
                recipientId,
                taskId,
                NotificationType.CommentAdded,
                message,
                createdAtUtc));
        }
    }

    private static Notification CreateForTask(
        int recipientId,
        TaskItem task,
        NotificationType type,
        string message,
        DateTime createdAtUtc)
    {
        var notification = Notification.Create(
            recipientId,
            task.Id > 0 ? task.Id : null,
            type,
            message,
            createdAtUtc);

        if (task.Id <= 0)
        {
            notification.Task = task;
        }

        return notification;
    }

    private static string FormatStatusLabel(TaskItemStatus status) => status switch
    {
        TaskItemStatus.ToDo => "To Do",
        TaskItemStatus.InProgress => "In Progress",
        TaskItemStatus.InReview => "In Review",
        TaskItemStatus.Completed => "Completed",
        _ => status.ToString()
    };
}
