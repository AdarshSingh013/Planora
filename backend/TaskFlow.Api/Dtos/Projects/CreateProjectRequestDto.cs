using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Projects;

public sealed record CreateProjectRequestDto
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string ProjectName { get; init; } = string.Empty;

    [MaxLength(2000)]
    public string Description { get; init; } = string.Empty;

    [Required]
    public DateOnly? StartDate { get; init; }

    [Required]
    public DateOnly? EndDate { get; init; }

    public string? Status { get; init; }

    public int? ManagerId { get; init; }
}
