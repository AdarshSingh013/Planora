namespace TaskFlow.Api.Entities;

/// <summary>
/// Represents an immutable audit entry for user actions within a project.
/// </summary>
public class ActivityLog
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public int UserId { get; set; }

    public User Actor { get; set; } = null!;

    public string Action { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Creates an immutable activity log entry with lengths safely clamped to column bounds.
    /// </summary>
    public static ActivityLog Create(
        int projectId,
        int userId,
        string action,
        string description,
        DateTime createdAtUtc)
    {
        var safeAction = action.Length > 100 ? action[..100] : action;
        var safeDescription = description.Length > 500 ? description[..497] + "..." : description;

        return new ActivityLog
        {
            ProjectId = projectId,
            UserId = userId,
            Action = safeAction,
            Description = safeDescription,
            CreatedAt = createdAtUtc
        };
    }
}
