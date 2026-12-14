using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Notifications;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;

namespace TaskFlow.Api.Services;

/// <summary>
/// Implements authenticated notification retrieval and mark-as-read operations scoped to the current user.
/// </summary>
public sealed class NotificationService(
    TaskFlowDbContext dbContext,
    ICurrentUser currentUser,
    ILogger<NotificationService> logger) : INotificationService
{
    private const int MaxPageSize = 100;

    public async Task<NotificationsFeedResponseDto> GetNotificationsAsync(
        int page = 1,
        int pageSize = 20,
        bool unreadOnly = false,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var role = currentUser.Role ?? throw new UnauthorizedException();

        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var accessibleQuery = ApplyAccessibleOwnNotificationsFilter(
            dbContext.Notifications.AsNoTracking(),
            userId,
            role);

        var unreadCount = await accessibleQuery
            .Where(n => !n.IsRead)
            .CountAsync(cancellationToken);

        var filteredQuery = unreadOnly
            ? accessibleQuery.Where(n => !n.IsRead)
            : accessibleQuery;

        var totalCount = await filteredQuery.CountAsync(cancellationToken);

        var items = await filteredQuery
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(n => new NotificationDto(
                n.Id,
                n.UserId,
                n.TaskId,
                n.Task != null ? n.Task.Title : null,
                n.Task != null ? n.Task.ProjectId : null,
                n.Task != null ? n.Task.Project.ProjectName : null,
                n.Message,
                n.Type.ToString(),
                n.IsRead,
                n.ReminderForDate,
                n.CreatedAt))
            .ToListAsync(cancellationToken);

        return new NotificationsFeedResponseDto(
            items,
            normalizedPage,
            normalizedPageSize,
            totalCount,
            unreadCount);
    }

    public async Task<NotificationDto> MarkAsReadAsync(
        int notificationId,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var role = currentUser.Role ?? throw new UnauthorizedException();

        if (notificationId <= 0)
        {
            throw new NotFoundException($"Notification {notificationId} was not found.");
        }

        var notification = await ApplyAccessibleOwnNotificationsFilter(
                dbContext.Notifications,
                userId,
                role)
            .FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken)
            ?? throw new NotFoundException($"Notification {notificationId} was not found.");

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "UserId {UserId} marked NotificationId {NotificationId} as read.",
                userId,
                notificationId);
        }

        return await dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.Id == notificationId)
            .Select(n => new NotificationDto(
                n.Id,
                n.UserId,
                n.TaskId,
                n.Task != null ? n.Task.Title : null,
                n.Task != null ? n.Task.ProjectId : null,
                n.Task != null ? n.Task.Project.ProjectName : null,
                n.Message,
                n.Type.ToString(),
                n.IsRead,
                n.ReminderForDate,
                n.CreatedAt))
            .FirstAsync(cancellationToken);
    }

    private static IQueryable<Notification> ApplyAccessibleOwnNotificationsFilter(
        IQueryable<Notification> query,
        int userId,
        UserRole role)
    {
        query = query.Where(n => n.UserId == userId);

        if (role == UserRole.Admin)
        {
            return query;
        }

        return query.Where(n =>
            n.TaskId == null ||
            n.Task!.Project.ManagerId == userId ||
            n.Task.Project.Members.Any(m => m.UserId == userId));
    }
}
