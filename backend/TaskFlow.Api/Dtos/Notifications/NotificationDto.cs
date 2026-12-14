namespace TaskFlow.Api.Dtos.Notifications;

public sealed record NotificationDto(
    int Id,
    int UserId,
    int? TaskId,
    string? TaskTitle,
    int? ProjectId,
    string? ProjectName,
    string Message,
    string Type,
    bool IsRead,
    DateOnly? ReminderForDate,
    DateTime CreatedAt);

public sealed record NotificationsFeedResponseDto(
    IReadOnlyList<NotificationDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int UnreadCount);
