namespace TaskFlow.Api.Entities;

/// <summary>
/// Categorizes in-app notifications triggered by task events and deadline reminders.
/// </summary>
public enum NotificationType
{
    TaskAssigned = 1,
    TaskStatusChanged = 2,
    CommentAdded = 3,
    DeadlineReminder = 4
}
