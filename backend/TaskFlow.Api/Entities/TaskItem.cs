namespace TaskFlow.Api.Entities;

/// <summary>
/// Represents an actionable unit of work inside a project.
/// </summary>
public class TaskItem
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public int? AssignedTo { get; set; }

    public User? Assignee { get; set; }

    public int CreatedBy { get; set; }

    public User CreatedByUser { get; set; } = null!;

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    public TaskItemStatus Status { get; set; } = TaskItemStatus.ToDo;

    public DateOnly? DueDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public ICollection<Comment> Comments { get; set; } = new List<Comment>();

    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}
