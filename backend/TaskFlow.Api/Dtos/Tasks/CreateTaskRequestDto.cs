using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Tasks;

public sealed record CreateTaskRequestDto
{
    [Required]
    [StringLength(200, MinimumLength = 2)]
    public string Title { get; init; } = string.Empty;

    [MaxLength(4000)]
    public string Description { get; init; } = string.Empty;

    [Required]
    public int? ProjectId { get; init; }

    public int? AssignedTo { get; init; }

    public string? Priority { get; init; }

    public DateOnly? DueDate { get; init; }
}
