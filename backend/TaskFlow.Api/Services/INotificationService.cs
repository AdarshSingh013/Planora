using TaskFlow.Api.Dtos.Notifications;

namespace TaskFlow.Api.Services;

/// <summary>
/// Manages retrieval and read-state transitions for the authenticated user's notifications.
/// </summary>
public interface INotificationService
{
    Task<NotificationsFeedResponseDto> GetNotificationsAsync(
        int page = 1,
        int pageSize = 20,
        bool unreadOnly = false,
        CancellationToken cancellationToken = default);

    Task<NotificationDto> MarkAsReadAsync(
        int notificationId,
        CancellationToken cancellationToken = default);
}
