namespace TaskFlow.Api.Entities;

/// <summary>
/// Represents a user comment attached to a task.
/// </summary>
public class Comment
{
    public int Id { get; set; }

    public int TaskId { get; set; }

    public TaskItem Task { get; set; } = null!;

    public int UserId { get; set; }

    public User Author { get; set; } = null!;

    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}
