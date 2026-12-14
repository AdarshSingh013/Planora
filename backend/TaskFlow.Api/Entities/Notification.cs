namespace TaskFlow.Api.Entities;

/// <summary>
/// Represents an in-app notification addressed to a single active user.
/// </summary>
public class Notification
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public User Recipient { get; set; } = null!;

    public int? TaskId { get; set; }

    public TaskItem? Task { get; set; }

    public string Message { get; set; } = string.Empty;

    public NotificationType Type { get; set; }

    public bool IsRead { get; set; }

    public DateOnly? ReminderForDate { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Creates a notification with the message safely clamped to database bounds.
    /// </summary>
    public static Notification Create(
        int userId,
        int? taskId,
        NotificationType type,
        string message,
        DateTime createdAtUtc,
        DateOnly? reminderForDate = null)
    {
        var safeMessage = message.Length > 500 ? message[..497] + "..." : message;

        return new Notification
        {
            UserId = userId,
            TaskId = taskId,
            Type = type,
            Message = safeMessage,
            IsRead = false,
            ReminderForDate = reminderForDate,
            CreatedAt = createdAtUtc
        };
    }
}
