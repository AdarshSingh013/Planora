using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Projects;

public sealed record AddProjectMemberRequestDto
{
    [Required]
    public int? UserId { get; init; }
}
