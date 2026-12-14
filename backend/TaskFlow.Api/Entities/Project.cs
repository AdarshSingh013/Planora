namespace TaskFlow.Api.Entities;

/// <summary>
/// Represents a workspace project managed by an assigned Project Manager or Admin.
/// </summary>
public class Project
{
    public int Id { get; set; }

    public string ProjectName { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public ProjectStatus Status { get; set; } = ProjectStatus.Planning;

    public int ManagerId { get; set; }

    public User Manager { get; set; } = null!;

    public int CreatedBy { get; set; }

    public User CreatedByUser { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public ICollection<ProjectMember> Members { get; set; } = new List<ProjectMember>();

    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();

    public ICollection<ActivityLog> ActivityLogs { get; set; } = new List<ActivityLog>();
}
