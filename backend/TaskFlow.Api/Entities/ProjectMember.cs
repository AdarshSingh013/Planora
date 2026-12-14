namespace TaskFlow.Api.Entities;

/// <summary>
/// Join entity associating a user with a project.
/// </summary>
public class ProjectMember
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public Project Project { get; set; } = null!;

    public int UserId { get; set; }

    public User User { get; set; } = null!;

    public DateTime JoinedAt { get; set; }
}
